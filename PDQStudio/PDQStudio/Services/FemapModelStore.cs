using System.IO;
using Microsoft.Data.Sqlite;

namespace PDQStudio.Services;

public sealed record FemapModelRecord(string Id, string ProjectId, string Name, string Path)
{
    public bool Exists => File.Exists(Path);
    public string Detail => Exists ? Path : "File not created yet: " + Path;
}

public sealed class FemapModelStore
{
    public string DatabasePath { get; }
    public FemapModelStore(string? databasePath = null) =>
        DatabasePath = System.IO.Path.GetFullPath(databasePath ?? SystemsLibraryStore.DefaultPath);

    private SqliteConnection Open()
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(DatabasePath)!);
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath, Pooling = false
        }.ToString());
        try
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS FEMAP (
                    Id TEXT NOT NULL PRIMARY KEY,
                    ProjectId TEXT NOT NULL,
                    Name TEXT NOT NULL CHECK(length(trim(Name)) > 0),
                    Path TEXT NOT NULL COLLATE NOCASE,
                    IsCurrent INTEGER NOT NULL DEFAULT 1 CHECK(IsCurrent IN (0,1)),
                    UNIQUE(ProjectId, Path)
                );
                CREATE INDEX IF NOT EXISTS IX_FEMAP_ProjectCurrent ON FEMAP(ProjectId,IsCurrent);
                """;
            command.ExecuteNonQuery();
            return connection;
        }
        catch { connection.Dispose(); throw; }
    }

    public FemapModelRecord SaveAsCurrent(string projectId, string name, string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        path = path.Trim();
        if (!System.IO.Path.IsPathFullyQualified(path))
            throw new ArgumentException("Choose an absolute path for the FEMAP model.", nameof(path));
        path = System.IO.Path.GetFullPath(path);
        var record = new FemapModelRecord(Guid.NewGuid().ToString(), projectId, name.Trim(), path);
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using (var clear = connection.CreateCommand())
        {
            clear.Transaction = transaction;
            clear.CommandText = "UPDATE FEMAP SET IsCurrent=0 WHERE ProjectId=$project;";
            clear.Parameters.AddWithValue("$project", projectId);
            clear.ExecuteNonQuery();
        }
        using (var save = connection.CreateCommand())
        {
            save.Transaction = transaction;
            save.CommandText = """
                INSERT INTO FEMAP(Id,ProjectId,Name,Path,IsCurrent)
                VALUES($id,$project,$name,$path,1)
                ON CONFLICT(ProjectId,Path) DO UPDATE SET Name=excluded.Name,IsCurrent=1;
                """;
            save.Parameters.AddWithValue("$id", record.Id);
            save.Parameters.AddWithValue("$project", record.ProjectId);
            save.Parameters.AddWithValue("$name", record.Name);
            save.Parameters.AddWithValue("$path", record.Path);
            save.ExecuteNonQuery();
        }
        transaction.Commit();
        return LoadCurrent(projectId)!;
    }

    public FemapModelRecord? LoadCurrent(string projectId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id,ProjectId,Name,Path FROM FEMAP
            WHERE ProjectId=$project AND IsCurrent=1
            ORDER BY rowid DESC LIMIT 1;
            """;
        command.Parameters.AddWithValue("$project", projectId);
        using var reader = command.ExecuteReader();
        return reader.Read()
            ? new(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3))
            : null;
    }
}
