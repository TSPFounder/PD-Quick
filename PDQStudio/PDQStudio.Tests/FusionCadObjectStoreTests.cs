using PDQStudio.Services;
using Newtonsoft.Json.Linq;
namespace PDQStudio.Tests;
public sealed class FusionCadObjectStoreTests : IDisposable
{
    private readonly string _dir=Path.Combine(Path.GetTempPath(),"fusion-object-tests-"+Guid.NewGuid());
    [Theory]
    [InlineData("Part")][InlineData("Assembly")][InlineData("Drawing")][InlineData("Hybrid")][InlineData("Electronics")][InlineData("Electronics Library")]
    public void SavesPropertiesReopensAndUpdatesWithoutDuplicates(string kind)
    {
        var store=new FusionCadObjectStore(Path.Combine(_dir,"db.sqlite"));
        var project=new SavedFusionProject("parent","fusion","Project","","Hub","now");
        var type=FusionCadObjectStore.ObjectTypes[kind];var model=Activator.CreateInstance(type)!;
        var name=type.GetProperty("Name")??type.GetProperty("Title")!;name.SetValue(model,"First");
        var record=store.Save(project,kind,model);
        Assert.Equal("First",(string?)JObject.Parse(File.ReadAllText(record.JsonPath))[name.Name]);
        var saved=Assert.Single(store.Load(project)); Assert.Equal(type,saved.Model.GetType());
        name.SetValue(saved.Model,"Changed");store.Save(project,kind,saved.Model,saved.Id);
        Assert.Equal("Changed",Assert.Single(store.Load(project)).Name);
        Assert.Empty(store.Load(project with { FusionId="other" }));
        Assert.Throws<InvalidOperationException>(()=>store.Save(project with { ProjectId="other" },kind,saved.Model,saved.Id));
    }
    [Fact]
    public void InitializeCreatesAllFiveTablesAndProjectIndexesWithoutObjects()
    {
        var path = Path.Combine(_dir, "db.sqlite");
        var store = new FusionCadObjectStore(path);
        store.Initialize();
        store.Initialize();
        using var db = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={path};Pooling=False");
        db.Open();
        foreach (var table in new[] { "CAD_Part", "CAD_Assembly", "CAD_Drawing", "CAD_Model", "CAD_Library" })
        {
            using var cmd = db.CreateCommand();
            cmd.CommandText = $"SELECT COUNT(*) FROM [{table}]";
            Assert.Equal(0L, cmd.ExecuteScalar());
            cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='index' AND name=$name";
            cmd.Parameters.AddWithValue("$name", $"IX_{table}_ProjectId_FusionProjectId");
            Assert.Equal(1L, cmd.ExecuteScalar());
            cmd.Parameters["$name"].Value=$"IX_{table}_ProjectId_DesignId";
            Assert.Equal(1L,cmd.ExecuteScalar());
        }
    }
    [Fact]
    public void AssociatesSavedCadObjectWithSelectedDesign()
    {
        var store=new FusionCadObjectStore(Path.Combine(_dir,"design.sqlite"));
        var project=new SavedFusionProject("project","fusion","Project","","Hub","now");
        var saved=store.Save(project,"Part",new CAD.CAD_Part { Name="Wing" },designId:"design-1");
        Assert.Equal("design-1",saved.DesignId);
        Assert.Equal(saved.Id,store.LoadForDesign(project,"design-1")?.Id);
        Assert.Null(store.LoadForDesign(project,"another-design"));
        var changed=store.Save(project,"Assembly",new CAD.CAD_Assembly { Name="Wing Assembly" },designId:"design-1");
        Assert.Equal(changed.Id,store.LoadForDesign(project,"design-1")?.Id);
        Assert.Null(store.Load(project).Single(x=>x.Id==saved.Id).DesignId);
        var local=project with { FusionId="local-design:design-2" };
        var localObject=store.Save(local,"Part",new CAD.CAD_Part { Name="Local" },designId:"design-2");
        var linked=project with { FusionId="real-fusion-project" };
        Assert.Equal(localObject.Id,store.LoadForDesign(linked,"design-2")?.Id);
        store.Save(linked,"Part",localObject.Model,localObject.Id,"design-2");
        Assert.Equal(localObject.Id,Assert.Single(store.Load(linked)).Id);
    }
    [Fact]
    public void LoadsAssembliesAcrossFusionProjectsForTheOwningProject()
    {
        var store=new FusionCadObjectStore(Path.Combine(_dir,"assemblies.sqlite"));
        var first=new SavedFusionProject("project","fusion-1","First","","Hub","now");
        var second=first with { FusionId="fusion-2",Name="Second" };
        store.Save(first,"Assembly",new CAD.CAD_Assembly { Name="Wing" },designId:"wing-design");
        store.Save(second,"Assembly",new CAD.CAD_Assembly { Name="Airframe" },designId:"airframe-design");
        store.Save(first,"Part",new CAD.CAD_Part { Name="Rib" },designId:"rib-design");
        store.Save(first with { ProjectId="other" },"Assembly",new CAD.CAD_Assembly { Name="Other" });

        var assemblies=store.LoadForProject("project","Assembly");

        Assert.Equal(new[] { "Airframe", "Wing" },assemblies.Select(x=>x.Name));
        Assert.All(assemblies,x=>Assert.IsType<CAD.CAD_Assembly>(x.Model));
    }
    public void Dispose() { if(Directory.Exists(_dir))Directory.Delete(_dir,true); }
}
