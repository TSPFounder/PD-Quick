using System.IO;
using Microsoft.Data.Sqlite;

namespace PDQStudio.Services;

internal sealed record ProjectDocument(string FilePath)
{
    public string Name => Path.GetFileName(FilePath);
}

internal sealed class ProjectDocumentsStore(string? databasePath = null)
{
    private readonly string database = Path.GetFullPath(databasePath ?? SystemsLibraryStore.DefaultPath);

    public IReadOnlyList<ProjectDocument> List(string projectId, string section)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT FilePath FROM ProjectDocuments
            WHERE ProjectId = $project AND Section = $section
            ORDER BY FilePath COLLATE NOCASE;
            """;
        BindScope(command, projectId, section);
        using var reader = command.ExecuteReader();
        var documents = new List<ProjectDocument>();
        while (reader.Read()) documents.Add(new ProjectDocument(reader.GetString(0)));
        return documents;
    }

    public void Add(string projectId, string section, IEnumerable<string> files)
    {
        var paths = files.Select(Path.GetFullPath).ToArray();
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO ProjectDocuments (ProjectId, Section, FilePath)
            VALUES ($project, $section, $path)
            ON CONFLICT (ProjectId, Section, FilePath) DO NOTHING;
            """;
        BindScope(command, projectId, section);
        var path = command.Parameters.Add("$path", SqliteType.Text);
        foreach (var file in paths)
        {
            path.Value = file;
            command.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    public void Remove(string projectId, string section, string file)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            DELETE FROM ProjectDocuments
            WHERE ProjectId = $project AND Section = $section AND FilePath = $path;
            """;
        BindScope(command, projectId, section);
        command.Parameters.AddWithValue("$path", file);
        command.ExecuteNonQuery();
    }

    private SqliteConnection Open()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(database)!);
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = database, Pooling = false }.ToString());
        try
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS ProjectDocuments (
                    ProjectId TEXT NOT NULL,
                    Section TEXT NOT NULL,
                    FilePath TEXT NOT NULL COLLATE NOCASE,
                    PRIMARY KEY (ProjectId, Section, FilePath)
                );
                """;
            command.ExecuteNonQuery();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private static void BindScope(SqliteCommand command, string projectId, string section)
    {
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$section", section);
    }
}
