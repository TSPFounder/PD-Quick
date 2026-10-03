using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
namespace DWM.Shared.Configuration;

/// <summary>Transactional metadata writer with optimistic revision checks for agent proposals.</summary>
public sealed partial class ConfigurationStore
{
    public string DatabasePath { get; }
    public ConfigurationStore(string databasePath) => DatabasePath = Path.GetFullPath(databasePath);
    private static string Now => DateTimeOffset.UtcNow.ToString("O");
    private static string Q(string name) => "\"" + name.Replace("\"", "\"\"") + "\"";
    private static SqliteCommand Command(SqliteConnection c, string sql, params object[] values)
    {
        var cmd = c.CreateCommand(); cmd.CommandText = sql;
        for (var i = 0; i < values.Length; i++) cmd.Parameters.AddWithValue("$" + i, values[i]);
        return cmd;
    }
    private static void Execute(SqliteConnection c, string sql, params object[] values)
    { using var cmd = Command(c, sql, values); cmd.ExecuteNonQuery(); }
    private SqliteConnection Open()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        var c = Connect(DatabasePath);
        try
        {
            Execute(c, "BEGIN IMMEDIATE");
            Execute(c, """
                CREATE TABLE IF NOT EXISTS CM_Migrations(Version INTEGER PRIMARY KEY,AppliedUtc TEXT NOT NULL);
                CREATE TABLE IF NOT EXISTS CM_Projects(ProjectId TEXT PRIMARY KEY,Revision INTEGER NOT NULL,Json TEXT NOT NULL);
                CREATE TABLE IF NOT EXISTS CM_Changes(Id TEXT PRIMARY KEY,ProjectId TEXT NOT NULL,Revision INTEGER NOT NULL,Author TEXT NOT NULL,CreatedUtc TEXT NOT NULL,Json TEXT NOT NULL);
                CREATE TABLE IF NOT EXISTS CM_ModelRevisions(ProjectId TEXT NOT NULL,ModelId TEXT NOT NULL,Revision INTEGER NOT NULL,Fingerprint TEXT NOT NULL,CreatedUtc TEXT NOT NULL,FilesJson TEXT NOT NULL,PRIMARY KEY(ProjectId,ModelId,Revision));
                CREATE TABLE IF NOT EXISTS CM_Runs(Id TEXT PRIMARY KEY,ProjectId TEXT NOT NULL,Json TEXT NOT NULL);
                CREATE TABLE IF NOT EXISTS CM_Baselines(Id TEXT PRIMARY KEY,ProjectId TEXT NOT NULL,Label TEXT NOT NULL,Directory TEXT NOT NULL,ManifestHash TEXT NOT NULL,CreatedUtc TEXT NOT NULL);
                """);
            Execute(c, "INSERT OR IGNORE INTO CM_Migrations VALUES(1,$0)", Now);
            using var v = Command(c, "SELECT MAX(Version) FROM CM_Migrations");
            if (Convert.ToInt32(v.ExecuteScalar()) != 1) throw new InvalidDataException("Newer configuration schema; upgrade this application.");
            Execute(c, "COMMIT"); return c;
        }
        catch { c.Dispose(); throw; }
    }
    private static SqliteConnection Connect(string path)
    {
        var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false, DefaultTimeout = 30 }.ToString());
        c.Open(); return c;
    }
    public ConfigurationDocument Load(string projectId)
    {
        using var c = Open(); using var cmd = Command(c, "SELECT Json FROM CM_Projects WHERE ProjectId=$0", projectId);
        return cmd.ExecuteScalar() is string json ? ConfigurationJson.Parse(json) : new() { ProjectId = projectId };
    }
    public ConfigurationDocument Save(ConfigurationDocument proposed, string author)
    {
        ValidateDocument(proposed); ArgumentException.ThrowIfNullOrWhiteSpace(author);
        var next = ConfigurationJson.Parse(ConfigurationJson.Serialize(proposed));
        using var c = Open(); Execute(c, "BEGIN IMMEDIATE");
        try
        {
            using var cmd = Command(c, "SELECT Revision FROM CM_Projects WHERE ProjectId=$0", next.ProjectId);
            if (Convert.ToInt32(cmd.ExecuteScalar() ?? 0) != next.Revision) throw new InvalidOperationException("Configuration changed. Reload and reconcile this proposal before saving.");
            next.Revision++; var json = ConfigurationJson.Serialize(next);
            Execute(c, "INSERT INTO CM_Projects VALUES($0,$1,$2) ON CONFLICT(ProjectId) DO UPDATE SET Revision=$1,Json=$2", next.ProjectId, next.Revision, json);
            Execute(c, "INSERT INTO CM_Changes VALUES($0,$1,$2,$3,$4,$5)", Guid.NewGuid().ToString(), next.ProjectId, next.Revision, author, Now, json);
            Execute(c, "COMMIT"); return next;
        }
        catch { Execute(c, "ROLLBACK"); throw; }
    }
    public static void ValidateDocument(ConfigurationDocument d)
    {
        if (d.SchemaVersion != 1) throw new InvalidDataException("Unsupported configuration schema version.");
        ArgumentException.ThrowIfNullOrWhiteSpace(d.ProjectId);
        if (d.Models is null || d.Parameters is null || d.RequiredChecks is null) throw new InvalidDataException("Configuration lists cannot be null.");
        if (d.Models.Any(m => !Guid.TryParse(m.Id, out _) || string.IsNullOrWhiteSpace(m.Name) || m.ParameterValues is null)) throw new InvalidDataException("Each model needs a GUID, name, and parameter map.");
        if (d.Models.Select(m => m.Id).Distinct().Count() != d.Models.Count) throw new InvalidDataException("Duplicate model IDs.");
        if (d.Parameters.Any(p => string.IsNullOrWhiteSpace(p.Name)) || d.Parameters.Select(p => p.Name).Distinct().Count() != d.Parameters.Count) throw new InvalidDataException("Shared parameter names must be nonempty and unique.");
        if (d.RequiredChecks.Any(string.IsNullOrWhiteSpace) || d.RequiredChecks.Distinct().Count() != d.RequiredChecks.Count) throw new InvalidDataException("Required check names must be nonempty and unique.");
        using var json = JsonDocument.Parse(d.ProjectJson);
    }
    private static void EnsureCurrent(SqliteConnection c, ConfigurationDocument d)
    {
        using var cmd = Command(c, "SELECT Json FROM CM_Projects WHERE ProjectId=$0", d.ProjectId);
        if (!Equals(cmd.ExecuteScalar(), ConfigurationJson.Serialize(d))) throw new InvalidOperationException("Save or reload this configuration before continuing.");
    }
    // Includes future object-property columns without depending on their CLR classes.
    private static SortedDictionary<string, List<SortedDictionary<string, object?>>> ProjectRows(SqliteConnection c, string id)
    {
        var result = new SortedDictionary<string, List<SortedDictionary<string, object?>>>(StringComparer.Ordinal);
        using var names = Command(c, "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' AND name NOT LIKE 'CM_%' ORDER BY name");
        var tables = new List<string>(); using (var r = names.ExecuteReader()) while (r.Read()) tables.Add(r.GetString(0));
        foreach (var table in tables)
        {
            var columns = new List<string>();
            using (var info = Command(c, "PRAGMA table_info(" + Q(table) + ")")) using (var r = info.ExecuteReader()) while (r.Read()) columns.Add(r.GetString(1));
            string? filter = columns.Contains("ProjectId", StringComparer.OrdinalIgnoreCase) ? "ProjectId=$0" : null;
            if (table == "MissionElement" && tables.Contains("Missions")) filter = "MissionID IN (SELECT MissionID FROM Missions WHERE ProjectId=$0)";
            if (table == "SE_System" && tables.Contains("ProjectSystem")) filter = "ID IN (SELECT SystemId FROM ProjectSystem WHERE ProjectId=$0)";
            if (filter is null) continue;
            using var query = Command(c, "SELECT * FROM " + Q(table) + " WHERE " + filter, id); using var reader = query.ExecuteReader();
            var rows = new List<SortedDictionary<string, object?>>();
            while (reader.Read())
            {
                var row = new SortedDictionary<string, object?>(StringComparer.Ordinal);
                for (int i = 0; i < reader.FieldCount; i++) row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                rows.Add(row);
            }
            result[table] = rows.OrderBy(r => ConfigurationJson.Serialize(r), StringComparer.Ordinal).ToList();
        }
        return result;
    }
    public void Discover(ConfigurationDocument d)
    {
        using var c = Open();
        foreach (var (table, rows) in ProjectRows(c, d.ProjectId)) foreach (var row in rows)
        {
            string Text(string key) => row.GetValueOrDefault(key)?.ToString() ?? "";
            var pathKey = new[] { "FilePath", "UModelProjectPath", "UnrealProjectPath", "Path" }.FirstOrDefault(row.ContainsKey);
            if (pathKey is null && table != "FusionProject") continue;
            var identity = Text("Id"); if (identity == "") identity = table == "FusionProject" ? Text("FusionId") : Text(pathKey!);
            var key = table + ":" + identity;
            if (d.Models.Any(m => m.SourceKey == key)) continue;
            var path = pathKey is null ? "" : Text(pathKey);
            if (table == "Simulations" && path.EndsWith(".uproject", StringComparison.OrdinalIgnoreCase)) path = Path.GetDirectoryName(path) ?? path;
            d.Models.Add(new() { SourceKey = key, Name = Text("Name"), Kind = table, Path = path, ExternalProjectId = table == "FusionProject" ? Text("FusionId") : "" });
        }
    }
    private static readonly HashSet<string> Excluded = new(StringComparer.OrdinalIgnoreCase)
        { ".git", ".vs", "Binaries", "DerivedDataCache", "Intermediate", "Saved", "node_modules", "bin", "obj" };
    private static IEnumerable<string> Walk(string dir)
    {
        foreach (var entry in Directory.EnumerateFileSystemEntries(dir).OrderBy(x => x, StringComparer.Ordinal))
        {
            if (Excluded.Contains(Path.GetFileName(entry))) continue;
            if ((File.GetAttributes(entry) & FileAttributes.ReparsePoint) != 0) throw new IOException("Register linked files/folders by their real path: " + entry);
            if (Directory.Exists(entry)) { foreach (var file in Walk(entry)) yield return file; } else yield return entry;
        }
    }
    public static string Resolve(ConfigurationDocument d, ConfiguredModel m) => Path.IsPathRooted(m.Path) ? Path.GetFullPath(m.Path) : Path.GetFullPath(m.Path, Path.GetFullPath(d.Workspace));
    public static string HashFile(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
    private static string HashText(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    public static List<FileRevision> Scan(ConfigurationDocument d, ConfiguredModel m)
    {
        if (string.IsNullOrWhiteSpace(m.Path)) throw new IOException("No file/export or project folder registered.");
        var path = Resolve(d, m);
        if (!File.Exists(path) && !Directory.Exists(path)) throw new FileNotFoundException("Missing model: " + path);
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new IOException("Register the real path instead of a link.");
        var files = Directory.Exists(path) ? Walk(path).ToList() : new List<string> { path };
        if (files.Count == 0) throw new IOException("Model folder is empty.");
        return files.Select(f => new FileRevision(m.Id, Directory.Exists(path) ? Path.GetRelativePath(path, f).Replace('\\', '/') : Path.GetFileName(f), HashFile(f), new FileInfo(f).Length)).ToList();
    }
    private static string ModelFingerprint(ConfiguredModel m, List<FileRevision> files) => HashText(ConfigurationJson.Serialize(new { Model = m, Files = files }));
    public void RecordRevisions(ConfigurationDocument d)
    {
        var scanned = d.Models.Select(m => (Model: m, Files: Scan(d, m))).ToList();
        using var c = Open(); Execute(c, "BEGIN IMMEDIATE");
        try
        {
            EnsureCurrent(c, d);
            foreach (var (model, files) in scanned)
            {
                var hash = ModelFingerprint(model, files);
                using var read = Command(c, "SELECT Revision,Fingerprint FROM CM_ModelRevisions WHERE ProjectId=$0 AND ModelId=$1 ORDER BY Revision DESC LIMIT 1", d.ProjectId, model.Id);
                int revision = 0; string old = "";
                using (var r = read.ExecuteReader()) if (r.Read()) { revision = r.GetInt32(0); old = r.GetString(1); }
                if (old != hash) Execute(c, "INSERT INTO CM_ModelRevisions VALUES($0,$1,$2,$3,$4,$5)", d.ProjectId, model.Id, revision + 1, hash, Now, ConfigurationJson.Serialize(files));
            }
            Execute(c, "COMMIT");
        }
        catch { Execute(c, "ROLLBACK"); throw; }
    }
    public string InputFingerprint(ConfigurationDocument d)
    {
        using var c = Open();
        EnsureCurrent(c, d);
        return HashText(ConfigurationJson.Serialize(new { Configuration = d, Records = ProjectRows(c, d.ProjectId), Files = d.Models.SelectMany(m => Scan(d, m)).ToList() }));
    }
    public List<ConfigurationRun> Runs(string projectId)
    {
        using var c = Open(); using var cmd = Command(c, "SELECT Json FROM CM_Runs WHERE ProjectId=$0 ORDER BY rowid DESC", projectId);
        using var r = cmd.ExecuteReader(); var result = new List<ConfigurationRun>();
        while (r.Read()) result.Add(JsonSerializer.Deserialize<ConfigurationRun>(r.GetString(0))!); return result;
    }
    public ConfigurationRun RecordRun(ConfigurationDocument d, string check, string toolVersion, bool passed, string report, string inputFingerprint)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(check); ArgumentException.ThrowIfNullOrWhiteSpace(toolVersion);
        if (InputFingerprint(d) != inputFingerprint) throw new InvalidOperationException("Inputs changed since the run began; run the check again.");
        var run = new ConfigurationRun(Guid.NewGuid().ToString(), check, toolVersion, passed, inputFingerprint, Path.GetFullPath(report), HashFile(report), Now);
        using var c = Open(); Execute(c, "INSERT INTO CM_Runs VALUES($0,$1,$2)", run.Id, d.ProjectId, ConfigurationJson.Serialize(run)); return run;
    }

    public string RevisionHistory(string projectId)
    {
        using var c = Open(); var rows = new List<object>();
        using (var cmd = Command(c, "SELECT ModelId,Revision,Fingerprint,CreatedUtc,FilesJson FROM CM_ModelRevisions WHERE ProjectId=$0 ORDER BY CreatedUtc DESC", projectId))
        using (var r = cmd.ExecuteReader()) while (r.Read()) rows.Add(new { ModelId = r.GetString(0), Revision = r.GetInt32(1), Fingerprint = r.GetString(2), CreatedUtc = r.GetString(3), Files = JsonSerializer.Deserialize<List<FileRevision>>(r.GetString(4)) });
        var changes = new List<object>();
        using (var cmd = Command(c, "SELECT Revision,Author,CreatedUtc,Json FROM CM_Changes WHERE ProjectId=$0 ORDER BY Revision DESC", projectId))
        using (var r = cmd.ExecuteReader()) while (r.Read()) changes.Add(new { Revision = r.GetInt32(0), Author = r.GetString(1), CreatedUtc = r.GetString(2), Configuration = ConfigurationJson.Parse(r.GetString(3)) });
        return ConfigurationJson.Serialize(new { Revisions = rows, Changes = changes, Runs = Runs(projectId) });
    }
}
