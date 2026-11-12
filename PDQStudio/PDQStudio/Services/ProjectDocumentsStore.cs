using System.IO;
using Microsoft.Data.Sqlite;

namespace PDQStudio.Services;

internal sealed record ProjectDocument(string FilePath, string? TemplateName = null)
{
    public string Name => Path.GetFileName(FilePath);
}

internal sealed partial class ProjectDocumentsStore(string? databasePath = null)
{
    private readonly string database = Path.GetFullPath(databasePath ?? SystemsLibraryStore.DefaultPath);
    internal string DatabasePath => database;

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

    public IReadOnlyList<ProjectDocument> ListProject(string projectId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT DISTINCT d.FilePath, t.TemplateName
            FROM ProjectDocuments d
            LEFT JOIN ProjectDocumentTypes t ON t.ProjectId = d.ProjectId AND t.FilePath = d.FilePath
            WHERE d.ProjectId = $project
            ORDER BY d.FilePath COLLATE NOCASE;
            """;
        command.Parameters.AddWithValue("$project", projectId);
        using var reader = command.ExecuteReader();
        var documents = new List<ProjectDocument>();
        while (reader.Read())
            documents.Add(new ProjectDocument(reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetString(1)));
        return documents;
    }

    public void Add(string projectId, string section, IEnumerable<string> files) =>
        AddLinks(projectId, section, files, null);

    public void AddTemplated(string projectId, string file, string templateName) =>
        AddLinks(projectId, "Documents", [file], templateName);

    private void AddLinks(string projectId, string section, IEnumerable<string> files, string? templateName)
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
        if (templateName is not null)
        {
            command.CommandText = """
                INSERT INTO ProjectDocumentTypes (ProjectId, FilePath, TemplateName)
                VALUES ($project, $path, $template)
                ON CONFLICT (ProjectId, FilePath) DO UPDATE SET TemplateName = excluded.TemplateName;
                """;
            command.Parameters.RemoveAt("$section");
            command.Parameters.AddWithValue("$template", templateName);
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

    public void RemoveFromProject(string projectId, string file)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            DELETE FROM ProjectDocuments WHERE ProjectId = $project AND FilePath = $path;
            DELETE FROM ProjectDocumentTypes WHERE ProjectId = $project AND FilePath = $path;
            DELETE FROM ProjectDocumentDiagramLinks WHERE ArtifactId IN
                (SELECT Id FROM ProjectDocumentArtifacts WHERE ProjectId = $project AND DocumentPath = $path);
            DELETE FROM ProjectDocumentArtifacts WHERE ProjectId = $project AND DocumentPath = $path;
            """;
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$path", file);
        command.ExecuteNonQuery();
        transaction.Commit();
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
                CREATE TABLE IF NOT EXISTS ProjectDocumentArtifacts (
                    Id TEXT PRIMARY KEY,
                    ProjectId TEXT NOT NULL,
                    DocumentPath TEXT NOT NULL COLLATE NOCASE,
                    Kind TEXT NOT NULL,
                    SourcePath TEXT NOT NULL,
                    Target TEXT NOT NULL,
                    SectionAnchor TEXT NOT NULL,
                    RequirementId TEXT NOT NULL,
                    Revision TEXT NOT NULL,
                    SourceHash TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS ProjectPairingDiagrams (
                    Id TEXT PRIMARY KEY,
                    ProjectId TEXT NOT NULL,
                    NativeId TEXT NOT NULL,
                    Title TEXT NOT NULL,
                    NativeType TEXT NOT NULL,
                    ProjectPath TEXT NOT NULL COLLATE NOCASE,
                    UNIQUE(ProjectId, ProjectPath, NativeId)
                );
                CREATE TABLE IF NOT EXISTS ProjectDocumentDiagramLinks (
                    ArtifactId TEXT PRIMARY KEY,
                    DiagramId TEXT NOT NULL,
                    DiagramElement TEXT NOT NULL
                );
                CREATE INDEX IF NOT EXISTS IX_ProjectDocumentArtifacts_Document
                    ON ProjectDocumentArtifacts(ProjectId, DocumentPath);
                CREATE TABLE IF NOT EXISTS ProjectHtmlPublications (
                    ProjectId TEXT NOT NULL,
                    DocumentPath TEXT NOT NULL COLLATE NOCASE,
                    AccountId TEXT NOT NULL,
                    LibraryId TEXT NOT NULL,
                    ItemId TEXT NOT NULL,
                    FileName TEXT NOT NULL,
                    Url TEXT NOT NULL,
                    SourceHash TEXT NOT NULL,
                    HtmlHash TEXT NOT NULL,
                    PublishedUtc TEXT NOT NULL,
                    PRIMARY KEY (ProjectId, DocumentPath, AccountId, LibraryId, HtmlHash)
                );
                CREATE TABLE IF NOT EXISTS ProjectDocumentTypes (
                    ProjectId TEXT NOT NULL,
                    FilePath TEXT NOT NULL COLLATE NOCASE,
                    TemplateName TEXT NOT NULL,
                    PRIMARY KEY (ProjectId, FilePath)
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
