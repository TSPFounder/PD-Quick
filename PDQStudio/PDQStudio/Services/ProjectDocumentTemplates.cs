using System.IO;
using System.IO.Compression;
using System.Xml.Linq;

namespace PDQStudio.Services;

internal sealed record ProjectDocumentTemplate(string Name, string? FilePath);

internal static class ProjectDocumentTemplates
{
    private const string ContentTypesPart = "[Content_Types].xml";
    private const string TemplateContentType = "application/vnd.openxmlformats-officedocument.wordprocessingml.template.main+xml";
    private const string DocumentContentType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml";

    public static IReadOnlyList<ProjectDocumentTemplate> List()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "Documents", "Templates");
        if (!Directory.Exists(folder)) return [];
        return Directory.EnumerateFiles(folder, "*.dotx")
            .Select(path => new ProjectDocumentTemplate(Path.GetFileNameWithoutExtension(path), path))
            .OrderBy(template => template.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public static void Create(ProjectDocumentTemplate template, string destination)
    {
        if (template.FilePath is null) throw new ArgumentException("Choose a Word template.", nameof(template));
        if (!Path.GetExtension(destination).Equals(".docx", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose a .docx filename.", nameof(destination));

        using var source = ZipFile.OpenRead(template.FilePath);
        var typesEntry = source.GetEntry(ContentTypesPart) ?? throw new InvalidDataException("The Word template has no content types.");
        XDocument types;
        using (var stream = typesEntry.Open()) types = XDocument.Load(stream);
        var mainType = types.Root?.Elements().SingleOrDefault(element =>
            (string?)element.Attribute("PartName") == "/word/document.xml")?.Attribute("ContentType");
        if (mainType?.Value != TemplateContentType)
            throw new InvalidDataException("The selected file is not a Word .dotx template.");
        mainType.Value = DocumentContentType;

        using var buffer = new MemoryStream();
        using (var output = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var entry in source.Entries)
            {
                using var target = output.CreateEntry(entry.FullName).Open();
                if (entry.FullName == ContentTypesPart)
                    types.Save(target);
                else
                {
                    using var data = entry.Open();
                    data.CopyTo(target);
                }
            }
        }

        // CreateNew keeps existing documents safe if the filename is taken after the picker closes.
        using var file = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            buffer.Position = 0;
            buffer.CopyTo(file);
            file.Flush();
        }
        catch
        {
            file.Dispose();
            try { File.Delete(destination); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            throw;
        }
    }
}
