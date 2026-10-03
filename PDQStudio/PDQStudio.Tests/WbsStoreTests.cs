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
    public void Dispose() { if (Directory.Exists(_directory)) Directory.Delete(_directory, true); }
}
