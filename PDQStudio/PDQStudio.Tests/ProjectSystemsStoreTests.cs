using Microsoft.Data.Sqlite;
using PDQStudio.Services;
using SE_Library;
namespace PDQStudio.Tests;
public sealed class ProjectSystemsStoreTests : IDisposable
{
    private readonly string folder=Path.Combine(Path.GetTempPath(),"ProjectSystems-"+Guid.NewGuid().ToString("N"));
    private string Db=>Path.Combine(folder,"app.db");
    [Fact]
    public void NewSystemIsSavedAndLinkedOnlyToSelectedProject()
    {
        var store=new SystemsLibraryStore(Db);
        var system=new SE_System{Name="Avionics",Description="Controls",SystemType=SE_System.SystemTypeEnum.Subsystem};
        store.SaveNew(system,"project-a");
        var reopened=new SystemsLibraryStore(Db);
        Assert.Equal(system.ID,Assert.Single(reopened.Load("project-a")).ID);
        Assert.Empty(reopened.Load("project-b"));
        Assert.Single(reopened.Load());
    }
    [Fact]
    public void ExistingSystemCanBeSharedWithoutCopyingOrDuplicateLinks()
    {
        var store=new SystemsLibraryStore(Db);
        var system=new SE_System{Name="Shared"};
        store.SaveNew(system);
        store.AddToProject("a",system.ID);
        store.AddToProject("a",system.ID);
        store.AddToProject("b",system.ID);
        Assert.Single(store.Load());
        Assert.Equal(system.ID,Assert.Single(store.Load("a")).ID);
        Assert.Equal(system.ID,Assert.Single(store.Load("b")).ID);
    }
    [Fact]
    public void InvalidLinkRollsBackNewSystem()
    {
        var store=new SystemsLibraryStore(Db);
        Assert.Throws<ArgumentException>(()=>store.SaveNew(new SE_System{Name="Invalid"}," "));
        Assert.Empty(store.Load());
    }
    [Fact]
    public void MissingSystemCannotBeLinked()
    {
        var store=new SystemsLibraryStore(Db);
        Assert.Throws<SqliteException>(()=>store.AddToProject("a","missing"));
        Assert.Empty(store.Load("a"));
    }
    public void Dispose(){if(Directory.Exists(folder))Directory.Delete(folder,true);}
}