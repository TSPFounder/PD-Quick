using System.IO;
using DWM.Shared.Reporting;

namespace PDQStudio.Services;

internal sealed record ProjectDocumentArtifact(string Id, string Kind, string SourcePath, string Target,
    string SectionAnchor, string RequirementId, string Revision, string SourceHash,
    string DiagramId, string DiagramElement, bool IsNative = false)
{
    public string Label => IsNative ? $"{Kind} · {Target}" : $"{Kind} · {Path.GetFileName(SourcePath)}";
}

internal sealed partial class ProjectDocumentsStore
{
    public IReadOnlyList<ProjectDocumentArtifact> ListArtifacts(string projectId, string documentPath)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT a.Id, a.Kind, CASE WHEN a.Revision = '' THEN COALESCE(t.Locator, a.SourcePath) ELSE a.SourcePath END,
                COALESCE(t.Name, a.Target), a.SectionAnchor, a.RequirementId, a.Revision,
                a.SourceHash, COALESCE(d.DiagramId, ''), COALESCE(d.DiagramElement, ''), t.Id IS NOT NULL
            FROM ProjectDocumentArtifacts a
            LEFT JOIN ProjectDocumentDiagramLinks d ON a.Id = d.ArtifactId
            LEFT JOIN ProjectNativeDocumentLinks n ON a.Id = n.ArtifactId
            LEFT JOIN ProjectNativeDocumentTargets t ON t.Id = n.TargetId
            WHERE a.ProjectId = $project AND a.DocumentPath = $document
            ORDER BY a.Kind, a.SourcePath COLLATE NOCASE, a.Target;
            """;
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$document", documentPath);
        using var reader = command.ExecuteReader();
        var results = new List<ProjectDocumentArtifact>();
        while (reader.Read())
            results.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3),
                reader.GetString(4), reader.GetString(5), reader.GetString(6), reader.GetString(7),
                reader.GetString(8), reader.GetString(9), reader.GetBoolean(10)));
        return results;
    }

    public IReadOnlyList<ProjectDiagramChoice> ListDiagramChoices(string projectId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        var hasOosem = HasOosemDiagrams(command);
        command.CommandText = """
            SELECT Id, Title, NativeType, ProjectPath, NativeId FROM ProjectPairingDiagrams WHERE ProjectId = $project
            """ + (hasOosem ? "\n" + """
            UNION ALL
            SELECT Id, Title, NativeType, UModelProjectPath, '' FROM OOSEMCreatedDiagrams
            WHERE ProjectId = $project AND Status = 'Created' AND UModelProjectPath <> ''
            """ : "") + " ORDER BY Title COLLATE NOCASE, Id;";
        command.Parameters.AddWithValue("$project", projectId);
        using var reader = command.ExecuteReader();
        var diagrams = new List<ProjectDiagramChoice>();
        while (reader.Read())
            diagrams.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4)));
        return diagrams;
    }

    public string RegisterPairingDiagram(string projectId, string projectPath, string nativeId, string title, string nativeType)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nativeId);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO ProjectPairingDiagrams (Id, ProjectId, NativeId, Title, NativeType, ProjectPath)
            VALUES ($id, $project, $native, $title, $type, $path)
            ON CONFLICT (ProjectId, ProjectPath, NativeId) DO UPDATE SET
                Title = excluded.Title, NativeType = excluded.NativeType
            RETURNING Id;
            """;
        command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("N"));
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$native", nativeId);
        command.Parameters.AddWithValue("$title", title);
        command.Parameters.AddWithValue("$type", nativeType);
        command.Parameters.AddWithValue("$path", Path.GetFullPath(projectPath));
        return (string)command.ExecuteScalar()!;
    }

    private static bool HasOosemDiagrams(Microsoft.Data.Sqlite.SqliteCommand command)
    {
        command.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'OOSEMCreatedDiagrams';";
        return command.ExecuteScalar() is not null;
    }

    public void AddArtifact(string projectId, string documentPath, string kind, string sourcePath,
        string target, string sectionAnchor, string requirementId, string revision, ProjectDiagramChoice? diagram, string diagramElement)
    {
        var hash = ReportFiles.Hash(sourcePath);
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO ProjectDocumentArtifacts
                (Id, ProjectId, DocumentPath, Kind, SourcePath, Target, SectionAnchor, RequirementId, Revision, SourceHash)
            SELECT $id, $project, $document, $kind, $source, $target, $section, $requirement, $revision, $hash
            WHERE EXISTS (SELECT 1 FROM ProjectDocuments WHERE ProjectId = $project AND FilePath = $document);
            """;
        command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("N"));
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$document", documentPath);
        command.Parameters.AddWithValue("$kind", kind);
        command.Parameters.AddWithValue("$source", Path.GetFullPath(sourcePath));
        command.Parameters.AddWithValue("$target", target);
        command.Parameters.AddWithValue("$section", sectionAnchor);
        command.Parameters.AddWithValue("$requirement", requirementId);
        command.Parameters.AddWithValue("$revision", revision);
        command.Parameters.AddWithValue("$hash", hash);
        if (command.ExecuteNonQuery() == 0)
            throw new InvalidOperationException("The document is no longer linked to this project.");
        if (diagram is not null)
        {
            var artifactId = command.Parameters["$id"].Value;
            command.Parameters.Clear();
            var hasOosem = HasOosemDiagrams(command);
            command.CommandText = """
                INSERT INTO ProjectDocumentDiagramLinks (ArtifactId, DiagramId, DiagramElement)
                SELECT $id, $diagram, $element
                WHERE EXISTS (SELECT 1 FROM ProjectPairingDiagrams WHERE ProjectId = $project AND Id = $diagram)
                """ + (hasOosem
                    ? " OR EXISTS (SELECT 1 FROM OOSEMCreatedDiagrams WHERE ProjectId = $project AND Id = $diagram);"
                    : ";");
            command.Parameters.AddWithValue("$id", artifactId);
            command.Parameters.AddWithValue("$diagram", diagram.Id);
            command.Parameters.AddWithValue("$project", projectId);
            command.Parameters.AddWithValue("$element", diagramElement);
            if (command.ExecuteNonQuery() == 0)
                throw new InvalidOperationException("The diagram is no longer linked to this project.");
        }
        transaction.Commit();
    }

    public void RemoveArtifact(string projectId, string documentPath, string artifactId)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            DELETE FROM ProjectDocumentDiagramLinks WHERE ArtifactId IN
                (SELECT Id FROM ProjectDocumentArtifacts WHERE ProjectId = $project AND DocumentPath = $document AND Id = $id);
            DELETE FROM ProjectDocumentArtifacts
            WHERE ProjectId = $project AND DocumentPath = $document AND Id = $id;
            """;
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$document", documentPath);
        command.Parameters.AddWithValue("$id", artifactId);
        command.ExecuteNonQuery();
        transaction.Commit();
    }
}

internal sealed record ProjectDiagramChoice(string Id, string Title, string NativeType, string ProjectPath, string NativeId = "")
{
    public string Label => string.IsNullOrEmpty(NativeType) ? Title : $"{Title} ({NativeType})";
}
