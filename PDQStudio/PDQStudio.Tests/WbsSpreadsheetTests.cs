using System.IO.Compression;
using System.Text;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json.Linq;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Tests;
public sealed class WbsSpreadsheetTests : IDisposable
{
    private readonly string dir=Path.Combine(Path.GetTempPath(),"wbs-sheet-"+Guid.NewGuid().ToString("N"));
    public WbsSpreadsheetTests()=>Directory.CreateDirectory(dir);
    private string Workbook(params string[][] rows)
    {
        var path=Path.Combine(dir,Guid.NewGuid()+".xlsx");using var zip=ZipFile.Open(path,ZipArchiveMode.Create);
        void Write(string name,string value){using var w=new StreamWriter(zip.CreateEntry(name).Open(),new UTF8Encoding(false));w.Write(value);}
        Write("xl/workbook.xml","<workbook xmlns='http://schemas.openxmlformats.org/spreadsheetml/2006/main' xmlns:r='http://schemas.openxmlformats.org/officeDocument/2006/relationships'><sheets><sheet name='Space System WBS' sheetId='1' r:id='rId1'/></sheets></workbook>");
        Write("xl/_rels/workbook.xml.rels","<Relationships xmlns='http://schemas.openxmlformats.org/package/2006/relationships'><Relationship Id='rId1' Target='worksheets/sheet1.xml' Type='http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet'/></Relationships>");
        var xml=new StringBuilder("<worksheet xmlns='http://schemas.openxmlformats.org/spreadsheetml/2006/main'><sheetData>");var number=1;
        foreach(var cells in rows){xml.Append("<row r='").Append(number).Append("'>");for(int c=0;c<cells.Length;c++)xml.Append("<c r='").Append((char)('A'+c)).Append(number).Append("' t='inlineStr'><is><t>").Append(System.Security.SecurityElement.Escape(cells[c])).Append("</t></is></c>");xml.Append("</row>");number++;}
        Write("xl/worksheets/sheet1.xml",xml.Append("</sheetData></worksheet>").ToString());return path;
    }
    [Fact] public void ImportsRowsAndCreatesConsistentDatabaseAndJson()
    {
        var path=Workbook(["WBS #","Level","Description","Control Account"],["1","1","Space System","Master"],["1.1","2","  ├ Vehicle","Yes"],["1.1.1","3","  │ └ Structure","No"]);
        Assert.Equal("Space System WBS",Assert.Single(WbsSpreadsheet.Sheets(path)));var rows=WbsSpreadsheet.Read(path,"Space System WBS");Assert.Equal("Vehicle",rows[1].Name);Assert.Equal("1.1",rows[2].ParentCode);
        var store=new WbsStore(Path.Combine(dir,"test.db"));var wbs=store.Create("project","Imported","1.0",3,new WBS_Manager(),spreadsheet:rows);
        var elements=new WbsElementStore(store.DatabasePath).Load("project",wbs.Id);Assert.Equal(3,elements.Count);
        var child=elements.Single(x=>x.Code=="1.1.1");var json=JObject.Parse(File.ReadAllText(new WbsElementStore(store.DatabasePath).JsonPath(child.Id)));
        Assert.Equal(elements.Single(x=>x.Code=="1.1").Id,(string?)json["ParentId"]);Assert.Equal("No",(string?)json["ControlAccount"]);
        Assert.Equal(3,((JArray)JObject.Parse(File.ReadAllText(wbs.JsonPath))["WbsElements"]!).Count);
        using var db=new SqliteConnection("Data Source="+store.DatabasePath);db.Open();using var cmd=db.CreateCommand();cmd.CommandText="SELECT ControlAccount FROM WBS_Element WHERE Code='1.1'";Assert.Equal("Yes",cmd.ExecuteScalar());
    }
    [Fact] public void RejectsMissingAndDuplicateCodes()
    {
        var missing=Workbook(["WBS #","Level","Description"],["1","1","Root"],["","2","Test"]);Assert.Contains("Row 3",Assert.Throws<InvalidDataException>(()=>WbsSpreadsheet.Read(missing,"Space System WBS")).Message);
        var duplicate=Workbook(["WBS #","Level","Description"],["1","1","Root"],["1.1","2","First"],["1.1","2","Second"]);Assert.Contains("duplicated",Assert.Throws<InvalidDataException>(()=>WbsSpreadsheet.Read(duplicate,"Space System WBS")).Message);
    }
    [Fact] public void ReadsMacroEnabledWorkbook()
    {
        var xlsx=Workbook(["WBS #","Level","Description"],["1","1","Root"]);
        var xlsm=Path.ChangeExtension(xlsx,".xlsm");File.Move(xlsx,xlsm);
        Assert.Single(WbsSpreadsheet.Read(xlsm,"Space System WBS"));
    }
    [Fact] public void RejectsMissingParentAndSupportsStandardRoot()
    {
        var missing=Workbook(["WBS #","Level","Description"],["1","1","Root"],["1.2.3","3","Child"]);Assert.Contains("parent",Assert.Throws<InvalidDataException>(()=>WbsSpreadsheet.Read(missing,"Space System WBS")).Message);
        var valid=Workbook(["WBS #","Level","Description"],["1.0","1","Root"],["1.1","2","Child"]);Assert.Equal("1.0",WbsSpreadsheet.Read(valid,"Space System WBS")[1].ParentCode);
    }
    [Fact] public void OutputFailureRollsBackWholeWbs()
    {
        var file=Workbook(["WBS #","Level","Description"],["1","1","Root"]);var rows=WbsSpreadsheet.Read(file,"Space System WBS");var store=new WbsStore(Path.Combine(dir,"db.sqlite"));
        Directory.CreateDirectory(Path.Combine(dir,"WBS"));File.WriteAllText(Path.Combine(dir,"WBS","Elements"),"block folder");
        Assert.ThrowsAny<IOException>(()=>store.Create("project","Failed","1",3,new WBS_Manager(),spreadsheet:rows));Assert.Empty(store.Load("project"));
    }
    public void Dispose(){SqliteConnection.ClearAllPools();Directory.Delete(dir,true);}
}
