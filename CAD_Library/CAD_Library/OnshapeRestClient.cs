using System.IO;
using System.Net.Http;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CAD.Onshape;

public sealed record OnshapeDocument(string Host, string DocumentId, string Selector, string RevisionId)
{
    public static OnshapeDocument Parse(string value, out string? elementId)
    {
        if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort || uri.UserInfo.Length != 0)
            throw new ArgumentException("Enter an HTTPS Onshape document URL.");

        var match = Regex.Match(uri.AbsolutePath,
            @"^/documents/(?<document>[a-fA-F0-9]{24})/(?<selector>[wvm])/(?<revision>[a-fA-F0-9]{24})(?:/e/(?<element>[a-fA-F0-9]{24}))?/?$");
        if (!match.Success)
            throw new ArgumentException("Copy a document URL from an Onshape workspace or version.");

        elementId = match.Groups["element"].Success ? match.Groups["element"].Value : null;
        return new(ValidateHost(uri.IdnHost), match.Groups["document"].Value,
            match.Groups["selector"].Value, match.Groups["revision"].Value);
    }

    public static string ValidateHost(string host)
    {
        var normalized = host.Trim().ToLowerInvariant();
        if (!Regex.IsMatch(normalized, @"\A[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.onshape\.com\z"))
            throw new ArgumentException("Enter the Onshape host, such as cad.onshape.com.");
        return normalized;
    }

    internal string ContextPath()
    {
        if (!IsId(DocumentId) || !IsId(RevisionId) || Selector is not ("w" or "v" or "m"))
            throw new ArgumentException("The saved Onshape document reference is invalid.");
        return $"d/{DocumentId}/{Selector}/{RevisionId}";
    }

    internal static bool IsId(string id) => Regex.IsMatch(id, @"\A[a-fA-F0-9]{24}\z");
}

public enum OnshapeElementKind { PartStudio, Assembly, Drawing }

public sealed record OnshapeModelReference(OnshapeDocument Document, string ElementId, string Name, OnshapeElementKind Kind, string? PartId = null, string? PartName = null)
{
    public Uri BrowserUri()
    {
        if (!OnshapeDocument.IsId(ElementId))
            throw new ArgumentException("The saved Onshape tab reference is invalid.");
        var host = OnshapeDocument.ValidateHost(Document.Host);
        return new Uri($"https://{host}/documents/{Document.ContextPath()[2..]}/e/{ElementId}");
    }
}

public sealed record OnshapePart(string? Id, string Name);

public sealed partial class OnshapeRestClient(HttpClient client, string host, string accessKey, string secretKey)
{
    private readonly string host = OnshapeDocument.ValidateHost(host);

    public async Task TestConnectionAsync(CancellationToken cancellationToken = default)
    {
        var result = await SendAsync(HttpMethod.Get, "/api/users/current", null, cancellationToken);
        if (result.ValueKind != JsonValueKind.Object || !result.TryGetProperty("id", out var id) ||
            id.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(id.GetString()))
            throw new InvalidDataException("Onshape did not return an authenticated user.");
    }

    public async Task<IReadOnlyList<OnshapeModelReference>> ListModelsAsync(
        OnshapeDocument document, CancellationToken cancellationToken = default)
    {
        var context = Context(document);
        var data = await SendAsync(HttpMethod.Get, $"/api/v10/documents/{context}/elements", null, cancellationToken);
        var models = new List<OnshapeModelReference>();
        foreach (var item in data.EnumerateArray())
        {
            var kind = item.GetProperty("elementType").GetString() switch
            {
                "PARTSTUDIO" => OnshapeElementKind.PartStudio,
                "ASSEMBLY" => OnshapeElementKind.Assembly,
                "DRAWING" => OnshapeElementKind.Drawing,
                _ => (OnshapeElementKind?)null
            };
            if (kind is null)
                continue;
            var id = ReadElementId(item);
            models.Add(new(document, id, item.GetProperty("name").GetString() ?? id, kind.Value));
        }
        return models;
    }

    public async Task<IReadOnlyList<OnshapePart>> ListPartsAsync(OnshapeModelReference model,
        CancellationToken cancellationToken = default)
    {
        var context = Context(model.Document);
        if (model.Kind != OnshapeElementKind.PartStudio || !OnshapeDocument.IsId(model.ElementId))
            throw new ArgumentException("Select a valid Onshape Part Studio.");

        var path = $"/api/v9/parts/{context}/e/{model.ElementId}?withThumbnails=false&includePropertyDefaults=false";
        var data = await SendAsync(HttpMethod.Get, path, null, cancellationToken);
        var parts = new List<OnshapePart>();
        foreach (var row in data.EnumerateArray())
            if (row.TryGetProperty("partId", out var value) && value.GetString() is { Length: > 0 } id)
                parts.Add(new(id, row.GetProperty("name").GetString() ?? id));
        return parts;
    }

    public async Task<OnshapeModelReference> CreateModelAsync(OnshapeDocument document,
        string name, OnshapeElementKind kind, CancellationToken cancellationToken = default)
    {
        var context = Context(document);
        if (document.Selector != "w")
            throw new InvalidOperationException("Open a workspace URL to create a tab.");
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var resource = kind switch
        {
            OnshapeElementKind.PartStudio => "partstudios",
            OnshapeElementKind.Assembly => "assemblies",
            _ => throw new NotSupportedException("Creating this Onshape tab type is unavailable.")
        };
        var result = await SendAsync(HttpMethod.Post, $"/api/v10/{resource}/{context}",
            new { name }, cancellationToken);
        return new(document, ReadElementId(result), name, kind);
    }

    private string Context(OnshapeDocument document)
    {
        if (!StringComparer.OrdinalIgnoreCase.Equals(document.Host, host))
            throw new ArgumentException("The document URL and API credentials must use the same Onshape host.");
        return document.ContextPath();
    }

    private static string ReadElementId(JsonElement element)
    {
        if (element.TryGetProperty("id", out var value) && value.GetString() is { } id && OnshapeDocument.IsId(id))
            return id;
        throw new InvalidDataException("Onshape did not return a valid tab ID.");
    }

    private async Task<JsonElement> SendAsync(HttpMethod method, string path, object? body, CancellationToken token)
    {
        using var request = new HttpRequestMessage(method, new Uri($"https://{host}{path}"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (body is not null)
            request.Content = JsonContent.Create(body);

        var contentType = request.Content?.Headers.ContentType?.ToString() ?? "";
        var date = DateTimeOffset.UtcNow.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
        var nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var uri = request.RequestUri!;
        var canonical = string.Join("\n", method.Method, nonce, date, contentType, uri.AbsolutePath,
            uri.Query.TrimStart('?'), "").ToLowerInvariant();
        var signature = Convert.ToBase64String(HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(secretKey), Encoding.UTF8.GetBytes(canonical)));
        request.Headers.TryAddWithoutValidation("Date", date);
        request.Headers.Add("On-Nonce", nonce);
        request.Headers.Authorization = new AuthenticationHeaderValue("On", $"{accessKey}:HmacSHA256:{signature}");

        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        if (!response.IsSuccessStatusCode)
        {
            var message = response.StatusCode switch
            {
                HttpStatusCode.Unauthorized => "Onshape rejected the API keys. Check that they belong to this host.",
                HttpStatusCode.Forbidden => "The API key or account lacks permission for this operation.",
                HttpStatusCode.NotFound => "Onshape could not find the requested document, revision, or API route.",
                HttpStatusCode.TooManyRequests => "Onshape's request limit was reached. Try again later.",
                _ => $"Onshape returned HTTP {(int)response.StatusCode}."
            };
            throw new HttpRequestException(message, null, response.StatusCode);
        }

        using var stream = await response.Content.ReadAsStreamAsync(token);
        using var json = await JsonDocument.ParseAsync(stream, cancellationToken: token);
        return json.RootElement.Clone();
    }
}
