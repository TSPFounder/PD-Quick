using System.IO;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace PDQStudio.Services;

public sealed class EquipmentPlacement
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string ToolId { get; set; } = "";
    public string Name { get; set; } = "Equipment";
    public string AssetPath { get; set; } = "";
    public double X { get; set; }
    public double Y { get; set; }
    public double Z { get; set; }
    public double Yaw { get; set; }
    public double Pitch { get; set; }
    public double Roll { get; set; }
    public bool Visible { get; set; } = true;
    public string MaterialPath { get; set; } = "";
    public string ActorPath { get; set; } = "";
}

public sealed class FacilityLayout
{
    public string ProjectId { get; set; } = "";
    public string UnrealProjectPath { get; set; } = "";
    public string LevelPath { get; set; } = "";
    public string Endpoint { get; set; } = "http://127.0.0.1:8000/mcp";
    public List<EquipmentPlacement> Placements { get; set; } = new();
}

/// <summary>One facility layout per PD Quick project. JSON exports and relational rows are committed together.</summary>
public sealed class UnrealFacilityStore
{
    public string DatabasePath { get; }
    public UnrealFacilityStore(string? path = null) => DatabasePath = Path.GetFullPath(path ?? SystemsLibraryStore.DefaultPath);
    public static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };
    private SqliteConnection Open()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = DatabasePath, ForeignKeys = true, Pooling = false }.ToString());
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS FacilityLayouts(ProjectId TEXT PRIMARY KEY, UnrealProjectPath TEXT NOT NULL,
                LevelPath TEXT NOT NULL, Endpoint TEXT NOT NULL, JsonPath TEXT NOT NULL, SnapshotJson TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS UnrealAssetMappings(ProjectId TEXT NOT NULL, ToolId TEXT NOT NULL, AssetPath TEXT NOT NULL,
                PRIMARY KEY(ProjectId,ToolId), FOREIGN KEY(ProjectId) REFERENCES FacilityLayouts(ProjectId) ON DELETE CASCADE);
            CREATE TABLE IF NOT EXISTS EquipmentPlacements(ProjectId TEXT NOT NULL, Id TEXT NOT NULL, ToolId TEXT NOT NULL,
                Name TEXT NOT NULL, AssetPath TEXT NOT NULL, X REAL NOT NULL,Y REAL NOT NULL,Z REAL NOT NULL,
                Yaw REAL NOT NULL,Pitch REAL NOT NULL,Roll REAL NOT NULL,Visible INTEGER NOT NULL,
                MaterialPath TEXT NOT NULL,ActorPath TEXT NOT NULL, PRIMARY KEY(ProjectId,Id),
                FOREIGN KEY(ProjectId) REFERENCES FacilityLayouts(ProjectId) ON DELETE CASCADE);
            """;
        try { command.ExecuteNonQuery(); return db; } catch { db.Dispose(); throw; }
    }
    public FacilityLayout Load(string projectId)
    {
        ValidateProject(projectId);
        using var db = Open(); using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT SnapshotJson FROM FacilityLayouts WHERE ProjectId=$p";
        cmd.Parameters.AddWithValue("$p", projectId);
        return cmd.ExecuteScalar() is string json ? JsonSerializer.Deserialize<FacilityLayout>(json, JsonOptions)! : new() { ProjectId = projectId };
    }
    private static void ValidateProject(string projectId)
    {
        if (!Guid.TryParse(projectId, out _)) throw new ArgumentException("A valid project ID is required.");
    }
    public string Save(FacilityLayout layout)
    {
        ValidateProject(layout.ProjectId);
        if (layout.Placements.Select(p => p.Id).Distinct().Count() != layout.Placements.Count) throw new ArgumentException("Duplicate placement IDs.");
        foreach (var p in layout.Placements)
        {
            if (!Guid.TryParse(p.Id, out _) || !Guid.TryParse(p.ToolId, out _) || string.IsNullOrWhiteSpace(p.Name)) throw new ArgumentException("Equipment needs a valid ID, tool and name.");
            if (new[] { p.X,p.Y,p.Z,p.Yaw,p.Pitch,p.Roll }.Any(v => !double.IsFinite(v))) throw new ArgumentException("Positions and angles must be finite numbers.");
        }
        if (layout.Placements.GroupBy(p => p.ToolId).Any(g => g.Select(p => p.AssetPath).Distinct().Count() > 1)) throw new ArgumentException("Instances of the same equipment must use the same asset mapping.");
        var path = Path.Combine(Path.GetDirectoryName(DatabasePath)!, "FacilityLayouts", Guid.Parse(layout.ProjectId) + ".json");
        var json = JsonSerializer.Serialize(layout, JsonOptions);
        using var db = Open(); using var tx = db.BeginTransaction();
        void Run(string sql, params (string, object)[] values)
        {
            using var cmd = db.CreateCommand(); cmd.Transaction = tx; cmd.CommandText = sql;
            foreach (var (key, value) in values) cmd.Parameters.AddWithValue(key, value);
            cmd.ExecuteNonQuery();
        }
        Run("INSERT INTO FacilityLayouts VALUES($p,$u,$l,$e,$f,$j) ON CONFLICT(ProjectId) DO UPDATE SET UnrealProjectPath=$u,LevelPath=$l,Endpoint=$e,JsonPath=$f,SnapshotJson=$j",
            ("$p",layout.ProjectId),("$u",layout.UnrealProjectPath),("$l",layout.LevelPath),("$e",layout.Endpoint),("$f",path),("$j",json));
        Run("DELETE FROM EquipmentPlacements WHERE ProjectId=$p", ("$p",layout.ProjectId));
        Run("DELETE FROM UnrealAssetMappings WHERE ProjectId=$p", ("$p",layout.ProjectId));
        foreach (var p in layout.Placements)
        {
            Run("INSERT OR REPLACE INTO UnrealAssetMappings VALUES($p,$t,$a)", ("$p",layout.ProjectId),("$t",p.ToolId),("$a",p.AssetPath));
            Run("INSERT INTO EquipmentPlacements VALUES($p,$i,$t,$n,$a,$x,$y,$z,$yaw,$pitch,$roll,$v,$m,$actor)",
                ("$p",layout.ProjectId),("$i",p.Id),("$t",p.ToolId),("$n",p.Name),("$a",p.AssetPath),
                ("$x",p.X),("$y",p.Y),("$z",p.Z),("$yaw",p.Yaw),("$pitch",p.Pitch),("$roll",p.Roll),
                ("$v",p.Visible ? 1 : 0),("$m",p.MaterialPath),("$actor",p.ActorPath));
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid() + ".tmp"; var backup = temp + ".bak";
        var existed = File.Exists(path); var replaced = false;
        try
        {
            File.WriteAllText(temp, json);
            if (existed) File.Replace(temp, path, backup); else File.Move(temp, path);
            replaced = true; tx.Commit();
        }
        catch { if (replaced) { if (existed) File.Move(backup,path,true); else File.Delete(path); } throw; }
        finally { if (File.Exists(temp)) File.Delete(temp); }
        try { if (File.Exists(backup)) File.Delete(backup); } catch (IOException) { }
        return path;
    }
    public static void ArrangeRows(IReadOnlyList<EquipmentPlacement> items, int columns, double spacingMetres)
    {
        if (columns < 1 || !double.IsFinite(spacingMetres) || spacingMetres <= 0) throw new ArgumentException("Enter positive columns and spacing.");
        for (var i=0;i<items.Count;i++) { items[i].X = i % columns * spacingMetres; items[i].Y = i / columns * spacingMetres; }
    }
}
