using Newtonsoft.Json.Linq;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Tests;
public sealed class WbsStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "wbs-tests-" + Guid.NewGuid());
    private WbsStore Store => new(Path.Combine(_directory, "test.db"));
    [Fact]
    public void CreatesDatabaseAndJsonAndReopensThroughManager()
    {
        var manager = new WBS_Manager();
        var record = Store.Create("a", "Flight system", "1.2", 3, manager);
        Assert.Equal("Flight system", manager.CurrentWBS!.Name);
        var json = JObject.Parse(File.ReadAllText(record.JsonPath));
        Assert.Equal("Flight system", (string?)json["Name"]);
        Assert.Equal(3, (int?)json["ControlAccountLevel"]);
        var reopened = new WBS_Manager();
        var model = Store.Open("a", record.Id, reopened);
        Assert.Equal("1.2", model.Version);
        Assert.Equal(3, model.ControlAccountLevel);
        Assert.Same(model, reopened.CurrentWBS);
        Assert.Same(reopened, model.Manager);
        Store.Open("a", record.Id, reopened);
        Assert.Single(reopened.MyWBSes);
        Assert.Single(Store.Load("a"));
    }
    [Fact]
    public void ProjectScopingAndRemovalRetainExport()
    {
        var manager = new WBS_Manager();
        var record = Store.Create("a", "A", "1", 0, manager);
        Assert.Empty(Store.Load("b"));
        Assert.Throws<InvalidOperationException>(() => Store.Open("b", record.Id, manager));
        Assert.False(Store.Remove("b", record, manager));
        Assert.True(Store.Remove("a", record, manager));
        Assert.Empty(Store.Load("a"));
        Assert.Empty(manager.MyWBSes);
        Assert.Null(manager.CurrentWBS);
        Assert.True(File.Exists(record.JsonPath));
    }
    [Fact]
    public void MissingExportDoesNotPreventOpeningDatabaseSnapshot()
    {
        var manager = new WBS_Manager();
        var record = Store.Create("a", "A", "1", 0, manager);
        File.Delete(record.JsonPath);
        Assert.Equal("A", Store.Open("a", record.Id, manager).Name);
    }
    [Theory]
    [InlineData("", "1", 0)]
    [InlineData("A", "", 0)]
    [InlineData("A", "1", -1)]
    public void RejectsInvalidInput(string name, string version, int level)
    {
        Assert.ThrowsAny<ArgumentException>(() => Store.Create("a", name, version, level, new WBS_Manager()));
        Assert.Empty(Store.Load("a"));
    }
    [Fact]
    public void RemoveWithElementsAndWorkLinksRetainsExportsAndProjectObjects()
    {
        var manager=new WBS_Manager(); var store=Store;
        var wbs=store.Create("p","Flight","1",0,manager);
        var elements=new WbsElementStore(store.DatabasePath);
        var element=new WBS_Element { WbsId=wbs.Id,Name="Stage",Code="1.1" };
        elements.Save("p",element,true);
        using(var db=new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={store.DatabasePath};Pooling=False"))
        {
            db.Open(); using var cmd=db.CreateCommand();
            cmd.CommandText="CREATE TABLE Designs(Id TEXT,ProjectId TEXT,Name TEXT); INSERT INTO Designs VALUES('design','p','Stage'); INSERT INTO WBS_Element_WorkItem VALUES($element,'Design','design','Stage')";
            cmd.Parameters.AddWithValue("$element",element.Id); cmd.ExecuteNonQuery();
        }
        Assert.False(store.Remove("other",wbs,manager));
        Assert.Single(elements.Load("p",wbs.Id));
        Assert.True(store.Remove("p",wbs,manager));
        Assert.Empty(store.Load("p")); Assert.True(File.Exists(wbs.JsonPath)); Assert.True(File.Exists(elements.JsonPath(element.Id)));
        using var verify=new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={store.DatabasePath};Pooling=False"); verify.Open();
        using var query=verify.CreateCommand(); query.CommandText="SELECT (SELECT COUNT(*) FROM WBS_Element)+(SELECT COUNT(*) FROM WBS_Element_WorkItem)";
        Assert.Equal(0L,(long)query.ExecuteScalar()!);
        query.CommandText="SELECT COUNT(*) FROM Designs WHERE Id='design'"; Assert.Equal(1L,(long)query.ExecuteScalar()!);
    }
    [Fact]
    public void RemoveRollsBackAllChangesIfAnotherRecordStillReferencesWbs()
    {
        var manager=new WBS_Manager(); var store=Store; var wbs=store.Create("p","Flight","1",0,manager);
        var elements=new WbsElementStore(store.DatabasePath); var element=new WBS_Element { WbsId=wbs.Id,Name="Stage",Code="1.1" }; elements.Save("p",element,true);
        using(var db=new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={store.DatabasePath};Pooling=False;Foreign Keys=True"))
        {
            db.Open(); using var cmd=db.CreateCommand(); cmd.CommandText="CREATE TABLE OtherLink(WbsId TEXT REFERENCES WBS(Id)); INSERT INTO OtherLink VALUES($id)"; cmd.Parameters.AddWithValue("$id",wbs.Id); cmd.ExecuteNonQuery();
        }
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(()=>store.Remove("p",wbs,manager));
        Assert.Single(store.Load("p")); Assert.Single(elements.Load("p",wbs.Id)); Assert.Same(manager.CurrentWBS,Assert.Single(manager.MyWBSes));
    }
    public void Dispose() { if (Directory.Exists(_directory)) Directory.Delete(_directory, true); }
}
