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
    [Fact]
    public void EditUpdatesSharedRecordAndJsonWithoutChangingLinks()
    {
        var store = new SystemsLibraryStore(Db);
        var system = new SE_System { Name = "Original", Description = "Before" };
        store.SaveNew(system, "a");
        store.AddToProject("b", system.ID);
        store.Update("a", system.ID, "  Updated  ", "After", SE_System.SystemTypeEnum.Subsystem);
        Assert.Single(store.Load());
        Assert.Equal("Updated", Assert.Single(store.Load("a")).Name);
        Assert.Equal("After", Assert.Single(store.Load("b")).Description);
        var exported = (SE_System)ObjectPropertyColumns.DeserializeObject(File.ReadAllText(store.GetJsonPath(system.ID)), typeof(SE_System));
        Assert.Equal(system.ID, exported.ID);
        Assert.Equal("Updated", exported.Name);
        Assert.Equal(SE_System.SystemTypeEnum.Subsystem, exported.SystemType);
        store.Update("a", system.ID, "Second edit", "New", SE_System.SystemTypeEnum.Other);
        Assert.Contains("Second edit", File.ReadAllText(store.GetJsonPath(system.ID)));
    }
    [Fact]
    public void WrongProjectOrInvalidInputCannotUpdateSystem()
    {
        var store = new SystemsLibraryStore(Db);
        var system = new SE_System { Name = "Original" };
        store.SaveNew(system, "a");
        Assert.Throws<InvalidOperationException>(() => store.Update("b", system.ID, "Changed", "", SE_System.SystemTypeEnum.Other));
        Assert.Throws<ArgumentException>(() => store.Update("a", system.ID, " ", "", SE_System.SystemTypeEnum.Other));
        Assert.Equal("Original", Assert.Single(store.Load()).Name);
        Assert.False(File.Exists(store.GetJsonPath(system.ID)));
    }
    [Fact]
    public void JsonFailureRollsBackDatabaseEdit()
    {
        var store = new SystemsLibraryStore(Db);
        var system = new SE_System { Name = "Original" };
        store.SaveNew(system, "a");
        Directory.CreateDirectory(store.GetJsonPath(system.ID));
        Assert.ThrowsAny<IOException>(() => store.Update("a", system.ID, "Changed", "", SE_System.SystemTypeEnum.Other));
        Assert.Equal("Original", Assert.Single(store.Load()).Name);
    }
    public void Dispose(){if(Directory.Exists(folder))Directory.Delete(folder,true);}
}