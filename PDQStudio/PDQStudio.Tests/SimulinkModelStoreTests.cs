using PDQStudio.Services;
namespace PDQStudio.Tests;
public sealed class SimulinkModelStoreTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "PDQuickModels-" + Guid.NewGuid().ToString("N"));
    [Fact]
    public void ModelsPersistAndAreScopedToProjectWithoutDuplicates()
    {
        var db = Path.Combine(folder, "PDQuick.db");
        var store = new SimulinkModelStore(db);
        store.Register("a", Path.Combine(folder, "engine.slx"));
        store.Register("a", Path.Combine(folder, "engine.slx"));
        store.Register("b", Path.Combine(folder, "other.mdl"));
        Assert.Equal("engine", Assert.Single(new SimulinkModelStore(db).Load("a")).Name);
        Assert.Empty(store.Load("c"));
    }
    [Fact]
    public void WtGuiIsRegisteredAsGuiAndMissingFileIsReported()
    {
        var store = new SimulinkModelStore(Path.Combine(folder,"PDQuick.db"));
        store.Register("a", Path.Combine(folder,"wtGui.m"));
        var item = Assert.Single(store.Load("a"));
        Assert.Equal("MATLAB GUI",item.Kind);
        Assert.False(item.Exists);
        Assert.Throws<FileNotFoundException>(()=>item.OpenCommand());
    }
    [Theory]
    [InlineData(".slx")]
    [InlineData(".mdl")]
    public void SelectedModelPathIsSafelyQuoted(string extension)
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder,"O'Brien"+extension);
        File.WriteAllText(path,"");
        var model = new SimulinkModelEntry("a","model",path,"Simulink Model");
        var command=model.OpenCommand();
        Assert.StartsWith("open_system(",command);
        Assert.Contains("O''Brien",command);
        Assert.DoesNotContain("wtGui",command);
    }
    [Fact]
    public void UnrelatedScriptsAreNotAccepted()
    {
        var store=new SimulinkModelStore(Path.Combine(folder,"PDQuick.db"));
        Assert.Throws<ArgumentException>(()=>store.Register("a",Path.Combine(folder,"other.m")));
    }
    public void Dispose(){if(Directory.Exists(folder))Directory.Delete(folder,true);}
}
