using PDQStudio.Services;
namespace PDQStudio.Tests;
public sealed class SimulationsStoreTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "Simulations-" + Guid.NewGuid().ToString("N"));
    private string Db => Path.Combine(folder, "app.db");
    [Fact]
    public void UnrealProjectRecordSurvivesReopening()
    {
        var store = new SimulationsStore(Db);
        var path = Path.Combine(folder, "O'Brien UE project.uproject");
        var saved = store.Create("project-a", "  Test simulation  ", "O'Brien's simulation", path);
        var loaded = Assert.Single(new SimulationsStore(Db).Load("project-a"));
        Assert.Equal(saved, loaded);
        Assert.Equal("Test simulation", loaded.Name);
        Assert.Equal(path, loaded.UnrealProjectPath);
        Assert.Empty(store.Load("project-b"));
    }
    [Fact]
    public void RecordCanBeCreatedBeforeChoosingAnUnrealProject()
    {
        var store = new SimulationsStore(Db);
        var saved = store.Create("a", "Simulation", null, null);
        Assert.Equal("", saved.Description);
        Assert.Equal("", Assert.Single(store.Load("a")).UnrealProjectPath);
    }
    [Fact]
    public void RepeatedNamesRemainIndependentAndProjectScoped()
    {
        var store = new SimulationsStore(Db);
        var first = store.Create("a", "Simulation", "", "");
        var second = store.Create("a", "Simulation", "", "");
        store.Create("b", "Simulation", "", "");
        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(2, store.Load("a").Count);
        Assert.Single(store.Load("b"));
    }
    [Fact]
    public void RemoveIsProjectScopedAndDoesNotDeleteTheUnrealProject()
    {
        var store=new SimulationsStore(Db);
        var path=Path.Combine(folder,"Factory.uproject");
        Directory.CreateDirectory(folder);
        File.WriteAllText(path,"{}");
        var first=store.Create("a","First","",path);
        var second=store.Create("b","Second","","");
        Assert.True(store.Remove("a",first.Id));
        Assert.False(store.Remove("a",first.Id));
        Assert.True(File.Exists(path));
        Assert.Empty(store.Load("a"));
        Assert.Equal(second,Assert.Single(store.Load("b")));
    }
    [Fact]
    public void InvalidInputsAreRejectedWithoutWritingRecords()
    {
        var store = new SimulationsStore(Db);
        Assert.Throws<ArgumentException>(() => store.Create(" ", "Simulation", "", ""));
        Assert.Throws<ArgumentException>(() => store.Create("a", " ", "", ""));
        Assert.Throws<ArgumentException>(() => store.Create("a", "Simulation", "", "relative.uproject"));
        Assert.Throws<ArgumentException>(() => store.Create("a", "Simulation", "", Path.Combine(folder, "model.txt")));
        Assert.Empty(store.Load("a"));
    }
    public void Dispose()
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
    }
}
