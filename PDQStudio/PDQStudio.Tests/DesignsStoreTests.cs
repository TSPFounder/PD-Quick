using CAD;
using PDQStudio.Services;
using SE_Library;
namespace PDQStudio.Tests;
public sealed class DesignsStoreTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "Designs-" + Guid.NewGuid().ToString("N"));
    private string Db => Path.Combine(folder, "app.db");
    [Fact]
    public void EveryModelTypeSurvivesReopeningTheDatabase()
    {
        var store = new DesignsStore(Db);
        foreach (var type in Enum.GetValues<CAD_Model.CAD_ModelTypeEnum>())
        {
            var saved = store.Create("a", new CAD_Model {
                Name = "  " + type + "  ", Description = "O'Brien's model", Version = "1.2",
                FilePath = @"C:\models\design.f3d", ModelType = type,
                CAD_AppName = CAD_Model.CAD_AppEnum.Fusion360, FileType = CAD_Model.CAD_FileTypeEnum.other
            });
            var loaded = new DesignsStore(Db).Load("a").Single(d => d.Id == saved.Id).Model;
            Assert.Equal(type.ToString(), loaded.Name);
            Assert.Equal(type, loaded.ModelType);
            Assert.Equal("O'Brien's model", loaded.Description);
            Assert.Equal("1.2", loaded.Version);
            Assert.Equal(@"C:\models\design.f3d", loaded.FilePath);
            Assert.Equal(CAD_Model.CAD_AppEnum.Fusion360, loaded.CAD_AppName);
            Assert.Equal(CAD_Model.CAD_FileTypeEnum.other, loaded.FileType);
        }
        Assert.Equal(Enum.GetValues<CAD_Model.CAD_ModelTypeEnum>().Length, store.Load("a").Count);
    }
    [Fact]
    public void ProjectsAreIsolatedAndSameNamesHaveDistinctIdentities()
    {
        var store = new DesignsStore(Db);
        var first = store.Create("a", new CAD_Model { Name = "Model" });
        var second = store.Create("a", new CAD_Model { Name = "Model" });
        store.Create("b", new CAD_Model { Name = "Other" });
        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(2, store.Load("a").Count);
        Assert.Equal("Other", Assert.Single(store.Load("b")).Model.Name);
        Assert.Empty(store.Load("c"));
        Assert.Null(store.Load("a")[0].Model.Description);
    }
    [Fact]
    public void RemoveDeletesOnlyTheSelectedProjectsDesign()
    {
        var store=new DesignsStore(Db);
        var first=store.Create("a",new CAD_Model{Name="First"});
        var second=store.Create("b",new CAD_Model{Name="Second"});
        Assert.True(store.Remove("a",first.Id));
        Assert.False(store.Remove("a",first.Id));
        Assert.Empty(store.Load("a"));
        Assert.Equal(second.Id,Assert.Single(store.Load("b")).Id);
    }
    [Fact]
    public void InvalidInputIsNotPersisted()
    {
        var store = new DesignsStore(Db);
        Assert.Throws<ArgumentException>(() => store.Create(" ", new CAD_Model { Name = "Model" }));
        Assert.Throws<ArgumentException>(() => store.Create("a", new CAD_Model { Name = " " }));
        Assert.Throws<ArgumentException>(() => store.Create("a", new CAD_Model { Name = "Model", ModelType = (CAD_Model.CAD_ModelTypeEnum)999 }));
        Assert.Empty(store.Load("a"));
    }
    [Fact]
    public void DesignIsLinkedToAProjectSystemWithItsConcreteCadType()
    {
        var systems=new SystemsLibraryStore(Db);
        var system=new SE_System { Name="Airframe System",SystemType=SE_System.SystemTypeEnum.Subsystem };
        systems.SaveNew(system,"project");
        var store=new DesignsStore(Db);
        var design=store.Create("project",new CAD_Model { Name="Wing",ModelType=CAD_Model.CAD_ModelTypeEnum.Assembly });

        store.LinkToSystem("project",system.ID!,design.Id,"CAD_Assembly","cad-object-1");

        var link=Assert.Single(store.LoadSystemDesigns("project",system.ID!));
        Assert.Equal(design.Id,link.DesignId);
        Assert.Equal("CAD_Assembly",link.DesignType);
        Assert.Equal("cad-object-1",link.CadObjectId);
        Assert.Throws<InvalidOperationException>(()=>store.LinkToSystem("other",system.ID!,design.Id,"CAD_Assembly","cad-object-1"));
        Assert.Throws<ArgumentException>(()=>store.LinkToSystem("project",system.ID!,design.Id,"CAD_Model","cad-object-1"));
    }
    public void Dispose()
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
    }
}
