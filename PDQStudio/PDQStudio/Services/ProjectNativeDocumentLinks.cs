using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace PDQStudio.Services;

internal sealed record NativeDocumentTarget(string Kind, string Scope, string NativeId, string Name,
    string Locator, string Revision = "")
{
    public static readonly string[] Kinds =
        ["Fusion Project", "Fusion Design or Drawing", "Unreal Project", "Unreal Asset or Level"];

    public static NativeDocumentTarget Read(string file, string kind)
    {
        using var stream = File.OpenRead(file);
        if (stream.Length > 32_768) throw new InvalidDataException("The target file is too large.");
        var value = JsonSerializer.Deserialize<NativeDocumentTarget>(stream, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });
        if (value is null || value.Kind != kind || string.IsNullOrWhiteSpace(value.Scope) ||
            string.IsNullOrWhiteSpace(value.NativeId) || string.IsNullOrWhiteSpace(value.Name) ||
            string.IsNullOrWhiteSpace(value.Locator) || value.Revision is null)
            throw new InvalidDataException($"Choose a target file exported for {kind}.");
        return value;
    }

    public static void Open(string kind, string locator)
    {
        if (kind.StartsWith("Fusion", StringComparison.Ordinal))
        {
            if (!Uri.TryCreate(locator, UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps ||
                !(url.Host.EndsWith(".autodesk.com", StringComparison.OrdinalIgnoreCase) ||
                  url.Host.EndsWith(".autodesk360.com", StringComparison.OrdinalIgnoreCase) ||
                  url.Host.EndsWith(".fusion360.com", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Open this target in its Fusion project. No Autodesk web link is available.");
        }
        else if (!Path.IsPathFullyQualified(locator) ||
                 !Path.GetExtension(locator).Equals(".uproject", StringComparison.OrdinalIgnoreCase) || !File.Exists(locator))
            throw new FileNotFoundException("The Unreal project is unavailable. Export the target again from its current location.", locator);
        using var process = Process.Start(new ProcessStartInfo(locator) { UseShellExecute = true });
    }
}

internal sealed partial class ProjectDocumentsStore
{
    private const string NativeLinkSchema = """
        CREATE TABLE IF NOT EXISTS ProjectDocumentIdentities (
            Id TEXT PRIMARY KEY NOT NULL,
            ProjectId TEXT NOT NULL,
            FilePath TEXT NOT NULL COLLATE NOCASE,
            UNIQUE(ProjectId, FilePath)
        );
        CREATE TABLE IF NOT EXISTS ProjectNativeDocumentTargets (
            Id TEXT PRIMARY KEY NOT NULL,
            ProjectId TEXT NOT NULL,
            Kind TEXT NOT NULL,
            ExternalScope TEXT NOT NULL,
            NativeId TEXT NOT NULL,
            Name TEXT NOT NULL,
            Locator TEXT NOT NULL,
            UNIQUE(ProjectId, Kind, ExternalScope, NativeId)
        );
        CREATE TABLE IF NOT EXISTS ProjectNativeDocumentLinks (
            ArtifactId TEXT PRIMARY KEY NOT NULL,
            DocumentId TEXT NOT NULL,
            TargetId TEXT NOT NULL
        );
        CREATE INDEX IF NOT EXISTS IX_ProjectNativeDocumentLinks_Target ON ProjectNativeDocumentLinks(TargetId);
        CREATE TRIGGER IF NOT EXISTS ProjectNativeDocumentLinkCleanup
        AFTER DELETE ON ProjectDocumentArtifacts BEGIN
            DELETE FROM ProjectNativeDocumentLinks WHERE ArtifactId = OLD.Id;
        END;
        """;

    public void AddNativeArtifact(string projectId, string file, NativeDocumentTarget target,
        string section, string requirement, string revision)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO ProjectDocumentIdentities (Id, ProjectId, FilePath)
            SELECT lower(hex(randomblob(16))), $project, $file
            WHERE EXISTS (SELECT 1 FROM ProjectDocuments WHERE ProjectId = $project AND FilePath = $file)
            ON CONFLICT(ProjectId, FilePath) DO NOTHING;
            INSERT INTO ProjectNativeDocumentTargets (Id, ProjectId, Kind, ExternalScope, NativeId, Name, Locator)
            VALUES (lower(hex(randomblob(16))), $project, $kind, $scope, $native, $name, $locator)
            ON CONFLICT(ProjectId, Kind, ExternalScope, NativeId) DO UPDATE SET
                Name = excluded.Name, Locator = excluded.Locator WHERE $revision = '';
            """;
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$file", file);
        command.Parameters.AddWithValue("$kind", target.Kind);
        command.Parameters.AddWithValue("$scope", target.Scope);
        command.Parameters.AddWithValue("$native", target.NativeId);
        command.Parameters.AddWithValue("$name", target.Name);
        command.Parameters.AddWithValue("$locator", target.Locator);
        command.Parameters.AddWithValue("$revision", revision);
        command.ExecuteNonQuery();

        command.CommandText = """
            SELECT d.Id, t.Id FROM ProjectDocumentIdentities d
            JOIN ProjectNativeDocumentTargets t ON t.ProjectId = d.ProjectId
            WHERE d.ProjectId = $project AND d.FilePath = $file
                AND t.Kind = $kind AND t.ExternalScope = $scope AND t.NativeId = $native
                AND EXISTS (SELECT 1 FROM ProjectDocuments WHERE ProjectId = $project AND FilePath = $file);
            """;
        string documentId, targetId;
        using (var reader = command.ExecuteReader())
        {
            if (!reader.Read()) throw new InvalidOperationException("The document is no longer linked to this project.");
            documentId = reader.GetString(0);
            targetId = reader.GetString(1);
        }
        command.CommandText = """
            SELECT 1 FROM ProjectNativeDocumentLinks l
            JOIN ProjectDocumentArtifacts a ON a.Id = l.ArtifactId
            WHERE l.DocumentId = $documentId AND l.TargetId = $targetId
                AND a.SectionAnchor = $section AND a.RequirementId = $requirement AND a.Revision = $revision;
            """;
        command.Parameters.AddWithValue("$documentId", documentId);
        command.Parameters.AddWithValue("$targetId", targetId);
        command.Parameters.AddWithValue("$section", section);
        command.Parameters.AddWithValue("$requirement", requirement);
        if (command.ExecuteScalar() is null)
        {
            command.CommandText = """
                INSERT INTO ProjectDocumentArtifacts
                    (Id, ProjectId, DocumentPath, Kind, SourcePath, Target, SectionAnchor, RequirementId, Revision, SourceHash)
                VALUES ($id, $project, $file, $kind, $locator, $name, $section, $requirement, $revision, '');
                INSERT INTO ProjectNativeDocumentLinks (ArtifactId, DocumentId, TargetId)
                VALUES ($id, $documentId, $targetId);
                """;
            command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("N"));
            command.ExecuteNonQuery();
        }
        transaction.Commit();
    }
}
