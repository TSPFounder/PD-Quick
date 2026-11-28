using System.IO;
using CAD;
using Microsoft.Data.Sqlite;
using SE_Library;

namespace PDQStudio.Services;

public sealed partial class FusionCadObjectStore
{
    private const string PendingDesignPrefix = "design:";
    private const string PendingConfigurationItemPrefix = "configuration-item:";

    public IReadOnlyList<FusionCadObject> SubassemblyChoices(string projectId, string? excludeDesignId)
    {
        var assemblies = AssemblyDesignChoices(projectId, excludeDesignId);
        var systems = new SystemsLibraryStore(_database).LoadLibrarySystemChoices(projectId);
        using var db = Open(typeof(CAD_Assembly));
        var choices = new List<FusionCadObject>(assemblies);
        foreach (var system in systems.Where(system => system.SystemType == SE_System.SystemTypeEnum.ConfigurationItem))
        {
            using var command = db.CreateCommand();
            command.CommandText = """
                SELECT a.RecordId,a.DesignId FROM CAD_Assembly a WHERE a.ProjectId=$project
                AND (a.ConfigurationItemId=$system OR EXISTS (
                    SELECT 1 FROM SystemDesign d WHERE d.ProjectId=$project AND d.SystemId=$system
                    AND d.DesignType='CAD_Assembly' AND d.CadObjectId=a.RecordId))
                ORDER BY a.ConfigurationItemId=$system DESC,a.RecordId
                """;
            command.Parameters.AddWithValue("$project", projectId);
            command.Parameters.AddWithValue("$system", system.ID!);
            using var reader = command.ExecuteReader();
            var matches = new List<(string Id, string? DesignId)>();
            while (reader.Read()) matches.Add((reader.GetString(0),reader.IsDBNull(1) ? null : reader.GetString(1)));
            if (excludeDesignId is not null && matches.Any(match => match.DesignId == excludeDesignId))
                continue;
            var marker = matches.Count == 1 ? matches[0].Id : PendingConfigurationItemPrefix + system.ID;
            var name = system.Name ?? "Unnamed configuration item";
            var model = new CAD_Assembly
            {
                AssemblyId = marker, Name = name, Description = system.Description,
                ConfigurationItemId = system.ID, IsConfigurationItem = true
            };
            choices.Add(new(marker, "Configuration Item", $"{name} (Configuration Item)", "", model));
        }
        return choices.OrderBy(choice => choice.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    private void MaterializeConfigurationItemReference(SqliteConnection db, SqliteTransaction tx, SavedFusionProject project,
        CAD_Assembly reference, string marker, IDictionary<string,string> files, IList<(CAD_Assembly Assembly,string Marker)> pending)
    {
        var systemId = marker[PendingConfigurationItemPrefix.Length..];
        using var command = db.CreateCommand();
        command.Transaction = tx;
        command.CommandText = """
            SELECT s.Name,s.Description FROM SE_System s
            JOIN ProjectSystem p ON p.SystemId=s.ID
            WHERE p.ProjectId=$project AND s.ID=$system AND s.SystemType=$type
            """;
        command.Parameters.AddWithValue("$project", project.ProjectId);
        command.Parameters.AddWithValue("$system", systemId);
        command.Parameters.AddWithValue("$type", (int)SE_System.SystemTypeEnum.ConfigurationItem);
        string name, description;
        using (var reader = command.ExecuteReader())
        {
            if (!reader.Read()) throw new InvalidOperationException("The selected configuration item is no longer in this project.");
            name = reader.GetString(0);
            description = reader.IsDBNull(1) ? "" : reader.GetString(1);
        }
        command.CommandText = """
            SELECT RecordId FROM CAD_Assembly WHERE ProjectId=$project AND ConfigurationItemId=$system
            ORDER BY RecordId LIMIT 2
            """;
        string? id = null;
        using (var reader = command.ExecuteReader())
        {
            if (reader.Read()) id = reader.GetString(0);
            if (reader.Read()) throw new InvalidOperationException("More than one subassembly references this configuration item.");
        }
        if (id is null)
        {
            id = Guid.NewGuid().ToString();
            var path = Path.Combine(Path.GetDirectoryName(_database)!, "FusionObjects", "CAD_Assembly", id + ".json");
            var model = new CAD_Assembly
            {
                AssemblyId = id, ConfigurationItemId = systemId, IsConfigurationItem = true,
                Name = name, Description = description
            };
            var json = ObjectPropertyColumns.SerializeObject(model);
            command.CommandText = """
                INSERT INTO CAD_Assembly(RecordId,ProjectId,FusionProjectId,DesignKind,DisplayName,JsonPath,DataJson)
                VALUES($id,$project,$fusion,'Assembly',$name,$path,$json)
                """;
            command.Parameters.AddWithValue("$id", id);
            command.Parameters.AddWithValue("$fusion", project.FusionId);
            command.Parameters.AddWithValue("$name", name);
            command.Parameters.AddWithValue("$path", path);
            command.Parameters.AddWithValue("$json", json);
            command.ExecuteNonQuery();
            ObjectPropertyColumns.Save(db, tx, "CAD_Assembly", "RecordId", id, model);
            files[path] = json;
        }
        pending.Add((reference, marker));
        reference.AssemblyId = id;
    }

    /// <summary>Include assembly designs even before a CAD assembly record has been saved.</summary>
    public IReadOnlyList<FusionCadObject> AssemblyDesignChoices(string projectId, string? excludeDesignId)
    {
        var designs = new DesignsStore(_database).Load(projectId)
            .Where(d => d.Id != excludeDesignId && d.Model.ModelType == CAD_Model.CAD_ModelTypeEnum.Assembly).ToList();
        var summaries = new ProjectAssemblySummaryStore(_database).Load(projectId).GroupBy(x => x.DesignId).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
        return designs.Select(d =>
        {
            summaries.TryGetValue(d.Id, out var matches);
            if (matches is { Count: > 1 }) throw new InvalidOperationException("More than one CAD assembly is linked to " + d.Model.Name + ". Resolve the duplicate first.");
            var id = matches is { Count: 1 } ? matches[0].Id : PendingDesignPrefix + d.Id;
            var model = new CAD_Assembly { AssemblyId=id, Name=d.Model.Name, Version=d.Model.Version, Description=d.Model.Description };
            return new FusionCadObject(id,"Assembly",d.Model.Name ?? "Untitled Assembly","",model,d.Id);
        }).ToList();
    }

    private void MaterializeDesignReference(SqliteConnection db, SqliteTransaction tx, SavedFusionProject project,
        CAD_Assembly? reference, IDictionary<string,string> files, IList<(CAD_Assembly Assembly,string Marker)> pending)
    {
        if (reference?.AssemblyId is not { } marker) return;
        if (marker.StartsWith(PendingConfigurationItemPrefix, StringComparison.Ordinal))
        {
            MaterializeConfigurationItemReference(db, tx, project, reference, marker, files, pending);
            return;
        }
        if (!marker.StartsWith(PendingDesignPrefix, StringComparison.Ordinal)) return;
        var designId=marker[PendingDesignPrefix.Length..];
        using var cmd=db.CreateCommand();cmd.Transaction=tx;
        cmd.CommandText="SELECT Name,Description,Version,ModelType FROM Designs WHERE ProjectId=$p AND Id=$d";
        cmd.Parameters.AddWithValue("$p",project.ProjectId);cmd.Parameters.AddWithValue("$d",designId);
        string name;string? description,version;
        using(var r=cmd.ExecuteReader())
        {
            if(!r.Read() || r.GetInt32(3)!=(int)CAD_Model.CAD_ModelTypeEnum.Assembly)
                throw new InvalidOperationException("The selected parent assembly design is no longer in this project.");
            name=r.GetString(0);description=r.IsDBNull(1)?null:r.GetString(1);version=r.IsDBNull(2)?null:r.GetString(2);
        }
        cmd.CommandText="SELECT RecordId FROM CAD_Assembly WHERE ProjectId=$p AND DesignId=$d LIMIT 2";
        string id;
        using(var r=cmd.ExecuteReader())
        {
            if(r.Read()) { id=r.GetString(0); if(r.Read())throw new InvalidOperationException("Multiple CAD objects are linked to the selected assembly."); }
            else id=Guid.NewGuid().ToString();
        }
        cmd.CommandText="SELECT COUNT(*) FROM CAD_Assembly WHERE RecordId=$id AND ProjectId=$p";
        cmd.Parameters.AddWithValue("$id",id);
        if(Convert.ToInt64(cmd.ExecuteScalar())==0)
        {
            var path=Path.Combine(Path.GetDirectoryName(_database)!,"FusionObjects","CAD_Assembly",id+".json");
            if(File.Exists(path))throw new IOException("The new assembly JSON file already exists.");
            var model=new CAD_Assembly{AssemblyId=id,Name=name,Description=description,Version=version};
            var json=ObjectPropertyColumns.SerializeObject(model);
            cmd.CommandText="""
                INSERT INTO CAD_Assembly(RecordId,ProjectId,FusionProjectId,DesignId,DesignKind,DisplayName,JsonPath,DataJson)
                VALUES($id,$p,$f,$d,'Assembly',$name,$path,$json)
                """;
            cmd.Parameters.AddWithValue("$f",project.FusionId);cmd.Parameters.AddWithValue("$name",name);
            cmd.Parameters.AddWithValue("$path",path);cmd.Parameters.AddWithValue("$json",json);cmd.ExecuteNonQuery();
            ObjectPropertyColumns.Save(db,tx,"CAD_Assembly","RecordId",id,model);
            files[path]=json;
        }
        pending.Add((reference,marker));reference.AssemblyId=id;reference.Name=name;
    }
}
