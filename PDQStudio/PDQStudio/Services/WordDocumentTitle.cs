using System.IO;
using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;

namespace PDQStudio.Services;

internal static class WordDocumentTitle
{
    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private static readonly XNamespace Cp = "http://schemas.openxmlformats.org/package/2006/metadata/core-properties";
    private static readonly XNamespace Dc = "http://purl.org/dc/elements/1.1/";
    private static readonly XNamespace Rel = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace Ct = "http://schemas.openxmlformats.org/package/2006/content-types";

    public static void Update(string path, string title, string? templateName, string oldName)
    {
        using var zip = ZipFile.Open(path, ZipArchiveMode.Update);
        var document = Read(zip, "word/document.xml") ?? throw new InvalidDataException("The Word document body is missing.");
        var body = document.Root?.Element(W + "body") ?? throw new InvalidDataException("The Word document body is invalid.");
        const string corePath = "docProps/core.xml";
        var core = Read(zip, corePath);
        if (core is null)
        {
            core = new XDocument(new XElement(Cp + "coreProperties"));
            var relationships = Read(zip, "_rels/.rels") ?? new XDocument(new XElement(Rel + "Relationships"));
            var types = Read(zip, "[Content_Types].xml") ?? throw new InvalidDataException("The Word content types are missing.");
            const string coreType = "http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties";
            if (!relationships.Root!.Elements().Any(e => (string?)e.Attribute("Type") == coreType))
                relationships.Root.Add(new XElement(Rel + "Relationship", new XAttribute("Id", "title" + Guid.NewGuid().ToString("N")),
                    new XAttribute("Type", coreType), new XAttribute("Target", corePath)));
            if (!types.Root!.Elements().Any(e => (string?)e.Attribute("PartName") == "/" + corePath))
                types.Root.Add(new XElement(Ct + "Override", new XAttribute("PartName", "/" + corePath),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-package.core-properties+xml")));
            Write(zip, "_rels/.rels", relationships);
            Write(zip, "[Content_Types].xml", types);
        }

        var oldTitle = (string?)core.Root?.Element(Dc + "title");
        core.Root!.SetElementValue(Dc + "title", title);
        var updated = false;
        foreach (var control in body.Descendants(W + "sdt").Where(IsTitleControl))
        {
            var content = control.Element(W + "sdtContent");
            if (content is null) continue;
            var paragraph = content.Descendants(W + "p").FirstOrDefault(p => TextNodes(p).Length > 0);
            var text = paragraph is not null ? TextNodes(paragraph) : content.Descendants(W + "t").ToArray();
            if (text.Length == 0) continue;
            ReplaceText(text, title);
            control.Element(W + "sdtPr")?.Element(W + "showingPlcHdr")?.Remove();
            updated = true;
        }

        if (!updated)
        {
            var candidates = body.Descendants(W + "p").Take(40).Where(p => TextNodes(p).Length > 0).ToArray();
            var cover = candidates.FirstOrDefault(p =>
                string.Equals((string?)p.Element(W + "pPr")?.Element(W + "pStyle")?.Attribute(W + "val"),
                    "Title", StringComparison.OrdinalIgnoreCase))
                ?? candidates.FirstOrDefault(p =>
                {
                    var value = string.Concat(TextNodes(p).Select(t => t.Value)).Trim();
                    return new[] { oldTitle, templateName, oldName }.Any(name =>
                        !string.IsNullOrWhiteSpace(name) && string.Equals(value, name, StringComparison.OrdinalIgnoreCase));
                });
            if (cover is not null) ReplaceText(TextNodes(cover), title);
            else body.AddFirst(new XElement(W + "p", new XElement(W + "pPr",
                new XElement(W + "pStyle", new XAttribute(W + "val", "Title"))),
                new XElement(W + "r", new XElement(W + "t", title))));
        }

        Write(zip, "word/document.xml", document);
        Write(zip, corePath, core);
    }

    private static bool IsTitleControl(XElement control)
    {
        var properties = control.Element(W + "sdtPr");
        var binding = (string?)properties?.Element(W + "dataBinding")?.Attribute(W + "xpath");
        return string.Equals((string?)properties?.Element(W + "alias")?.Attribute(W + "val"), "Title",
                   StringComparison.OrdinalIgnoreCase) ||
               (binding?.Contains("coreProperties", StringComparison.OrdinalIgnoreCase) == true &&
                binding.Split('/').Last().Split('[')[0].Split(':').Last().Equals("title", StringComparison.OrdinalIgnoreCase));
    }

    private static XElement[] TextNodes(XElement paragraph) =>
        paragraph.Descendants(W + "t").Where(t => t.Ancestors(W + "p").FirstOrDefault() == paragraph).ToArray();

    private static void ReplaceText(XElement[] text, string title)
    {
        text[0].Value = title;
        foreach (var node in text.Skip(1)) node.Value = "";
    }

    private static XDocument? Read(ZipArchive zip, string name)
    {
        var entry = zip.GetEntry(name);
        if (entry is null) return null;
        using var stream = entry.Open();
        using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
        return XDocument.Load(reader, LoadOptions.PreserveWhitespace);
    }

    private static void Write(ZipArchive zip, string name, XDocument xml)
    {
        zip.GetEntry(name)?.Delete();
        using var stream = zip.CreateEntry(name).Open();
        xml.Save(stream, SaveOptions.DisableFormatting);
    }
}
