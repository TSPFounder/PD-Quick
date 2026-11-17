using System.IO;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;

namespace PDQStudio.Services;

public sealed record StakeholderRoleProperty(
    string Id, string Name, string RoleID, string RoleDescription, string Group, string DeveloperRole)
{
    public string Display => string.IsNullOrWhiteSpace(RoleDescription) ? Name : $"{Name} — {RoleDescription}";
}

public sealed record StakeholderNeedsStatementProperty(
    string Id, string Name, string NeedID, string Description, string AsAStatements,
    string INeedStatements, string SoThatStatements, bool IsSatisfied, string RoleNames,
    string AssociatedRequirementID, string AssociatedRequirementTitle)
{
    public string Display => string.IsNullOrWhiteSpace(Description) ? Name : $"{Name} — {Description}";
}

/// <summary>Stores project-owned Role and NeedsStatement properties attached to Stakeholder mission elements.</summary>
public sealed class StakeholderPropertyStore
{
    public string DatabasePath { get; }
    public StakeholderPropertyStore(string databasePath) => DatabasePath = Path.GetFullPath(databasePath);

    private SqliteConnection Open()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        var db = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = DatabasePath, Pooling = false, ForeignKeys = true }.ToString());
        try
        {
            db.Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS StakeholderRoleProperty (
                    ProjectId TEXT NOT NULL, Id TEXT NOT NULL, StakeholderElementId TEXT NOT NULL,
                    Name TEXT NOT NULL, RoleID TEXT NOT NULL, RoleDescription TEXT NOT NULL,
                    RoleGroup TEXT NOT NULL, DeveloperRole TEXT NOT NULL,
                    JsonPath TEXT NOT NULL UNIQUE, PRIMARY KEY(ProjectId,Id));
                CREATE INDEX IF NOT EXISTS IX_StakeholderRoleProperty_Owner
                    ON StakeholderRoleProperty(ProjectId,StakeholderElementId);
                CREATE TABLE IF NOT EXISTS StakeholderNeedsStatementProperty (
                    ProjectId TEXT NOT NULL, Id TEXT NOT NULL, StakeholderElementId TEXT NOT NULL,
                    Name TEXT NOT NULL, NeedID TEXT NOT NULL, Description TEXT NOT NULL,
                    AsAStatements TEXT NOT NULL, INeedStatements TEXT NOT NULL, SoThatStatements TEXT NOT NULL,
                    IsSatisfied INTEGER NOT NULL, RoleNames TEXT NOT NULL,
                    AssociatedRequirementID TEXT NOT NULL, AssociatedRequirementTitle TEXT NOT NULL,
                    JsonPath TEXT NOT NULL UNIQUE, PRIMARY KEY(ProjectId,Id));
                CREATE INDEX IF NOT EXISTS IX_StakeholderNeedsStatementProperty_Owner
                    ON StakeholderNeedsStatementProperty(ProjectId,StakeholderElementId);
                """;
            cmd.ExecuteNonQuery();
            return db;
        }
        catch { db.Dispose(); throw; }
    }

    public void Initialize() { using var db = Open(); }

    public IReadOnlyList<StakeholderRoleProperty> LoadRoles(string projectId, string stakeholderElementId)
    {
        using var db = Open(); using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT Id,Name,RoleID,RoleDescription,RoleGroup,DeveloperRole FROM StakeholderRoleProperty WHERE ProjectId=$project AND StakeholderElementId=$owner ORDER BY Name COLLATE NOCASE,Id";
        cmd.Parameters.AddWithValue("$project", projectId); cmd.Parameters.AddWithValue("$owner", stakeholderElementId);
        using var reader = cmd.ExecuteReader(); var rows = new List<StakeholderRoleProperty>();
        while (reader.Read()) rows.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2),
            reader.GetString(3), reader.GetString(4), reader.GetString(5)));
        return rows;
    }

    public IReadOnlyList<StakeholderNeedsStatementProperty> LoadNeeds(string projectId, string stakeholderElementId)
    {
        using var db = Open(); using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT Id,Name,NeedID,Description,AsAStatements,INeedStatements,SoThatStatements,IsSatisfied,RoleNames,AssociatedRequirementID,AssociatedRequirementTitle FROM StakeholderNeedsStatementProperty WHERE ProjectId=$project AND StakeholderElementId=$owner ORDER BY Name COLLATE NOCASE,Id";
        cmd.Parameters.AddWithValue("$project", projectId); cmd.Parameters.AddWithValue("$owner", stakeholderElementId);
        using var reader = cmd.ExecuteReader(); var rows = new List<StakeholderNeedsStatementProperty>();
        while (reader.Read()) rows.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2),
            reader.GetString(3), reader.GetString(4), reader.GetString(5), reader.GetString(6), reader.GetInt32(7) != 0,
            reader.GetString(8), reader.GetString(9), reader.GetString(10)));
        return rows;
    }

    public string SaveRole(string projectId, string stakeholderElementId, StakeholderRoleProperty role)
    {
        ValidateOwner(projectId, stakeholderElementId);
        ArgumentException.ThrowIfNullOrWhiteSpace(role.Name);
        if (!Enum.TryParse<SE_Library.Role.RoleGroupEnum>(role.Group, true, out var group) || !Enum.IsDefined(group))
            throw new ArgumentException("Role Group must be a valid RoleGroupEnum value.");
        if (!Enum.TryParse<SE_Library.Role.DeveloperRoleEnum>(role.DeveloperRole, true, out var developerRole) || !Enum.IsDefined(developerRole))
            throw new ArgumentException("Developer Role must be a valid DeveloperRoleEnum value.");
        var saved = role with { Name = role.Name.Trim(), Group = group.ToString(), DeveloperRole = developerRole.ToString() };
        var path = JsonPath(projectId, stakeholderElementId, "Roles", saved.Id);
        using var db = Open(); using var tx = db.BeginTransaction(); using var cmd = db.CreateCommand(); cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO StakeholderRoleProperty(ProjectId,Id,StakeholderElementId,Name,RoleID,RoleDescription,RoleGroup,DeveloperRole,JsonPath)
            VALUES($project,$id,$owner,$name,$roleId,$description,$group,$developer,$path)
            ON CONFLICT(ProjectId,Id) DO UPDATE SET Name=excluded.Name,RoleID=excluded.RoleID,
                RoleDescription=excluded.RoleDescription,RoleGroup=excluded.RoleGroup,
                DeveloperRole=excluded.DeveloperRole,JsonPath=excluded.JsonPath
            WHERE StakeholderRoleProperty.StakeholderElementId=excluded.StakeholderElementId;
            """;
        Add(cmd, "$project", projectId); Add(cmd, "$id", saved.Id); Add(cmd, "$owner", stakeholderElementId);
        Add(cmd, "$name", saved.Name); Add(cmd, "$roleId", saved.RoleID); Add(cmd, "$description", saved.RoleDescription);
        Add(cmd, "$group", saved.Group); Add(cmd, "$developer", saved.DeveloperRole); Add(cmd, "$path", path);
        if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("The selected Role Property belongs to another Stakeholder.");
        WriteJsonAndCommit(path, new { ProjectId = projectId, StakeholderElementId = stakeholderElementId, Role = saved }, tx);
        return path;
    }

    public string SaveNeed(string projectId, string stakeholderElementId, StakeholderNeedsStatementProperty need)
    {
        ValidateOwner(projectId, stakeholderElementId);
        ArgumentException.ThrowIfNullOrWhiteSpace(need.Name);
        var saved = need with { Name = need.Name.Trim() };
        var path = JsonPath(projectId, stakeholderElementId, "NeedsStatements", saved.Id);
        using var db = Open(); using var tx = db.BeginTransaction(); using var cmd = db.CreateCommand(); cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO StakeholderNeedsStatementProperty(ProjectId,Id,StakeholderElementId,Name,NeedID,Description,AsAStatements,INeedStatements,SoThatStatements,IsSatisfied,RoleNames,AssociatedRequirementID,AssociatedRequirementTitle,JsonPath)
            VALUES($project,$id,$owner,$name,$needId,$description,$asA,$iNeed,$soThat,$satisfied,$roles,$requirementId,$requirementTitle,$path)
            ON CONFLICT(ProjectId,Id) DO UPDATE SET Name=excluded.Name,NeedID=excluded.NeedID,
                Description=excluded.Description,AsAStatements=excluded.AsAStatements,
                INeedStatements=excluded.INeedStatements,SoThatStatements=excluded.SoThatStatements,
                IsSatisfied=excluded.IsSatisfied,RoleNames=excluded.RoleNames,
                AssociatedRequirementID=excluded.AssociatedRequirementID,
                AssociatedRequirementTitle=excluded.AssociatedRequirementTitle,JsonPath=excluded.JsonPath
            WHERE StakeholderNeedsStatementProperty.StakeholderElementId=excluded.StakeholderElementId;
            """;
        Add(cmd, "$project", projectId); Add(cmd, "$id", saved.Id); Add(cmd, "$owner", stakeholderElementId);
        Add(cmd, "$name", saved.Name); Add(cmd, "$needId", saved.NeedID); Add(cmd, "$description", saved.Description);
        Add(cmd, "$asA", saved.AsAStatements); Add(cmd, "$iNeed", saved.INeedStatements); Add(cmd, "$soThat", saved.SoThatStatements);
        Add(cmd, "$satisfied", saved.IsSatisfied ? 1 : 0); Add(cmd, "$roles", saved.RoleNames);
        Add(cmd, "$requirementId", saved.AssociatedRequirementID); Add(cmd, "$requirementTitle", saved.AssociatedRequirementTitle);
        Add(cmd, "$path", path);
        if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("The selected NeedsStatement Property belongs to another Stakeholder.");
        WriteJsonAndCommit(path, new { ProjectId = projectId, StakeholderElementId = stakeholderElementId, NeedsStatement = saved }, tx);
        return path;
    }

    public bool RemoveRole(string projectId, string stakeholderElementId, string id) =>
        Remove(projectId, stakeholderElementId, id, "StakeholderRoleProperty", "Roles");

    public bool RemoveNeed(string projectId, string stakeholderElementId, string id) =>
        Remove(projectId, stakeholderElementId, id, "StakeholderNeedsStatementProperty", "NeedsStatements");

    public void SaveCollections(string projectId, string stakeholderElementId,
        IEnumerable<StakeholderRoleProperty> roles, IEnumerable<StakeholderNeedsStatementProperty> needs)
    {
        foreach (var role in roles) SaveRole(projectId, stakeholderElementId, role);
        foreach (var need in needs) SaveNeed(projectId, stakeholderElementId, need);
    }

    private bool Remove(string projectId, string owner, string id, string table, string folder)
    {
        ValidateOwner(projectId, owner);
        var path = JsonPath(projectId, owner, folder, id);
        using var db = Open(); using var tx = db.BeginTransaction(); using var cmd = db.CreateCommand(); cmd.Transaction = tx;
        cmd.CommandText = $"DELETE FROM {table} WHERE ProjectId=$project AND StakeholderElementId=$owner AND Id=$id";
        Add(cmd, "$project", projectId); Add(cmd, "$owner", owner); Add(cmd, "$id", id);
        if (cmd.ExecuteNonQuery() != 1) return false;
        var previous = File.Exists(path) ? File.ReadAllBytes(path) : null;
        File.Delete(path);
        try { tx.Commit(); }
        catch { if (previous is not null) { Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllBytes(path, previous); } throw; }
        return true;
    }

    private void ValidateOwner(string projectId, string stakeholderElementId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId); ArgumentException.ThrowIfNullOrWhiteSpace(stakeholderElementId);
        new MissionsStore(DatabasePath).EnsureSchema();
        using var db = Open(); using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT COUNT(*) FROM MissionElement e
            WHERE e.ProjectId=$project AND e.MissionElementID=$owner AND e.MyType=$type;
            """;
        Add(cmd, "$project", projectId); Add(cmd, "$owner", stakeholderElementId);
        Add(cmd, "$type", (int)SE_Library.MissionElement.ElementTypeEnum.Stakeholder);
        if (Convert.ToInt64(cmd.ExecuteScalar()) != 1)
            throw new InvalidOperationException("The Stakeholder is no longer in this project. Save the Stakeholder before adding properties.");
    }

    private string JsonPath(string projectId, string owner, string folder, string id)
    {
        if (!Guid.TryParse(id, out var recordId)) throw new ArgumentException("A valid property ID is required.");
        var projectKey = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(projectId)));
        return Path.Combine(Path.GetDirectoryName(DatabasePath)!, "Stakeholders", projectKey, owner, folder, recordId + ".json");
    }

    private static void WriteJsonAndCommit(string path, object value, SqliteTransaction tx)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        var previous = File.Exists(path) ? File.ReadAllBytes(path) : null;
        var replaced = false;
        try
        {
            File.WriteAllText(temp, JsonConvert.SerializeObject(value, Formatting.Indented));
            File.Move(temp, path, true); replaced = true; tx.Commit();
        }
        catch
        {
            if (replaced) { if (previous is null) File.Delete(path); else File.WriteAllBytes(path, previous); }
            throw;
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    private static void Add(SqliteCommand command, string name, object value) => command.Parameters.AddWithValue(name, value ?? "");
}
