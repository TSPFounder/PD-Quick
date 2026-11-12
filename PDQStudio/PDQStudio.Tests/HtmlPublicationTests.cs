using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using DWM.Shared.Integrations;
using DWM.Shared.Reporting;
using PDQStudio.Services;

namespace PDQStudio.Tests;

public sealed class HtmlPublicationTests
{
    private const string Png = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+kFt0AAAAASUVORK5CYII=";

    [Fact]
    public void WordReadingCopyEscapesMarkupAndEmbedsImages()
    {
        using var fixture = new Fixture();
        var snapshot = WordHtmlSnapshot.Read(fixture.Document);
        var html = Encoding.UTF8.GetString(snapshot.Bytes);
        Assert.Contains("<h1>", html);
        Assert.Contains("&lt;script&gt;", html);
        Assert.DoesNotContain("<script>", html);
        Assert.Contains("<th scope=\"col\">", html);
        Assert.Contains("id=\"word-546172676574\"", html);
        Assert.Contains("href=\"#word-546172676574\"", html);
        Assert.Contains("data:image/png;base64," + Png, html);
        Assert.Contains("alt=\"Diagram &amp; flow\"", html);
        Assert.DoesNotContain("javascript:", html);
        Assert.DoesNotContain("remote.example", html);
        Assert.Contains(snapshot.SourceHash, html);
        Assert.Equal(snapshot.HtmlHash, WordHtmlSnapshot.Read(fixture.Document).HtmlHash);
    }

    [Fact]
    public async Task SharePointUploadsTheExactPreviewToAConnectedLibraryAndStoresItsLink()
    {
        using var fixture = new Fixture();
        var snapshot = WordHtmlSnapshot.Read(fixture.Document);
        using var graph = new Graph();
        using var http = new HttpClient(graph);
        await using var provider = new SharePointWorkProvider(http, new Tokens());
        var library = Assert.Single(await provider.DocumentLibrariesAsync(default));
        var item = await provider.PublishHtmlAsync(library.Id, snapshot, default);
        Assert.Equal(snapshot.Bytes, graph.Upload);
        Assert.Equal("text/html", graph.MediaType);
        Assert.Equal("*", graph.Precondition);
        Assert.Contains("conflictBehavior=fail", graph.UploadQuery);
        Assert.EndsWith(".html", item.FileName);

        var store = new ProjectDocumentsStore(fixture.Database);
        var published = new ProjectHtmlPublication("account", item, snapshot.SourceHash, snapshot.HtmlHash, DateTimeOffset.UtcNow);
        store.RecordHtmlPublication("project", fixture.Document, published);
        store.RecordHtmlPublication("project", fixture.Document, published);
        var result = Assert.Single(new ProjectDocumentsStore(fixture.Database).ListHtmlPublications("project", fixture.Document));
        Assert.Equal(published, result);
        Assert.Empty(store.ListHtmlPublications("other-project", fixture.Document));
    }

    [Fact]
    public async Task ForeignLibrariesAndUntrustedResultUrlsAreRejected()
    {
        using var fixture = new Fixture();
        using var graph = new Graph { WrongHost = true };
        using var http = new HttpClient(graph);
        await using var provider = new SharePointWorkProvider(http, new Tokens());
        var snapshot = WordHtmlSnapshot.Read(fixture.Document);
        await Assert.ThrowsAsync<ArgumentException>(() => provider.PublishHtmlAsync("other-library", snapshot, default));
        Assert.Null(graph.Upload);
        await Assert.ThrowsAsync<ProviderException>(() => provider.PublishHtmlAsync("test-library", snapshot, default));
    }

    private sealed class Fixture : IDisposable
    {
        private readonly string root = Directory.CreateTempSubdirectory("html-publication-").FullName;
        public string Document => Path.Combine(root, "Design Note.docx");
        public string Database => Path.Combine(root, "app.db");

        public Fixture()
        {
            using var archive = ZipFile.Open(Document, ZipArchiveMode.Create);
            Add("word/document.xml", """
                <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"
                    xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"
                    xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main"
                    xmlns:wp="http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing">
                <w:body>
                    <w:p><w:pPr><w:pStyle w:val="Heading1"/></w:pPr>
                        <w:bookmarkStart w:name="Target"/><w:r><w:t>&lt;script&gt; Spec</w:t></w:r></w:p>
                    <w:p><w:hyperlink w:anchor="Target"><w:r><w:t>Section</w:t></w:r></w:hyperlink>
                        <w:hyperlink r:id="bad"><w:r><w:t>Untrusted link</w:t></w:r></w:hyperlink></w:p>
                    <w:tbl><w:tr><w:trPr><w:tblHeader/></w:trPr>
                        <w:tc><w:p><w:r><w:t>Results</w:t></w:r></w:p></w:tc></w:tr></w:tbl>
                    <w:p><w:r><w:drawing><wp:docPr descr="Diagram &amp; flow"/><a:blip r:embed="figure"/></w:drawing>
                        <w:drawing><a:blip r:link="remote"/></w:drawing></w:r></w:p>
                </w:body></w:document>
                """);
            Add("word/_rels/document.xml.rels", """
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                    <Relationship Id="figure" Target="media/diagram.png"/>
                    <Relationship Id="bad" Target="javascript:alert(1)" TargetMode="External"/>
                    <Relationship Id="remote" Target="https://remote.example/diagram.png" TargetMode="External"/>
                </Relationships>
                """);
            using var image = archive.CreateEntry("word/media/diagram.png").Open();
            image.Write(Convert.FromBase64String(Png));

            void Add(string path, string text)
            {
                using var writer = new StreamWriter(archive.CreateEntry(path).Open());
                writer.Write(text);
            }
        }

        public void Dispose() => Directory.Delete(root, true);
    }

    private sealed class Tokens : ISharePointTokenSource
    {
        public SharePointConnectionSettings Settings { get; } =
            new("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa", "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb",
                "https://tenant.sharepoint.com/sites/Engineering");
        public Task<string> GetTokenAsync(bool interactive, CancellationToken ct) => Task.FromResult("test-token");
    }

    private sealed class Graph : HttpMessageHandler
    {
        public byte[]? Upload;
        public string? MediaType;
        public string? Precondition;
        public string? UploadQuery;
        public bool WrongHost;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal("graph.microsoft.com", request.RequestUri!.Host);
            Assert.Equal("test-token", request.Headers.Authorization!.Parameter);
            var path = Uri.UnescapeDataString(request.RequestUri.AbsolutePath);
            if (path.EndsWith("/drives"))
                return Response(new { value = new[] { new { id = "test-library", name = "Engineering", driveType = "documentLibrary" } } });
            if (request.Method == HttpMethod.Put)
            {
                Assert.StartsWith("/v1.0/drives/test-library/root:/", path);
                var name = path.Split('/')[5].TrimEnd(':');
                Upload = await request.Content!.ReadAsByteArrayAsync(ct);
                MediaType = request.Content.Headers.ContentType!.MediaType;
                Precondition = request.Headers.IfNoneMatch.Single().ToString();
                UploadQuery = Uri.UnescapeDataString(request.RequestUri.Query);
                return Response(new { id = "file", name, size = Upload.Length,
                    webUrl = "https://" + (WrongHost ? "other.sharepoint.com" : "tenant.sharepoint.com") + "/sites/Engineering/Docs/" + name });
            }
            return Response(new { id = "tenant.sharepoint.com,site,web" });
        }

        private static HttpResponseMessage Response(object content) => new(HttpStatusCode.OK)
            { Content = new StringContent(JsonSerializer.Serialize(content), Encoding.UTF8, "application/json") };
    }
}
