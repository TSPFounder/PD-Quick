using System.IO;
using Microsoft.Data.Sqlite;

namespace PDQStudio.Services;

public sealed record SysMlProject(string Id, string ProjectId, string Name, string Description, string UModelProjectPath)
{
    public string FileStatus => File.Exists(UModelProjectPath) ? "" : "Project file is missing.";
}

/// <summary>Native UModel projects owned by one PD Quick/RocketSim project.</summary>
public sealed class SysMlStore
{
    public string DatabasePath { get; }
    public SysMlStore(string? databasePath = null) =>
        DatabasePath = Path.GetFullPath(databasePath ?? SystemsLibraryStore.DefaultPath);

    private SqliteConnection Open()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = DatabasePath, Pooling = false }.ToString());
        try
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS SysMl (
                    Id TEXT NOT NULL PRIMARY KEY,
                    ProjectId TEXT NOT NULL,
                    Name TEXT NOT NULL CHECK(length(trim(Name)) > 0),
                    Description TEXT NOT NULL DEFAULT '',
                    UModelProjectPath TEXT NOT NULL COLLATE NOCASE,
                    UNIQUE(ProjectId, UModelProjectPath)
                );
                CREATE INDEX IF NOT EXISTS IX_SysMl_ProjectId ON SysMl(ProjectId);
                """;
            command.ExecuteNonQuery();
            UpgradeProjectPathUniqueness(connection);
            return connection;
        }
        catch { connection.Dispose(); throw; }
    }

    private static void UpgradeProjectPathUniqueness(SqliteConnection connection)
    {
        using var schema = connection.CreateCommand();
        schema.CommandText = "SELECT sql FROM sqlite_master WHERE type='table' AND name='SysMl';";
        var sql = (string?)schema.ExecuteScalar() ?? "";
        if (!System.Text.RegularExpressions.Regex.IsMatch(sql,
            @"UModelProjectPath\s+TEXT\s+NOT\s+NULL\s+UNIQUE",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase)) return;
        using var transaction = connection.BeginTransaction();
        using var migration = connection.CreateCommand();
        migration.Transaction = transaction;
        migration.CommandText = """
            CREATE TABLE SysMl_ProjectScoped (
                Id TEXT NOT NULL PRIMARY KEY,
                ProjectId TEXT NOT NULL,
                Name TEXT NOT NULL CHECK(length(trim(Name)) > 0),
                Description TEXT NOT NULL DEFAULT '',
                UModelProjectPath TEXT NOT NULL COLLATE NOCASE,
                UNIQUE(ProjectId, UModelProjectPath)
            );
            INSERT INTO SysMl_ProjectScoped SELECT Id,ProjectId,Name,Description,UModelProjectPath FROM SysMl;
            DROP TABLE SysMl;
            ALTER TABLE SysMl_ProjectScoped RENAME TO SysMl;
            CREATE INDEX IX_SysMl_ProjectId ON SysMl(ProjectId);
            """;
        migration.ExecuteNonQuery();
        transaction.Commit();
    }

    /// <summary>Links an existing UModel file without copying or changing it. Repeated adds are idempotent.</summary>
    public SysMlProject RegisterExisting(string projectId, string projectPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(projectPath);
        if (!Path.IsPathFullyQualified(projectPath) ||
            !Path.GetExtension(projectPath).Equals(".ump", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Select a UModel .ump project file in Contents.", nameof(projectPath));
        projectPath = Path.GetFullPath(projectPath);
        if (!File.Exists(projectPath))
            throw new FileNotFoundException("The selected UModel project no longer exists.", projectPath);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO SysMl(Id,ProjectId,Name,Description,UModelProjectPath)
            VALUES($id,$project,$name,'',$path)
            ON CONFLICT(ProjectId,UModelProjectPath) DO NOTHING;
            """;
        command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString());
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$name", Path.GetFileNameWithoutExtension(projectPath));
        command.Parameters.AddWithValue("$path", projectPath);
        command.ExecuteNonQuery();
        command.CommandText = """
            SELECT Id,ProjectId,Name,Description,UModelProjectPath FROM SysMl
            WHERE ProjectId=$project AND UModelProjectPath=$path;
            """;
        using var reader = command.ExecuteReader();
        if (!reader.Read()) throw new InvalidOperationException("Could not find the saved UModel project.");
        return new(reader.GetString(0),reader.GetString(1),reader.GetString(2),reader.GetString(3),reader.GetString(4));
    }
    public string SuggestProjectPath(string name)
    {
        var id = Guid.NewGuid().ToString();
        // Use a unique folder and a safe filename; preserve the display name in the database.
        var fileName = new string(name.Trim().Select(c =>
            char.IsLetterOrDigit(c) || c is ' ' or '-' or '_' ? c : '_').Take(80).ToArray()).Trim();
        if (string.IsNullOrEmpty(fileName)) fileName = "SystemModel";
        if (System.Text.RegularExpressions.Regex.IsMatch(fileName,
            @"^(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])$", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            fileName = "_" + fileName;
        return Path.Combine(Path.GetDirectoryName(DatabasePath)!, "UModelProjects", id, fileName + ".ump");
    }

    public SysMlProject Create(string projectId, string name, string? description, Action<string> createNativeProject, string? projectPath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(createNativeProject);
        var id = Guid.NewGuid().ToString();
        var path = projectPath is null ? SuggestProjectPath(name) : projectPath.Trim();
        if (!Path.IsPathFullyQualified(path) ||
            !Path.GetExtension(path).Equals(".ump", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose an absolute save path ending in .ump.", nameof(projectPath));
        path = Path.GetFullPath(path);
        if (File.Exists(path) || Directory.Exists(path))
            throw new IOException("A file or folder already exists at that location. Choose a new filename.");
        var record = new SysMlProject(id, projectId, name.Trim(), description ?? "", path);
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO SysMl(Id,ProjectId,Name,Description,UModelProjectPath)
            VALUES($id,$project,$name,$description,$path);
            """;
        command.Parameters.AddWithValue("$id", record.Id);
        command.Parameters.AddWithValue("$project", record.ProjectId);
        command.Parameters.AddWithValue("$name", record.Name);
        command.Parameters.AddWithValue("$description", record.Description);
        command.Parameters.AddWithValue("$path", record.UModelProjectPath);
        command.ExecuteNonQuery();
        try
        {
            createNativeProject(path);
            if (!File.Exists(path) || new FileInfo(path).Length == 0)
                throw new IOException("UModel did not save a project file.");
            transaction.Commit();
            return record;
        }
        catch (Exception ex)
        {
            // Disposing the transaction rolls back the row. Preserve any native file for recovery.
            throw new InvalidOperationException(
                $"The UModel project could not be registered. Any file saved at {path} has been preserved. {ex.Message}", ex);
        }
    }

    /// <summary>Include the project's original workspace file alongside projects created or linked in the database.</summary>
    public IReadOnlyList<SysMlProject> LoadForProject(string projectId, string workspaceProjectPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        if (File.Exists(workspaceProjectPath)) RegisterExisting(projectId, workspaceProjectPath);
        return Load(projectId);
    }

    public IReadOnlyList<SysMlProject> Load(string projectId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id,ProjectId,Name,Description,UModelProjectPath FROM SysMl
            WHERE ProjectId=$project ORDER BY Name COLLATE NOCASE,Id;
            """;
        command.Parameters.AddWithValue("$project", projectId);
        using var reader = command.ExecuteReader();
        var records = new List<SysMlProject>();
        while (reader.Read())
            records.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2),
                reader.GetString(3), reader.GetString(4)));
        return records;
    }

    public void UpdateDetails(string projectId, string sysMlProjectId, string name, string description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE SysMl SET Name=$name,Description=$description WHERE ProjectId=$project AND Id=$id";
        command.Parameters.AddWithValue("$name", name.Trim());
        command.Parameters.AddWithValue("$description", description ?? "");
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$id", sysMlProjectId);
        if (command.ExecuteNonQuery() != 1)
            throw new InvalidOperationException("This UModel project is no longer available in the current project.");
    }

    public bool Remove(string projectId, string sysMlProjectId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(sysMlProjectId);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM SysMl WHERE ProjectId=$project AND Id=$id";
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$id", sysMlProjectId);
        return command.ExecuteNonQuery() == 1;
    }
}
