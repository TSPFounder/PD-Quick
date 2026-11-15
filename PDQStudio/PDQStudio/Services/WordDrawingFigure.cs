using System.IO;
using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;

namespace PDQStudio.Services;

internal static class WordDrawingFigure
{
    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace Rel = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace Ct = "http://schemas.openxmlformats.org/package/2006/content-types";

    public static void Embed(string docx, string figureId, string bookmark, string caption, string alt, byte[] png,
        int pixelWidth, int pixelHeight, Uri? sheetUrl, bool refresh)
    {
        using var zip = ZipFile.Open(docx, ZipArchiveMode.Update);
        var document = Read(zip, "word/document.xml");
        var relationships = Read(zip, "word/_rels/document.xml.rels");
        var types = Read(zip, "[Content_Types].xml");
        var body = document.Root!.Element(W + "body") ?? throw new InvalidDataException("Word body is missing.");
        string tag = "DWM.FusionDrawing." + figureId;
        var previous = body.Descendants(W + "sdt").SingleOrDefault(node =>
            (string?)node.Element(W + "sdtPr")?.Element(W + "tag")?.Attribute(W + "val") == tag);
        if (refresh && previous is null)
            throw new InvalidOperationException("The generated figure was removed from this Word document. Insert it again as a new view.");

        XElement? anchor = null;
        if (previous is null && bookmark.Length > 0)
        {
            anchor = body.Descendants(W + "bookmarkStart")
                .SingleOrDefault(node => (string?)node.Attribute(W + "name") == bookmark)?
                .Ancestors(W + "p").FirstOrDefault();
            if (anchor?.Parent != body)
                throw new InvalidOperationException("Use a Word bookmark in a top-level paragraph.");
        }

        string key = Guid.NewGuid().ToString("N");
        string imageId = "rIdDwm" + key;
        string media = "media/dwm-fusion-" + key + ".png";
        using (var image = zip.CreateEntry("word/" + media).Open())
            image.Write(png);
        relationships.Root!.Add(new XElement(Rel + "Relationship", new XAttribute("Id", imageId),
            new XAttribute("Type", R.NamespaceName + "/image"), new XAttribute("Target", media)));
        if (!types.Root!.Elements(Ct + "Default").Any(x =>
                string.Equals((string?)x.Attribute("Extension"), "png", StringComparison.OrdinalIgnoreCase)))
            types.Root.Add(new XElement(Ct + "Default", new XAttribute("Extension", "png"), new XAttribute("ContentType", "image/png")));

        var section = body.Elements(W + "sectPr").LastOrDefault();
        var pageWidth = (int?)section?.Element(W + "pgSz")?.Attribute(W + "w") ?? 12240;
        var margins = section?.Element(W + "pgMar");
        var available = pageWidth - ((int?)margins?.Attribute(W + "left") ?? 1440) -
            ((int?)margins?.Attribute(W + "right") ?? 1440);
        long cx = Math.Min(Math.Clamp(available, 1440, 13500) * 635L,
            (long)(4572000d * pixelWidth / pixelHeight));
        long cy = cx * pixelHeight / pixelWidth;
        XNamespace wp = "http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing";
        var nextDrawing = 1 + body.Descendants(wp + "docPr").Select(node => (long?)node.Attribute("id") ?? 0).DefaultIfEmpty().Max();
        var drawing = XElement.Parse($"""
            <w:drawing xmlns:w="{W}" xmlns:wp="{wp}" xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main"
                xmlns:pic="http://schemas.openxmlformats.org/drawingml/2006/picture" xmlns:r="{R}">
              <wp:inline>
                <wp:extent cx="{cx}" cy="{cy}"/>
                <wp:docPr id="{nextDrawing}" name="Fusion drawing view"/>
                <a:graphic><a:graphicData uri="http://schemas.openxmlformats.org/drawingml/2006/picture">
                  <pic:pic>
                    <pic:nvPicPr><pic:cNvPr id="0" name="Fusion drawing view"/><pic:cNvPicPr/></pic:nvPicPr>
                    <pic:blipFill><a:blip r:embed="{imageId}"/><a:stretch><a:fillRect/></a:stretch></pic:blipFill>
                    <pic:spPr><a:xfrm><a:off x="0" y="0"/><a:ext cx="{cx}" cy="{cy}"/></a:xfrm>
                    <a:prstGeom prst="rect"><a:avLst/></a:prstGeom></pic:spPr>
                  </pic:pic>
                </a:graphicData></a:graphic>
              </wp:inline>
            </w:drawing>
            """);
        drawing.Descendants(wp + "docPr").Single().SetAttributeValue("descr", alt);
        var captionParagraph = new XElement(W + "p", new XElement(W + "r", new XElement(W + "t", caption)));
        if (sheetUrl is not null)
        {
            string linkId = "rIdDwmLink" + key;
            relationships.Root.Add(new XElement(Rel + "Relationship", new XAttribute("Id", linkId),
                new XAttribute("Type", R.NamespaceName + "/hyperlink"), new XAttribute("TargetMode", "External"),
                new XAttribute("Target", sheetUrl.AbsoluteUri)));
            captionParagraph.Add(new XElement(W + "r", new XElement(W + "br")),
                new XElement(W + "hyperlink", new XAttribute(R + "id", linkId),
                    new XElement(W + "r", new XElement(W + "t", "Open Full Drawing"))));
        }
        var control = new XElement(W + "sdt",
            new XElement(W + "sdtPr", new XElement(W + "tag", new XAttribute(W + "val", tag))),
            new XElement(W + "sdtContent",
                new XElement(W + "p", new XElement(W + "pPr", new XElement(W + "keepNext")),
                    new XElement(W + "r", drawing)), captionParagraph));
        if (previous is not null)
        {
            var retiredIds = previous.Descendants().Attributes(R + "embed")
                .Concat(previous.Descendants().Attributes(R + "id")).Select(attribute => attribute.Value).ToHashSet();
            previous.ReplaceWith(control);
            foreach (var rel in relationships.Root.Elements().Where(rel =>
                (string?)rel.Attribute("Id") is { } id && retiredIds.Contains(id) &&
                id.StartsWith("rIdDwm", StringComparison.Ordinal) &&
                !document.Descendants().Attributes().Any(attr => attr.Name.Namespace == R && attr.Value == id)).ToArray())
            {
                if ((string?)rel.Attribute("Target") is { } imageName && imageName.StartsWith("media/dwm-fusion-", StringComparison.Ordinal))
                    zip.GetEntry("word/" + imageName)?.Delete();
                rel.Remove();
            }
        }
        else if (anchor is not null) anchor.AddAfterSelf(control);
        else if (section is not null) section.AddBeforeSelf(control);
        else body.Add(control);

        Replace(zip, "word/document.xml", document);
        Replace(zip, "word/_rels/document.xml.rels", relationships);
        Replace(zip, "[Content_Types].xml", types);
    }

    private static XDocument Read(ZipArchive zip, string name)
    {
        using var part = (zip.GetEntry(name) ?? throw new InvalidDataException($"Missing Word part {name}.")).Open();
        using var reader = XmlReader.Create(part, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = 4 * 1024 * 1024
        });
        return XDocument.Load(reader, LoadOptions.PreserveWhitespace);
    }

    private static void Replace(ZipArchive zip, string name, XDocument data)
    {
        zip.GetEntry(name)!.Delete();
        using var part = zip.CreateEntry(name).Open();
        data.Save(part, SaveOptions.DisableFormatting);
    }
}
