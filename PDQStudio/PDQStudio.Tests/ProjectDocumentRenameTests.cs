using System.IO.Compression;
using System.Xml.Linq;
using DWM.Shared.Integrations;
using DWM.Shared.Reporting;
using PDQStudio.Services;

namespace PDQStudio.Tests;

public sealed class ProjectDocumentRenameTests
{
    [Fact]
    public void RenameUpdatesCoverMetadataTabsAndLinkedRecords()
    {
        using var fixture = new Fixture();
        var store = fixture.Store;
        var source = fixture.CreateDocument();
        store.AddTemplated("project", source, "Analysis Notebook");
        store.Add("shared-project", "Systems", [source]);
        store.AddArtifact("project", source, "Word", source, "Title", "", "", "", null, "");
        var publication = new ProjectHtmlPublication("account", new("library", "item", "snapshot.html",
            "https://example.sharepoint.com/snapshot.html"), "source", "html", DateTimeOffset.UtcNow);
        store.RecordHtmlPublication("project", source, publication);
        var reference = new ObjectReference("RocketSim", "project", "Analysis", "analysis", "Run");
        var history = new AnalysisReportStore(store.DatabasePath, "RocketSim");
        history.Save(new("run", reference, AnalysisReportKind.FormalReport, "Complete", fixture.Root, "", "",
            DateTimeOffset.UtcNow, "R2025b", "", new(reference, "", AnalysisReportKind.FormalReport, new()), [],
            source, ReportFiles.Hash(source)));

        var renamed = store.Rename("project", Assert.Single(store.ListProject("project")), "First Stage Analysis Notebook.docx");

        Assert.Equal("First Stage Analysis Notebook.docx", Path.GetFileName(renamed));
        Assert.False(File.Exists(source));
        Assert.Equal(renamed, Assert.Single(store.List("project", "Analysis")).FilePath);
        Assert.Equal(renamed, Assert.Single(store.List("shared-project", "Systems")).FilePath);
        Assert.Equal("Analysis Notebook", Assert.Single(store.ListProject("project")).TemplateName);
        Assert.Equal(renamed, Assert.Single(store.ListArtifacts("project", renamed)).SourcePath);
        Assert.Equal(publication, Assert.Single(store.ListHtmlPublications("project", renamed)));
        var report = Assert.Single(history.Load(reference));
        Assert.Equal(renamed, report.WordPath);
        Assert.Equal(ReportFiles.Hash(renamed), report.WordSha256);

        using var zip = ZipFile.OpenRead(renamed);
        using var document = zip.GetEntry("word/document.xml")!.Open();
        using var core = zip.GetEntry("docProps/core.xml")!.Open();
        Assert.Contains("First Stage Analysis Notebook", XDocument.Load(document).Root!.Value);
        Assert.Contains("Body stays intact", Read(zip, "word/document.xml"));
        Assert.Equal("First Stage Analysis Notebook", XDocument.Load(core).Root!.Value);
    }

    [Fact]
    public void RenameRefusesExistingDestinationsAndRollsBackDatabaseConflicts()
    {
        using var fixture = new Fixture();
        var source = fixture.CreateDocument();
        fixture.Store.AddTemplated("project", source, "Analysis Notebook");
        var originalHash = ReportFiles.Hash(source);
        var occupied = Path.Combine(fixture.Root, "Occupied.docx");
        File.WriteAllText(occupied, "existing content");
        var record = Assert.Single(fixture.Store.ListProject("project"));
        Assert.Throws<IOException>(() => fixture.Store.Rename("project", record, "Occupied"));
        Assert.Equal("existing content", File.ReadAllText(occupied));

        var stale = Path.Combine(fixture.Root, "Stale.docx");
        fixture.Store.Add("project", "Documents", [stale]);
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() => fixture.Store.Rename("project", record, "Stale"));
        Assert.Equal(originalHash, ReportFiles.Hash(source));
        Assert.False(File.Exists(stale));
        Assert.Equal(source, Assert.Single(fixture.Store.List("project", "Analysis")).FilePath);
        Assert.Empty(Directory.EnumerateFiles(fixture.Root, ".document-*"));
    }

    private static string Read(ZipArchive zip, string path)
    {
        using var reader = new StreamReader(zip.GetEntry(path)!.Open());
        return reader.ReadToEnd();
    }

    private sealed class Fixture : IDisposable
    {
        public string Root { get; } = Directory.CreateTempSubdirectory("document-rename-").FullName;
        public ProjectDocumentsStore Store => new(Path.Combine(Root, "test.db"));

        public string CreateDocument()
        {
            var path = Path.Combine(Root, "Analysis Notebook.docx");
            using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
            Write("[Content_Types].xml", """<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"/>""");
            Write("word/document.xml", """
                <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:body>
                    <w:sdt><w:sdtPr><w:alias w:val="Title"/><w:showingPlcHdr/></w:sdtPr><w:sdtContent>
                        <w:p><w:r><w:t>Analysis </w:t></w:r><w:r><w:t>Notebook</w:t></w:r></w:p>
                    </w:sdtContent></w:sdt>
                    <w:p><w:r><w:t>Body stays intact</w:t></w:r></w:p>
                </w:body></w:document>
                """);
            return path;
            void Write(string name, string content)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                writer.Write(content);
            }
        }

        public void Dispose() => Directory.Delete(Root, true);
    }
}
