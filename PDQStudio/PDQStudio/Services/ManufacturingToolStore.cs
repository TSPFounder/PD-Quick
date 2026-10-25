using System.IO;
using System.Security.Cryptography;
using System.Text;
using CAD;
using Microsoft.Data.Sqlite;

namespace PDQStudio.Services;

/// <summary>Project-owned equipment records and individual JSON exports.</summary>
public sealed class ManufacturingToolStore
{
    public string DatabasePath { get; }
    public ManufacturingToolStore(string? databasePath = null) =>
        DatabasePath = Path.GetFullPath(databasePath ?? SystemsLibraryStore.DefaultPath);

    private SqliteConnection Open()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = DatabasePath, Pooling = false }.ToString());
        try
        {
            db.Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS ManufacturingTools (
                    ProjectId TEXT NOT NULL CHECK(length(trim(ProjectId)) > 0),
                    Id TEXT NOT NULL,
                    Name TEXT NOT NULL CHECK(length(trim(Name)) > 0),
                    Description TEXT NOT NULL, ToolType INTEGER NOT NULL,
                    Manufacturer TEXT NOT NULL, Model TEXT NOT NULL,
                    SerialNumber TEXT NOT NULL, Location TEXT NOT NULL, Notes TEXT NOT NULL,
                    JsonPath TEXT NOT NULL UNIQUE,
                    PRIMARY KEY(ProjectId, Id)
                );
                """;
            cmd.ExecuteNonQuery();
            return db;
        }
        catch { db.Dispose(); throw; }
    }
    public void Initialize() { using var db = Open(); }

    public string GetJsonPath(string projectId, string toolId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        if (!Guid.TryParse(toolId, out var id)) throw new ArgumentException("A valid tool ID is required.");
        var projectKey = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(projectId)));
        return Path.Combine(Path.GetDirectoryName(DatabasePath)!, "ManufacturingTools", projectKey, id + ".json");
    }

    /// <summary>Create or update a tool within its project. Failed file writes roll back the database.</summary>
    public string Save(string projectId, ManufacturingTool tool)
    {
        using var db = Open();
        using var tx = db.BeginTransaction();
        var export = SaveInTransaction(db, tx, projectId, tool);
        var path = export.Key;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        var backup = path + "." + Guid.NewGuid().ToString("N") + ".bak";
        var existed = File.Exists(path); var replaced = false;
        try
        {
            File.WriteAllText(temp, export.Value);
            if (existed) File.Replace(temp, path, backup); else File.Move(temp, path);
            replaced = true;
            tx.Commit();
        }
        catch
        {
            if (replaced) { if (existed) File.Move(backup, path, true); else File.Delete(path); }
            throw;
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
        try { if (File.Exists(backup)) File.Delete(backup); } catch (IOException) { }
        return path;
    }

    /// <summary>Save equipment on the caller's transaction; the caller commits its JSON with the owning design.</summary>
    internal KeyValuePair<string, string> SaveInTransaction(SqliteConnection db, SqliteTransaction tx,
        string projectId, ManufacturingTool tool)
    {
        ArgumentNullException.ThrowIfNull(tool);
        if (string.IsNullOrWhiteSpace(tool.Name)) throw new ArgumentException("Enter a tool name.");
        if (!Enum.IsDefined(tool.ToolType)) throw new ArgumentException("Choose a valid tool type.");
        var path = GetJsonPath(projectId, tool.Id);
        // Work on a copy so validation or storage failures do not mutate the caller's object.
        var saved = (ManufacturingTool)ObjectPropertyColumns.DeserializeObject(ObjectPropertyColumns.SerializeObject(tool), typeof(ManufacturingTool));
        saved.Name = saved.Name.Trim();
        saved.Description ??= ""; saved.Manufacturer ??= ""; saved.Model ??= "";
        saved.SerialNumber ??= ""; saved.Location ??= ""; saved.Notes ??= "";
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO ManufacturingTools(ProjectId,Id,Name,Description,ToolType,Manufacturer,Model,SerialNumber,Location,Notes,JsonPath)
            VALUES($project,$id,$name,$description,$type,$manufacturer,$model,$serial,$location,$notes,$path)
            ON CONFLICT(ProjectId,Id) DO UPDATE SET Name=excluded.Name,Description=excluded.Description,
                ToolType=excluded.ToolType,Manufacturer=excluded.Manufacturer,Model=excluded.Model,
                SerialNumber=excluded.SerialNumber,Location=excluded.Location,Notes=excluded.Notes,JsonPath=excluded.JsonPath;
            """;
        cmd.Parameters.AddWithValue("$project", projectId); cmd.Parameters.AddWithValue("$id", saved.Id);
        cmd.Parameters.AddWithValue("$name", saved.Name); cmd.Parameters.AddWithValue("$description", saved.Description);
        cmd.Parameters.AddWithValue("$type", (int)saved.ToolType); cmd.Parameters.AddWithValue("$manufacturer", saved.Manufacturer);
        cmd.Parameters.AddWithValue("$model", saved.Model); cmd.Parameters.AddWithValue("$serial", saved.SerialNumber);
        cmd.Parameters.AddWithValue("$location", saved.Location); cmd.Parameters.AddWithValue("$notes", saved.Notes);
        cmd.Parameters.AddWithValue("$path", path); cmd.ExecuteNonQuery();
        return new(path, ObjectPropertyColumns.SerializeObject(new { ProjectId = projectId, Tool = saved }));
    }

    public IReadOnlyList<ManufacturingTool> Load(string projectId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        using var db = Open(); using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT Id,Name,Description,ToolType,Manufacturer,Model,SerialNumber,Location,Notes FROM ManufacturingTools WHERE ProjectId=$project ORDER BY Name COLLATE NOCASE,Id";
        cmd.Parameters.AddWithValue("$project", projectId);
        using var reader = cmd.ExecuteReader(); var tools = new List<ManufacturingTool>();
        while (reader.Read()) tools.Add(new ManufacturingTool {
            Id=reader.GetString(0), Name=reader.GetString(1), Description=reader.GetString(2),
            ToolType=(ManufacturingTool.ToolTypeEnum)reader.GetInt32(3), Manufacturer=reader.GetString(4),
            Model=reader.GetString(5), SerialNumber=reader.GetString(6), Location=reader.GetString(7), Notes=reader.GetString(8)
        });
        return tools;
    }
}
