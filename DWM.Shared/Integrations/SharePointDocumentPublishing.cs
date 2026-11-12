using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using DWM.Shared.Reporting;

namespace DWM.Shared.Integrations;

public sealed record SharePointHtmlPublication(string LibraryId, string ItemId, string FileName, string Url);

public sealed partial class SharePointWorkProvider
{
    public async Task<IReadOnlyList<Destination>> DocumentLibrariesAsync(CancellationToken ct)
    {
        var site = await SiteAsync(ct);
        var rows = await PagesAsync(Root + "sites/" + E(site) + "/drives?$select=id,name,driveType&$top=200", ct);
        return rows.Where(row => row.Text("driveType") == "documentLibrary" && row.Text("id").Length > 0)
            .Select(row => new Destination(row.Text("id"), row.Text("name")))
            .OrderBy(library => library.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public async Task<SharePointHtmlPublication> PublishHtmlAsync(string libraryId, WordHtmlSnapshot snapshot, CancellationToken ct)
    {
        if (snapshot.Bytes.Length is 0 or > WordHtmlSnapshot.MaximumHtmlBytes ||
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(snapshot.Bytes)) != snapshot.HtmlHash)
            throw new InvalidDataException("The HTML snapshot is missing or has changed.");
        if (!(await DocumentLibrariesAsync(ct)).Any(library => library.Id == libraryId))
            throw new ArgumentException("Select a document library from the connected SharePoint site.");

        var stem = Regex.Replace(snapshot.Title, @"[^\p{L}\p{N}_-]+", "-").Trim('-');
        if (stem.Length > 70) stem = stem[..70];
        if (stem.Length == 0) stem = "Document";
        var name = $"{stem}-{snapshot.HtmlHash[..16].ToLowerInvariant()}.html";
        var url = Root + "drives/" + E(libraryId) + "/root:/" + E(name) + ":/content?%40microsoft.graph.conflictBehavior=fail";
        using var content = new ByteArrayContent(snapshot.Bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("text/html") { CharSet = "utf-8" };
        var item = await RequestAsync(HttpMethod.Put, url, content, ct,
            headers: new Dictionary<string, string> { ["If-None-Match"] = "*" });
        var itemId = item.Text("id");
        var webUrl = item.Text("webUrl");
        if (itemId.Length == 0 || item.Text("name") != name ||
            !item.TryGetProperty("size", out var size) || !size.TryGetInt64(out var length) || length != snapshot.Bytes.Length ||
            !IsPublicationUrl(webUrl))
            throw new ProviderException("SharePoint returned unexpected publication details. Inspect the library before retrying.", uncertain: true);
        return new(libraryId, itemId, name, webUrl);
    }

    public bool IsPublicationUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "https" && uri.Port == 443 &&
        uri.UserInfo.Length == 0 && uri.Host.Equals(ValidateSiteUrl(tokens.Settings.SiteUrl).Host, StringComparison.OrdinalIgnoreCase);
}
