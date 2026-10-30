using System.IO;
using CAD;
using Microsoft.Data.Sqlite;

namespace PDQStudio.Services;

public sealed partial class FusionCadObjectStore
{
    private const string PendingDesignPrefix = "design:";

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
        if (reference?.AssemblyId is not { } marker || !marker.StartsWith(PendingDesignPrefix, StringComparison.Ordinal)) return;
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
