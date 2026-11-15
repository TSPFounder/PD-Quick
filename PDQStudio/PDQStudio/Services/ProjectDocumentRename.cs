using System.IO;
using DWM.Shared.Reporting;

namespace PDQStudio.Services;

internal sealed partial class ProjectDocumentsStore
{
    public string Rename(string projectId, ProjectDocument document, string newName)
    {
        var source = Path.GetFullPath(document.FilePath);
        var extension = Path.GetExtension(source);
        var title = newName.Trim();
        if (extension.Length > 0 && title.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
            title = title[..^extension.Length].TrimEnd();
        if (title.Length == 0 || title.EndsWith('.') || title.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            IsReservedName(title.Split('.')[0].TrimEnd()))
            throw new ArgumentException("Enter a valid file name without a folder path.");

        var folder = Path.GetDirectoryName(source)!;
        var destination = Path.Combine(folder, title + extension);
        var word = extension.Equals(".docx", StringComparison.OrdinalIgnoreCase) ||
                   extension.Equals(".docm", StringComparison.OrdinalIgnoreCase);
        if (destination == source && !word) return source;
        if (!destination.Equals(source, StringComparison.OrdinalIgnoreCase) &&
            (File.Exists(destination) || Directory.Exists(destination)))
            throw new IOException("A file or folder with that name already exists.");

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.Parameters.AddWithValue("$old", source);
        command.Parameters.AddWithValue("$new", destination);
        command.CommandText = """
            SELECT ProjectId FROM ProjectDocuments WHERE FilePath = $old
            UNION SELECT ProjectId FROM ProjectDocumentArtifacts WHERE SourcePath = $old COLLATE NOCASE;
            """;
        var projects = new List<string>();
        using (var reader = command.ExecuteReader())
            while (reader.Read()) projects.Add(reader.GetString(0));
        command.CommandText = "SELECT 1 FROM ProjectDocuments WHERE ProjectId = $project AND FilePath = $old;";
        command.Parameters.AddWithValue("$project", projectId);
        if (command.ExecuteScalar() is null)
            throw new InvalidOperationException("The document is no longer linked to this project.");
        command.Parameters.RemoveAt("$project");

        var id = Guid.NewGuid().ToString("N");
        var backup = Path.Combine(folder, $".document-{id}.original");
        var staged = Path.Combine(folder, $".document-{id}.tmp");
        var moved = false;
        var installed = false;
        try
        {
            var oldHash = "";
            var newHash = "";
            if (word)
            {
                using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    oldHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(input));
                    input.Position = 0;
                    using var output = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                    input.CopyTo(output);
                }
                WordDocumentTitle.Update(staged, title, document.TemplateName, Path.GetFileNameWithoutExtension(source));
                newHash = ReportFiles.Hash(staged);
            }

            command.CommandText = """
                UPDATE ProjectDocuments SET FilePath = $new WHERE FilePath = $old;
                UPDATE ProjectDocumentTypes SET FilePath = $new WHERE FilePath = $old;
                UPDATE ProjectDocumentIdentities SET FilePath = $new WHERE FilePath = $old;
                UPDATE ProjectDocumentArtifacts SET DocumentPath = $new WHERE DocumentPath = $old;
                UPDATE ProjectDocumentArtifacts SET SourcePath = $new WHERE SourcePath = $old COLLATE NOCASE;
                UPDATE ProjectHtmlPublications SET DocumentPath = $new WHERE DocumentPath = $old;
                """;
            command.ExecuteNonQuery();

            if (word)
            {
                command.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'AnalysisReportRun';";
                if (command.ExecuteScalar() is not null)
                {
                    command.Parameters.AddWithValue("$oldHash", oldHash);
                    command.Parameters.AddWithValue("$newHash", newHash);
                    command.CommandText = """
                        UPDATE AnalysisReportRun SET DataJson = json_set(DataJson, '$.WordPath', $new, '$.WordSha256',
                            CASE WHEN json_extract(DataJson, '$.WordSha256') = $oldHash THEN $newHash
                                 ELSE json_extract(DataJson, '$.WordSha256') END)
                        WHERE json_extract(DataJson, '$.WordPath') = $old COLLATE NOCASE;
                        """;
                    command.ExecuteNonQuery();
                }
            }

            File.Move(source, backup);
            moved = true;
            if (word && ReportFiles.Hash(backup) != oldHash)
                throw new IOException("The Word document changed during rename. Save and close it, then retry.");
            File.Move(word ? staged : backup, destination);
            installed = true;
            transaction.Commit();
        }
        catch (Exception error)
        {
            try
            {
                if (installed)
                {
                    if (word) File.Delete(destination);
                    else File.Move(destination, backup);
                }
                if (moved) File.Move(backup, source);
            }
            catch (Exception restoreError)
            {
                throw new IOException($"The rename failed and the file could not be restored. Check {source}, {destination}, and {backup}.",
                    new AggregateException(error, restoreError));
            }
            throw;
        }
        finally
        {
            TryDeleteRenameFile(staged);
        }
        if (word) TryDeleteRenameFile(backup);
        foreach (var project in projects) LinksChanged?.Invoke(database, project);
        return destination;
    }

    private static void TryDeleteRenameFile(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static bool IsReservedName(string name)
    {
        var upper = name.ToUpperInvariant();
        return upper is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$" ||
            (upper.Length == 4 && (upper.StartsWith("COM", StringComparison.Ordinal) ||
                upper.StartsWith("LPT", StringComparison.Ordinal)) && "123456789¹²³".Contains(upper[3]));
    }
}
