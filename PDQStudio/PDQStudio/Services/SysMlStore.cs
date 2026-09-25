using System.IO;
using Microsoft.Data.Sqlite;

namespace PDQStudio.Services;

public sealed record SysMlProject(string Id, string ProjectId, string Name, string Description, string UModelProjectPath);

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
                    UModelProjectPath TEXT NOT NULL UNIQUE
                );
                CREATE INDEX IF NOT EXISTS IX_SysMl_ProjectId ON SysMl(ProjectId);
                """;
            command.ExecuteNonQuery();
            return connection;
        }
        catch { connection.Dispose(); throw; }
    }

    public SysMlProject Create(string projectId, string name, string? description, Action<string> createNativeProject)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(createNativeProject);
        var id = Guid.NewGuid().ToString();
        // Independent folders prevent name collisions and keep names out of filesystem paths.
        var path = Path.Combine(Path.GetDirectoryName(DatabasePath)!, "UModelProjects", id, "SystemModel.ump");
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
}
