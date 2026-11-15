using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace DWM.Shared.Reporting;

public sealed record WordHtmlSnapshot(string Title, string SourceHash, string HtmlHash, byte[] Bytes)
{
    public const int MaximumHtmlBytes = 12 * 1024 * 1024;

    public static WordHtmlSnapshot Read(string path, string? displayTitle = null)
    {
        if (!Path.GetExtension(path).Equals(".docx", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Select a Word .docx document.");
        var info = new FileInfo(path);
        if (!info.Exists || info.Length > 50 * 1024 * 1024)
            throw new IOException("Select an existing Word document up to 50 MiB.");

        using var stream = File.OpenRead(path);
        var hash = Convert.ToHexString(SHA256.HashData(stream));
        stream.Position = 0;
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        var title = string.IsNullOrWhiteSpace(displayTitle) ? Path.GetFileNameWithoutExtension(path) : displayTitle.Trim();
        var html = new Converter(archive).Render(title, hash);
        var bytes = Encoding.UTF8.GetBytes(html);
        if (bytes.Length > MaximumHtmlBytes)
            throw new IOException("The generated HTML exceeds 12 MiB.");
        return new(title, hash, Convert.ToHexString(SHA256.HashData(bytes)), bytes);
    }

    private sealed class Converter(ZipArchive archive)
    {
        private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        private static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private static readonly XNamespace A = "http://schemas.openxmlformats.org/drawingml/2006/main";
        private static readonly XNamespace WP = "http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing";
        private readonly StringBuilder html = new();
        private readonly Dictionary<string, XElement> relationships = new(StringComparer.Ordinal);
        private readonly HashSet<string> bookmarks = new(StringComparer.Ordinal);
        private int imageBytes;

        public string Render(string title, string hash)
        {
            var body = ReadXml("word/document.xml")?.Root?.Element(W + "body")
                ?? throw new InvalidDataException("The Word document has no readable main body.");
            var rels = ReadXml("word/_rels/document.xml.rels")?.Root;
            foreach (var rel in rels?.Elements() ?? [])
                if (rel.Attribute("Id")?.Value is { } id) relationships.TryAdd(id, rel);

            html.Append("<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><meta http-equiv=\"X-UA-Compatible\" content=\"IE=edge\">")
                .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">")
                .Append("<meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; img-src data:; style-src 'unsafe-inline'; base-uri 'none'; form-action 'none'\">")
                .Append("<title>").Append(Encode(title)).Append("</title><style>")
                .Append("body{margin:0;background:#eef2f5;color:#182631;font:16px/1.6 system-ui,Segoe UI,Arial,sans-serif}")
                .Append("main{max-width:72rem;margin:auto;padding:2rem 4%;background:white;overflow-wrap:anywhere}")
                .Append("h1,h2,h3,h4,h5,h6{line-height:1.24;color:#143751}p{margin:.65em 0}")
                .Append("table{border-collapse:collapse;width:100%;margin:1em 0}td,th{border:1px solid #aebdca;padding:.45em .6em;text-align:left;vertical-align:top}th{background:#eaf1f7}")
                .Append("img{max-width:100%;height:auto}a{color:#075b9c}footer{font-size:.8em;color:#4a5965;border-top:1px solid #bcc7cf;margin-top:2em;padding-top:1em}")
                .Append(".drawing-view{overflow:auto}.drawing-view details[open]+img{max-width:none}.drawing-view summary{cursor:pointer}")
                .Append("@media print{body,main{background:white}main{padding:0}}</style></head><body><main>");
            Blocks(body);
            html.Append("<footer>Source document · ").Append(Encode(title))
                .Append("<br>Source SHA-256 · ").Append(hash).Append("</footer></main></body></html>");
            return html.ToString();
        }

        private void Blocks(XElement parent, int depth = 0)
        {
            CheckDepth(depth);
            foreach (var node in parent.Elements())
            {
                if (node.Name == W + "p") Paragraph(node);
                else if (node.Name == W + "tbl") Table(node, depth);
                else if (node.Name == W + "sdt" && node.Element(W + "sdtContent") is { } content) Blocks(content, depth + 1);
                CheckSize();
            }
        }

        private void Paragraph(XElement paragraph)
        {
            var properties = paragraph.Element(W + "pPr");
            var style = (string?)properties?.Element(W + "pStyle")?.Attribute(W + "val") ?? "";
            var normalized = style.Replace(" ", "", StringComparison.Ordinal);
            var tag = normalized.Equals("Title", StringComparison.OrdinalIgnoreCase) ? "h1" : "p";
            if (normalized.Length == 8 && normalized.StartsWith("Heading", StringComparison.OrdinalIgnoreCase) &&
                normalized[7] is >= '1' and <= '6')
                tag = "h" + normalized[7];
            html.Append('<').Append(tag).Append('>');
            if (properties?.Element(W + "numPr") is not null) html.Append("&#8226; ");
            Inline(paragraph);
            html.Append("</").Append(tag).Append('>');
        }

        private void Table(XElement table, int depth)
        {
            html.Append("<table>");
            foreach (var row in table.Elements(W + "tr"))
            {
                html.Append("<tr>");
                var heading = row.Element(W + "trPr")?.Element(W + "tblHeader") is not null;
                foreach (var cell in row.Elements(W + "tc"))
                {
                    html.Append(heading ? "<th scope=\"col\"" : "<td");
                    if (int.TryParse((string?)cell.Element(W + "tcPr")?.Element(W + "gridSpan")?.Attribute(W + "val"), out var span) &&
                        span is > 1 and <= 100)
                        html.Append(" colspan=\"").Append(span).Append('"');
                    html.Append('>');
                    Blocks(cell, depth + 1);
                    html.Append(heading ? "</th>" : "</td>");
                }
                html.Append("</tr>");
            }
            html.Append("</table>");
        }

        private void Inline(XElement parent, int depth = 0)
        {
            CheckDepth(depth);
            foreach (var node in parent.Elements())
            {
                if (node.Name == W + "r")
                {
                    var properties = node.Element(W + "rPr");
                    var bold = IsOn(properties?.Element(W + "b"));
                    var italic = IsOn(properties?.Element(W + "i"));
                    if (bold) html.Append("<strong>");
                    if (italic) html.Append("<em>");
                    Inline(node, depth + 1);
                    if (italic) html.Append("</em>");
                    if (bold) html.Append("</strong>");
                }
                else if (node.Name == W + "t") html.Append(Encode(node.Value));
                else if (node.Name == W + "tab") html.Append("&emsp;");
                else if (node.Name == W + "br" || node.Name == W + "cr") html.Append("<br>");
                else if (node.Name == W + "drawing") Image(node);
                else if (node.Name == W + "hyperlink") Link(node, depth);
                else if (node.Name == W + "bookmarkStart" && (string?)node.Attribute(W + "name") is { } bookmark && bookmarks.Add(bookmark))
                    html.Append("<span id=\"").Append(Encode(Bookmark(bookmark))).Append("\"></span>");
                else if (node.Name == W + "ins" || node.Name == W + "sdtContent" || node.Name == W + "sdt" || node.Name == W + "fldSimple")
                    Inline(node, depth + 1);
                CheckSize();
            }
        }

        private void Link(XElement node, int depth)
        {
            var anchor = (string?)node.Attribute(W + "anchor");
            var id = (string?)node.Attribute(R + "id");
            string? href = anchor is not null ? "#" + Bookmark(anchor) : null;
            if (href is null && id is not null && relationships.TryGetValue(id, out var rel) &&
                Uri.TryCreate((string?)rel.Attribute("Target"), UriKind.Absolute, out var uri) &&
                uri.Scheme == "https" && uri.UserInfo.Length == 0)
                href = uri.AbsoluteUri;
            if (href is not null) html.Append("<a href=\"").Append(Encode(href)).Append("\" rel=\"noopener noreferrer\">");
            Inline(node, depth + 1);
            if (href is not null) html.Append("</a>");
        }

        private void Image(XElement drawing)
        {
            var id = (string?)drawing.Descendants(A + "blip").FirstOrDefault()?.Attribute(R + "embed");
            var properties = drawing.Descendants(WP + "docPr").FirstOrDefault();
            var alt = (string?)properties?.Attribute("descr") ?? "Document figure";
            var fusionView = (string?)properties?.Attribute("name") == "Fusion drawing view";
            if (id is not null && relationships.TryGetValue(id, out var rel) &&
                !string.Equals((string?)rel.Attribute("TargetMode"), "External", StringComparison.OrdinalIgnoreCase) &&
                (string?)rel.Attribute("Target") is { } target &&
                Uri.TryCreate(new Uri("https://package.invalid/word/document.xml"), target, out var part) &&
                part.Host == "package.invalid" && part.AbsolutePath.StartsWith("/word/media/", StringComparison.Ordinal))
            {
                var name = Uri.UnescapeDataString(part.AbsolutePath.TrimStart('/'));
                var mime = Path.GetExtension(name).ToLowerInvariant() switch
                {
                    ".png" => "image/png", ".jpg" or ".jpeg" => "image/jpeg", ".gif" => "image/gif", _ => null
                };
                var entry = archive.GetEntry(name);
                if (mime is not null && entry is { Length: > 0 and <= 4 * 1024 * 1024 } &&
                    imageBytes + entry.Length <= 7 * 1024 * 1024)
                {
                    using var input = entry.Open();
                    var bytes = new byte[(int)entry.Length];
                    input.ReadExactly(bytes);
                    imageBytes += bytes.Length;
                    if (fusionView) html.Append("<span class=\"drawing-view\" style=\"display:block\"><details><summary>Enlarge drawing</summary></details>");
                    html.Append("<img alt=\"").Append(Encode(alt)).Append("\" src=\"data:")
                        .Append(mime).Append(";base64,").Append(Convert.ToBase64String(bytes)).Append("\">");
                    if (fusionView) html.Append("</span>");
                    return;
                }
            }
            html.Append("<em>Figure unavailable in HTML · ").Append(Encode(alt)).Append("</em>");
        }

        private XDocument? ReadXml(string name)
        {
            var entry = archive.GetEntry(name);
            if (entry is null) return null;
            const int maximum = 4 * 1024 * 1024;
            if (entry.Length > maximum) throw new IOException("A Word document part exceeds 4 MiB.");
            using var input = entry.Open();
            using var reader = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = maximum });
            return XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        }

        private static void CheckDepth(int depth)
        {
            if (depth > 80) throw new InvalidDataException("The Word content is nested too deeply.");
        }

        private void CheckSize()
        {
            if (html.Length > MaximumHtmlBytes) throw new IOException("The generated HTML exceeds 12 MiB.");
        }

        private static bool IsOn(XElement? element) => element is not null &&
            (string?)element.Attribute(W + "val") is not ("0" or "false" or "off");
        private static string Encode(string value) => WebUtility.HtmlEncode(value);
        private static string Bookmark(string value) => "word-" + Convert.ToHexString(Encoding.UTF8.GetBytes(value));
    }
}
