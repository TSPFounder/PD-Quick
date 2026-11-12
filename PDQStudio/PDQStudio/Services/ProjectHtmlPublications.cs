using DWM.Shared.Integrations;

namespace PDQStudio.Services;

internal sealed record ProjectHtmlPublication(string AccountId, SharePointHtmlPublication Item, string SourceHash,
    string HtmlHash, DateTimeOffset PublishedUtc)
{
    public string Label => $"{Item.FileName} · {PublishedUtc.ToLocalTime():g}";
}

internal sealed partial class ProjectDocumentsStore
{
    public IReadOnlyList<ProjectHtmlPublication> ListHtmlPublications(string projectId, string documentPath)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT AccountId, LibraryId, ItemId, FileName, Url, SourceHash, HtmlHash, PublishedUtc
            FROM ProjectHtmlPublications WHERE ProjectId = $project AND DocumentPath = $path
            ORDER BY PublishedUtc DESC;
            """;
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$path", documentPath);
        using var reader = command.ExecuteReader();
        var rows = new List<ProjectHtmlPublication>();
        while (reader.Read())
            rows.Add(new(reader.GetString(0), new(reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4)),
                reader.GetString(5), reader.GetString(6),
                DateTimeOffset.Parse(reader.GetString(7), System.Globalization.CultureInfo.InvariantCulture)));
        return rows;
    }

    public void RecordHtmlPublication(string projectId, string documentPath, ProjectHtmlPublication publication)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO ProjectHtmlPublications
                (ProjectId, DocumentPath, AccountId, LibraryId, ItemId, FileName, Url, SourceHash, HtmlHash, PublishedUtc)
            VALUES ($project, $path, $account, $library, $item, $file, $url, $source, $hash, $date)
            ON CONFLICT (ProjectId, DocumentPath, AccountId, LibraryId, HtmlHash) DO NOTHING;
            """;
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$path", documentPath);
        command.Parameters.AddWithValue("$account", publication.AccountId);
        command.Parameters.AddWithValue("$library", publication.Item.LibraryId);
        command.Parameters.AddWithValue("$item", publication.Item.ItemId);
        command.Parameters.AddWithValue("$file", publication.Item.FileName);
        command.Parameters.AddWithValue("$url", publication.Item.Url);
        command.Parameters.AddWithValue("$source", publication.SourceHash);
        command.Parameters.AddWithValue("$hash", publication.HtmlHash);
        command.Parameters.AddWithValue("$date", publication.PublishedUtc.ToUniversalTime().ToString("O"));
        command.ExecuteNonQuery();
    }
}
