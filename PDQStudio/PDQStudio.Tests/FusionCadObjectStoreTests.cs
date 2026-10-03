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
    public void Dispose() { if(Directory.Exists(_dir))Directory.Delete(_dir,true); }
}
