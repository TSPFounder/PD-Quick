using PDQStudio.Services;
namespace PDQStudio.Tests;
public sealed class AnalysesStoreTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "Analyses-" + Guid.NewGuid().ToString("N"));
    private string Db => Path.Combine(folder, "app.db");
    [Theory]
    [InlineData(AnalysisModelType.Simulink)]
    [InlineData(AnalysisModelType.Mystran)]
    [InlineData(AnalysisModelType.FEMAP)]
    public void ModelsSurviveReopeningAndBelongOnlyToTheirProject(AnalysisModelType type)
    {
        var store = new AnalysesStore(Db);
        var saved = store.Create("project-a", "  Test model  ", "O'Brien's analysis", type);
        var loaded = Assert.Single(new AnalysesStore(Db).Load("project-a"));
        Assert.Equal(saved, loaded);
        Assert.Equal("Test model", loaded.Name);
        Assert.Equal(type, loaded.ModelType);
        Assert.Empty(store.Load("project-b"));
    }
    [Fact]
    public void RepeatedNamesRemainDistinctAndNullDescriptionIsSupported()
    {
        var store = new AnalysesStore(Db);
        var first = store.Create("a", "Model", null, AnalysisModelType.Simulink);
        var second = store.Create("a", "Model", "", AnalysisModelType.FEMAP);
        store.Create("b", "Model", "", AnalysisModelType.Mystran);
        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal("", first.Description);
        Assert.Equal(2, store.Load("a").Count);
        Assert.Single(store.Load("b"));
    }
    [Fact]
    public void RemoveIsProjectScoped()
    {
        var store=new AnalysesStore(Db);
        var first=store.Create("a","First","",AnalysisModelType.Simulink);
        var second=store.Create("b","Second","",AnalysisModelType.FEMAP);
        Assert.True(store.Remove("a",first.Id));
        Assert.False(store.Remove("a",first.Id));
        Assert.Empty(store.Load("a"));
        Assert.Equal(second,Assert.Single(store.Load("b")));
    }
    [Fact]
    public void InvalidInputDoesNotCreateRows()
    {
        var store = new AnalysesStore(Db);
        Assert.Throws<ArgumentException>(() => store.Create(" ", "Model", "", AnalysisModelType.Simulink));
        Assert.Throws<ArgumentException>(() => store.Create("a", " ", "", AnalysisModelType.Simulink));
        Assert.Throws<ArgumentException>(() => store.Create("a", "Model", "", (AnalysisModelType)999));
        Assert.Empty(store.Load("a"));
    }
    public void Dispose()
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
    }
}
