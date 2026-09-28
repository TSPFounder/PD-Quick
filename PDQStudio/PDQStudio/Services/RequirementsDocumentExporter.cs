using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace PDQStudio.Services;
public enum RequirementsDocumentFormat { Word, Excel, Markdown }
public sealed record RequirementDocumentRow(string Kind, string Id, string Title);
public static class RequirementsDocumentExporter
{
    public static void Save(string path, RequirementsDocumentFormat format, string project, string mission,
        IReadOnlyList<RequirementDocumentRow> rows)
    {
        if (!Enum.IsDefined(format)) throw new ArgumentOutOfRangeException(nameof(format));
        var extension = format switch { RequirementsDocumentFormat.Word => ".docx", RequirementsDocumentFormat.Excel => ".xlsx", _ => ".md" };
        if (!string.Equals(Path.GetExtension(path), extension, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose a file with the " + extension + " extension.");
        using var buffer = new MemoryStream();
        if (format == RequirementsDocumentFormat.Markdown)
        {
            using var writer = new StreamWriter(buffer, new UTF8Encoding(false), leaveOpen: true);
            writer.WriteLine("# Requirements\n\nProject: " + Markdown(project) + "\n\nMission: " + Markdown(mission));
            foreach (var kind in Kinds)
            {
                writer.WriteLine("\n## " + kind + "\n");
                var group = rows.Where(r => r.Kind == kind).ToArray();
                if (group.Length == 0) writer.WriteLine("No requirements.");
                foreach (var row in group) writer.WriteLine("- **" + Markdown(row.Id) + "**: " + Markdown(row.Title));
            }
        }
        else
        {
            using var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true);
            if (format == RequirementsDocumentFormat.Word) Word(zip, project, mission, rows);
            else Excel(zip, project, mission, rows);
        }
        var target = Path.GetFullPath(path);
        var temporary = Path.Combine(Path.GetDirectoryName(target)!, "." + Guid.NewGuid() + ".tmp");
        try { File.WriteAllBytes(temporary, buffer.ToArray()); File.Move(temporary, target, overwrite: true); }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
    private static readonly string[] Kinds = { "Mission Requirements", "System Requirements" };
    private static string Markdown(string value)
    {
        foreach (var ch in new[] { "\\", "\u0060", "*", "_", "{", "}", "[", "]", "<", ">", "#", "|", "!" })
            value = value.Replace(ch, "\\" + ch);
        return value.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "  \n  ");
    }
    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private static readonly XNamespace S = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace P = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace C = "http://schemas.openxmlformats.org/package/2006/content-types";
    private static void Part(ZipArchive zip, string name, XElement root)
    {
        using var stream = zip.CreateEntry(name).Open();
        new XDocument(new XDeclaration("1.0", "utf-8", "yes"), root).Save(stream);
    }
    private static XElement Relationship(string id, string type, string target) =>
        new(P + "Relationship", new XAttribute("Id", id), new XAttribute("Type", R.NamespaceName + "/" + type), new XAttribute("Target", target));
    private static void Package(ZipArchive zip, string main, string contentType, params (string Path, string Type)[] extra)
    {
        Part(zip, "_rels/.rels", new XElement(P + "Relationships", Relationship("rId1", "officeDocument", main)));
        Part(zip, "[Content_Types].xml", new XElement(C + "Types",
            new XElement(C + "Default", new XAttribute("Extension", "rels"), new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
            new XElement(C + "Default", new XAttribute("Extension", "xml"), new XAttribute("ContentType", "application/xml")),
            new XElement(C + "Override", new XAttribute("PartName", "/" + main), new XAttribute("ContentType", contentType)),
            extra.Select(e => new XElement(C + "Override", new XAttribute("PartName", "/" + e.Path), new XAttribute("ContentType", e.Type)))));
    }
    private static XElement Paragraph(string text, int size = 22, bool bold = false) =>
        new(W + "p", new XElement(W + "r",
            new XElement(W + "rPr", bold ? new XElement(W + "b") : null, new XElement(W + "sz", new XAttribute(W + "val", size))),
            text.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n').Select((line, i) =>
                new object?[] { i > 0 ? new XElement(W + "br") : null,
                    new XElement(W + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), line) })));
    private static void Word(ZipArchive zip, string project, string mission, IReadOnlyList<RequirementDocumentRow> rows)
    {
        Package(zip, "word/document.xml", "application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml");
        var body = new XElement(W + "body", Paragraph("Requirements", 36, true),
            Paragraph("Project: " + project), Paragraph("Mission: " + mission));
        foreach (var kind in Kinds)
        {
            body.Add(Paragraph(kind, 28, true));
            var group = rows.Where(r => r.Kind == kind).ToArray();
            if (group.Length == 0) body.Add(Paragraph("No requirements."));
            foreach (var row in group) { body.Add(Paragraph(row.Id, 22, true)); body.Add(Paragraph(row.Title)); }
        }
        body.Add(new XElement(W + "sectPr",
            new XElement(W + "pgSz", new XAttribute(W + "w", 12240), new XAttribute(W + "h", 15840)),
            new XElement(W + "pgMar", new XAttribute(W + "top", 1440), new XAttribute(W + "bottom", 1440),
                new XAttribute(W + "left", 1440), new XAttribute(W + "right", 1440))));
        Part(zip, "word/document.xml", new XElement(W + "document", body));
    }
    private static void Excel(ZipArchive zip, string project, string mission, IReadOnlyList<RequirementDocumentRow> rows)
    {
        if (rows.Any(r => r.Title.Length > 32767 || r.Id.Length > 32767) || project.Length > 32767 || mission.Length > 32767)
            throw new ArgumentException("Excel cells cannot contain more than 32,767 characters. Choose Word or Markdown.");
        Package(zip, "xl/workbook.xml", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml",
            ("xl/worksheets/sheet1.xml", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"),
            ("xl/worksheets/sheet2.xml", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"));
        Part(zip, "xl/workbook.xml", new XElement(S + "workbook", new XAttribute(XNamespace.Xmlns + "r", R),
            new XElement(S + "sheets", Kinds.Select((kind, i) =>
                new XElement(S + "sheet", new XAttribute("name", kind), new XAttribute("sheetId", i + 1), new XAttribute(R + "id", "rId" + (i + 1)))))));
        Part(zip, "xl/_rels/workbook.xml.rels", new XElement(P + "Relationships",
            Relationship("rId1", "worksheet", "worksheets/sheet1.xml"), Relationship("rId2", "worksheet", "worksheets/sheet2.xml")));
        var index = 0;
        foreach (var kind in Kinds)
        {
            var values = new List<string[]> { new[] { "Project", project }, new[] { "Mission", mission }, new[] { "ID", "Title" } };
            values.AddRange(rows.Where(r => r.Kind == kind).Select(r => new[] { r.Id, r.Title }));
            var data = new XElement(S + "sheetData", values.Select((row, n) =>
                new XElement(S + "row", new XAttribute("r", n + 1), row.Select((value, col) =>
                    new XElement(S + "c", new XAttribute("r", (col == 0 ? "A" : "B") + (n + 1)), new XAttribute("t", "inlineStr"),
                        new XElement(S + "is", new XElement(S + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), value)))))));
            Part(zip, $"xl/worksheets/sheet{++index}.xml", new XElement(S + "worksheet",
                new XElement(S + "cols",
                    new XElement(S + "col", new XAttribute("min", 1), new XAttribute("max", 1), new XAttribute("width", 40), new XAttribute("customWidth", 1)),
                    new XElement(S + "col", new XAttribute("min", 2), new XAttribute("max", 2), new XAttribute("width", 100), new XAttribute("customWidth", 1))), data));
        }
    }
}
