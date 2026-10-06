using Microsoft.Data.Sqlite;
using Newtonsoft.Json.Linq;
using PDQStudio.Services;
using SE_Library;
namespace PDQStudio.Tests;
public sealed class WbsSystemMappingTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "wbs-map-" + Guid.NewGuid());
    private string Db => Path.Combine(_dir, "test.db");
    [Theory]
    [InlineData(SE_System.SystemTypeEnum.SoI)]
    [InlineData(SE_System.SystemTypeEnum.SoS)]
    public void SavesMappingInRecordDatabaseAndJson(SE_System.SystemTypeEnum type)
    {
        var system = new SE_System { ID = Guid.NewGuid().ToString(), Name = "Target", SystemType = type };
        new SystemsLibraryStore(Db).SaveNew(system, "project");
        var store = new WbsStore(Db);
        var row = store.Create("project", "WBS", "1", 3, new WBS_Manager(), systemId: system.ID);
        Assert.Equal(system.ID, row.SystemId);
        Assert.Equal(system.ID, Assert.Single(store.Load("project")).SystemId);
        var json = File.ReadAllText(row.JsonPath);
        Assert.Equal(system.ID, (string?)JObject.Parse(json)["SystemId"]);
        using var db = new SqliteConnection($"Data Source={Db};Pooling=False"); db.Open();
        using var cmd = db.CreateCommand(); cmd.CommandText = "SELECT DataJson FROM WBS";
        Assert.Equal(json, cmd.ExecuteScalar());
    }
    [Theory]
    [InlineData(2, "project")]
    [InlineData(0, "other")]
    [InlineData(1, "other")]
    public void RejectsIneligibleOrOtherProjectsSystem(int type, string owner)
    {
        var system = new SE_System { ID = "system", Name = "Target", SystemType = (SE_System.SystemTypeEnum)type };
        new SystemsLibraryStore(Db).SaveNew(system, owner);
        var store = new WbsStore(Db);
        Assert.Throws<InvalidOperationException>(() => store.Create("project", "WBS", "1", 3, new WBS_Manager(), systemId: system.ID));
        Assert.Empty(store.Load("project"));
        Assert.False(Directory.Exists(Path.Combine(_dir, "WBS")));
    }
    [Fact]
    public void MigratesExistingTableWithoutLosingRecords()
    {
        Directory.CreateDirectory(_dir);
        using (var db = new SqliteConnection($"Data Source={Db};Pooling=False"))
        {
            db.Open(); using var cmd = db.CreateCommand();
            cmd.CommandText = "CREATE TABLE WBS(Id TEXT PRIMARY KEY,ProjectId TEXT,Name TEXT,Version TEXT,JsonPath TEXT,DataJson TEXT,CreatedUtc TEXT); INSERT INTO WBS VALUES('old','project','Old','1','old.json','{}','today');";
            cmd.ExecuteNonQuery();
        }
        var store = new WbsStore(Db);
        var row = Assert.Single(store.Load("project"));
        Assert.Equal("old", row.Id); Assert.Null(row.SystemId);
        Assert.Single(store.Load("project"));
    }
    public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }
}
