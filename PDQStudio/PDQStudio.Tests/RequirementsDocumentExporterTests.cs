using System.IO.Compression;
using System.Xml.Linq;
using PDQStudio.Services;

namespace PDQStudio.Tests;
public class RequirementsDocumentExporterTests
{
    [Theory]
    [InlineData(RequirementsDocumentFormat.Word, ".docx")]
    [InlineData(RequirementsDocumentFormat.Excel, ".xlsx")]
    [InlineData(RequirementsDocumentFormat.Markdown, ".md")]
    public void ExportsBothKindsAndPreservesText(RequirementsDocumentFormat format, string ext)
    {
        var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+ext);
        try
        {
            RequirementsDocumentExporter.Save(path,format,"Project Ω","Mission A",
                new[] { new RequirementDocumentRow("Mission Requirements","m-1","A & B < C\nSecond line"),
                        new RequirementDocumentRow("System Requirements","s-1","=SUM(A1:A2)") });
            if(format==RequirementsDocumentFormat.Markdown)
            {
                var text=File.ReadAllText(path);
                Assert.Contains("Mission Requirements",text); Assert.Contains("System Requirements",text);
                Assert.Contains("m-1",text); Assert.Contains("s-1",text); Assert.Contains("Project Ω",text);
            }
            else
            {
                using var zip=ZipFile.OpenRead(path);
                var documents=zip.Entries.Where(e=>e.FullName.EndsWith(".xml")||e.FullName.EndsWith(".rels"))
                    .ToDictionary(e=>e.FullName,e=> { using var s=e.Open(); return XDocument.Load(s); });
                XNamespace rel="http://schemas.openxmlformats.org/package/2006/relationships";
                Assert.Equal("http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument",
                    documents["_rels/.rels"].Root!.Element(rel+"Relationship")!.Attribute("Type")!.Value);
                if(format==RequirementsDocumentFormat.Word)
                {
                    var text=documents["word/document.xml"].Root!.Value;
                    Assert.Contains("m-1",text); Assert.Contains("s-1",text); Assert.Contains("A & B < C",text);
                }
                else
                {
                    var mission=documents["xl/worksheets/sheet1.xml"].Root!;
                    var system=documents["xl/worksheets/sheet2.xml"].Root!;
                    Assert.Contains("m-1",mission.Value); Assert.DoesNotContain("s-1",mission.Value);
                    Assert.Contains("s-1",system.Value); Assert.Contains("=SUM(A1:A2)",system.Value);
                    Assert.Empty(system.Descendants().Where(e=>e.Name.LocalName=="f"));
                }
            }
        }
        finally { File.Delete(path); }
    }
    [Fact]
    public void FailurePreservesExistingFile()
    {
        var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xlsx");
        try
        {
            File.WriteAllText(path,"original");
            Assert.Throws<ArgumentException>(()=>RequirementsDocumentExporter.Save(path,RequirementsDocumentFormat.Excel,"P","M",
                new[] { new RequirementDocumentRow("System Requirements","id",new string('x',32768)) }));
            Assert.Equal("original",File.ReadAllText(path));
            Assert.Throws<ArgumentException>(()=>RequirementsDocumentExporter.Save(path,RequirementsDocumentFormat.Word,"P","M",Array.Empty<RequirementDocumentRow>()));
            Assert.Equal("original",File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }
    [Theory]
    [InlineData(RequirementsDocumentFormat.Word, ".docx")]
    [InlineData(RequirementsDocumentFormat.Excel, ".xlsx")]
    [InlineData(RequirementsDocumentFormat.Markdown, ".md")]
    public void EmptyMissionExports(RequirementsDocumentFormat format,string ext)
    {
        var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+ext);
        try {
            RequirementsDocumentExporter.Save(path,format,"Project","Empty mission",Array.Empty<RequirementDocumentRow>());
            Assert.True(new FileInfo(path).Length>0);
        } finally { File.Delete(path); }
    }
}
