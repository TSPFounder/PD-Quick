using System.IO;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SE_Library;

namespace PDQStudio.Services;

public sealed record WbsRecord(string Id, string ProjectId, string Name, string Version, string JsonPath, string? SystemId = null)
{
    public bool IsReference => ProjectId == WbsStore.ReferenceProjectId;
}

/// <summary>Project-owned WBS snapshots. JSON contains domain data, never live manager/workbook services.</summary>
public sealed class WbsStore
{
    public const string ReferenceProjectId = "standard:MIL-STD-881C";
    public string DatabasePath { get; }
    public WbsStore(string? databasePath = null) => DatabasePath = Path.GetFullPath(databasePath ?? SystemsLibraryStore.DefaultPath);
    private SqliteConnection Connect()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = DatabasePath, Pooling = false, ForeignKeys = true }.ToString());
        try
        {
            db.Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS WBS (
                    Id TEXT PRIMARY KEY, ProjectId TEXT NOT NULL, Name TEXT NOT NULL,
                    Version TEXT NOT NULL, JsonPath TEXT NOT NULL UNIQUE,
                    DataJson TEXT NOT NULL, CreatedUtc TEXT NOT NULL);
                CREATE INDEX IF NOT EXISTS IX_WBS_ProjectId ON WBS(ProjectId);
                """;
            cmd.ExecuteNonQuery();
            using var columns = db.CreateCommand();
            columns.CommandText = "PRAGMA table_info(WBS)";
            using var reader = columns.ExecuteReader();
            var hasSystemId = false;
            while (reader.Read()) hasSystemId |= reader.GetString(1) == "SystemId";
            reader.Close();
            if (!hasSystemId)
            {
                cmd.CommandText = "ALTER TABLE WBS ADD COLUMN SystemId TEXT NULL";
                cmd.ExecuteNonQuery();
            }
            return db;
        }
        catch { db.Dispose(); throw; }
    }

    public IReadOnlyList<WbsRecord> Load(string projectId)
    {
        using var db = Connect();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT Id,ProjectId,Name,Version,JsonPath,SystemId FROM WBS WHERE ProjectId=$project OR ProjectId='standard:MIL-STD-881C' ORDER BY Name,CreatedUtc";
        cmd.Parameters.AddWithValue("$project", projectId);
        using var reader = cmd.ExecuteReader();
        var rows = new List<WbsRecord>();
        while (reader.Read()) rows.Add(new(reader.GetString(0),reader.GetString(1),reader.GetString(2),reader.GetString(3),reader.GetString(4),reader.IsDBNull(5) ? null : reader.GetString(5)));
        return rows;
    }

    public WbsRecord Create(string projectId, string name, string version, int controlAccountLevel, WBS_Manager manager, string? templateId = null, string? systemId = null, IReadOnlyList<WbsSpreadsheetRow>? spreadsheet = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        ArgumentNullException.ThrowIfNull(manager);
        if (controlAccountLevel < 0) throw new ArgumentOutOfRangeException(nameof(controlAccountLevel));
        var id = Guid.NewGuid().ToString();
        var path = Path.Combine(Path.GetDirectoryName(DatabasePath)!, "WBS", id + ".json");
        var wbs = new WorkBreakdownStructure(name.Trim(), version.Trim(), path) { ControlAccountLevel = controlAccountLevel };
        using var db = Connect();
        using var transaction = db.BeginTransaction();
        if (systemId is not null)
        {
            using var check = db.CreateCommand();
            check.Transaction = transaction;
            check.CommandText = "SELECT COUNT(*) FROM SE_System s JOIN ProjectSystem p ON p.SystemId=s.ID WHERE p.ProjectId=$project AND s.ID=$system AND s.SystemType IN ($soi,$sos)";
            check.Parameters.AddWithValue("$project", projectId);
            check.Parameters.AddWithValue("$system", systemId);
            check.Parameters.AddWithValue("$soi", (int)SE_System.SystemTypeEnum.SoI);
            check.Parameters.AddWithValue("$sos", (int)SE_System.SystemTypeEnum.SoS);
            if (Convert.ToInt64(check.ExecuteScalar()) != 1)
                throw new InvalidOperationException("Select a system in this project whose type is SoI or SoS. The selected system may have changed or been removed.");
        }
        if(templateId is not null && spreadsheet is not null)throw new ArgumentException("Choose either a standard template or a spreadsheet.");
        var elements = spreadsheet is not null ? ImportRows(db,transaction,spreadsheet,id) : templateId is null ? new List<Dictionary<string, object>>() : CopyTemplate(db, transaction, templateId, id, projectId);
        var snapshot = JObject.FromObject(wbs);
        snapshot["SystemId"] = systemId;
        if (templateId is not null || spreadsheet is not null)
        {
            if(templateId is not null)snapshot["TemplateWbsId"] = templateId;
            snapshot["WbsElements"] = JArray.FromObject(elements);
        }
        var json = snapshot.ToString(Formatting.Indented);
        using var cmd = db.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = "INSERT INTO WBS(Id,ProjectId,Name,Version,JsonPath,DataJson,CreatedUtc,SystemId) VALUES($id,$project,$name,$version,$path,$json,$utc,$system)";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$project", projectId);
        cmd.Parameters.AddWithValue("$name", wbs.Name);
        cmd.Parameters.AddWithValue("$version", wbs.Version);
        cmd.Parameters.AddWithValue("$path", path);
        cmd.Parameters.AddWithValue("$json", json);
        cmd.Parameters.AddWithValue("$system", (object?)systemId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$utc", DateTime.UtcNow.ToString("O"));
        cmd.ExecuteNonQuery();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var created = new List<string>();
        try
        {
            void WriteNew(string file, string content)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                using var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write);
                created.Add(file);
                using var writer = new StreamWriter(stream);
                writer.Write(content);
            }
            WriteNew(path, json);
            foreach (var element in elements)
            {
                using var insert = db.CreateCommand();
                insert.Transaction = transaction;
                var columns = element.Keys.ToArray();
                insert.CommandText = $"INSERT INTO WBS_Element ({string.Join(",", columns.Select(c => "\"" + c.Replace("\"", "\"\"") + "\""))}) VALUES ({string.Join(",", columns.Select((_, i) => "$p" + i))})";
                for (var i = 0; i < columns.Length; i++) insert.Parameters.AddWithValue("$p" + i, element[columns[i]] ?? DBNull.Value);
                insert.ExecuteNonQuery();
                WriteNew((string)element["JsonPath"], JsonConvert.SerializeObject(element, Formatting.Indented));
            }
            transaction.Commit();
        }
        catch { foreach (var file in created) File.Delete(file); throw; }
        wbs.Manager = manager;
        manager.MyWBSes.Add(wbs);
        manager.CurrentWBS = wbs;
        return new(id, projectId, wbs.Name, wbs.Version, path, systemId);
    }

    private List<Dictionary<string,object>> ImportRows(SqliteConnection db,SqliteTransaction tx,IReadOnlyList<WbsSpreadsheetRow> input,string wbsId)
    {
        if(input.Count==0)throw new ArgumentException("The spreadsheet contains no elements.");
        using(var cmd=db.CreateCommand())
        {
            cmd.Transaction=tx;cmd.CommandText="CREATE TABLE IF NOT EXISTS WBS_Element (Id TEXT PRIMARY KEY,WbsId TEXT NOT NULL REFERENCES WBS(Id),Name TEXT NOT NULL,Description TEXT NOT NULL,Code TEXT NOT NULL,ElementType INTEGER NOT NULL,JsonPath TEXT NOT NULL UNIQUE,UNIQUE(WbsId,Code))";cmd.ExecuteNonQuery();
            cmd.CommandText="PRAGMA table_info(WBS_Element)";var columns=new HashSet<string>(StringComparer.OrdinalIgnoreCase);using(var r=cmd.ExecuteReader())while(r.Read())columns.Add(r.GetString(1));
            foreach(var column in new[]{"ParentId","ParentCode","ControlAccount"})if(!columns.Contains(column)){cmd.CommandText="ALTER TABLE WBS_Element ADD COLUMN \""+column+"\" TEXT NULL";cmd.ExecuteNonQuery();}
        }
        var ids=new Dictionary<string,string>(StringComparer.Ordinal);var rows=new List<Dictionary<string,object>>();
        foreach(var item in input)
        {
            var id=Guid.NewGuid().ToString();if(!ids.TryAdd(item.Code,id))throw new ArgumentException("Duplicate WBS number "+item.Code);
            var parent=item.ParentCode is null ? null : ids.GetValueOrDefault(item.ParentCode)??throw new ArgumentException("Missing parent "+item.ParentCode);
            rows.Add(new(){["Id"]=id,["WbsId"]=wbsId,["Name"]=item.Name,["Description"]="",["Code"]=item.Code,["ElementType"]=(int)MissionElement.ElementTypeEnum.Other,
                ["JsonPath"]=Path.Combine(Path.GetDirectoryName(DatabasePath)!,"WBS","Elements",id+".json"),["ParentId"]=parent!,["ParentCode"]=item.ParentCode!,["ControlAccount"]=item.ControlAccount});
        }
        return rows;
    }

    private List<Dictionary<string, object>> CopyTemplate(SqliteConnection db, SqliteTransaction tx, string templateId, string newWbsId, string projectId)
    {
        if (projectId == ReferenceProjectId) throw new ArgumentException("Select a project for the new WBS.");
        using var check = db.CreateCommand(); check.Transaction = tx;
        check.CommandText = "SELECT COUNT(*) FROM WBS WHERE Id=$id AND ProjectId=$reference";
        check.Parameters.AddWithValue("$id", templateId); check.Parameters.AddWithValue("$reference", ReferenceProjectId);
        if (Convert.ToInt64(check.ExecuteScalar()) != 1) throw new InvalidOperationException("The selected standard template is no longer available.");
        using var cmd = db.CreateCommand(); cmd.Transaction = tx;
        cmd.CommandText = "SELECT * FROM WBS_Element WHERE WbsId=$id";
        cmd.Parameters.AddWithValue("$id", templateId);
        using var reader = cmd.ExecuteReader();
        var rows = new List<Dictionary<string, object>>();
        while (reader.Read())
        {
            var row = new Dictionary<string, object>();
            for (var i = 0; i < reader.FieldCount; i++) row[reader.GetName(i)] = reader.IsDBNull(i) ? null! : reader.GetValue(i);
            rows.Add(row);
        }
        var ids = rows.ToDictionary(r => (string)r["Id"], _ => Guid.NewGuid().ToString());
        foreach (var row in rows)
        {
            row["Id"] = ids[(string)row["Id"]];
            row["WbsId"] = newWbsId;
            row["JsonPath"] = Path.Combine(Path.GetDirectoryName(DatabasePath)!, "WBS", "Elements", row["Id"] + ".json");
            if (row.TryGetValue("ParentId", out var parent) && parent is string parentId)
                row["ParentId"] = ids.TryGetValue(parentId, out var copyId) ? copyId : throw new InvalidDataException("The template has a missing parent element.");
        }
        return rows;
    }

    public WorkBreakdownStructure Open(string projectId, string id, WBS_Manager manager)
    {
        using var db = Connect();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT DataJson FROM WBS WHERE (ProjectId=$project OR ProjectId='standard:MIL-STD-881C') AND Id=$id";
        cmd.Parameters.AddWithValue("$project", projectId);
        cmd.Parameters.AddWithValue("$id", id);
        var json = cmd.ExecuteScalar() as string ?? throw new InvalidOperationException("This WBS is no longer in the project.");
        var wbs = JsonConvert.DeserializeObject<WorkBreakdownStructure>(json)
            ?? throw new InvalidDataException("The saved WBS is invalid.");
        // The database snapshot is authoritative; an externally edited export cannot silently replace it.
        manager.MyWBSes.RemoveAll(x => x.Path == wbs.Path);
        wbs.Manager = manager;
        manager.MyWBSes.Add(wbs);
        manager.CurrentWBS = wbs;
        return wbs;
    }

    public bool Remove(string projectId, WbsRecord record, WBS_Manager manager)
    {
        using var db = Connect();
        using var tx = db.BeginTransaction();
        using var check = db.CreateCommand();
        check.Transaction = tx;
        check.CommandText = "SELECT COUNT(*) FROM WBS WHERE ProjectId=$project AND ProjectId<>'standard:MIL-STD-881C' AND Id=$id";
        check.Parameters.AddWithValue("$project", projectId);
        check.Parameters.AddWithValue("$id", record.Id);
        if (Convert.ToInt64(check.ExecuteScalar()) == 0) return false;

        using var tables = db.CreateCommand(); tables.Transaction = tx;
        tables.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='WBS_Element'";
        if (Convert.ToInt64(tables.ExecuteScalar()) != 0)
        {
            // Remove links and elements, not the project objects referenced by the links.
            tables.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='WBS_Element_WorkItem'";
            if (Convert.ToInt64(tables.ExecuteScalar()) != 0)
            {
                using var links = db.CreateCommand(); links.Transaction = tx;
                links.CommandText = "DELETE FROM WBS_Element_WorkItem WHERE ElementId IN (SELECT Id FROM WBS_Element WHERE WbsId=$id)";
                links.Parameters.AddWithValue("$id", record.Id); links.ExecuteNonQuery();
            }
            using var elements = db.CreateCommand(); elements.Transaction = tx;
            elements.CommandText = "DELETE FROM WBS_Element WHERE WbsId=$id";
            elements.Parameters.AddWithValue("$id", record.Id); elements.ExecuteNonQuery();
        }
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "DELETE FROM WBS WHERE ProjectId=$project AND ProjectId<>'standard:MIL-STD-881C' AND Id=$id";
        cmd.Parameters.AddWithValue("$project", projectId);
        cmd.Parameters.AddWithValue("$id", record.Id);
        if (cmd.ExecuteNonQuery() == 0) return false;
        tx.Commit();
        manager.MyWBSes.RemoveAll(x => x.Path == record.JsonPath);
        if (manager.CurrentWBS?.Path == record.JsonPath) manager.CurrentWBS = null;
        // Retain the exported JSON as a recoverable copy after removing the project association.
        return true;
    }
}
