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
    public void EditPersistsAllSystemPropertiesListsAndJson()
    {
        var store=new SystemsLibraryStore(Db);
        var system=new SE_System { Name="Vehicle",SystemType=SE_System.SystemTypeEnum.SoI };
        store.SaveNew(system,"project");
        var editable=Assert.Single(store.Load("project"));
        editable.Version="2.0";
        editable.SystemCategoryName="Flight Vehicle";
        editable.WBS_Level=3;
        editable.IsPurchasedPart=true;
        editable.MyUsers.Add(new Person("Ada","Lovelace"));
        editable.AddParameter(new CAD.CAD_Parameter { Name="Mass" });

        store.Update("project",editable);

        var saved=Assert.Single(store.Load("project"));
        Assert.Equal("2.0",saved.Version);
        Assert.Equal("Flight Vehicle",saved.SystemCategoryName);
        Assert.Equal(3,saved.WBS_Level);
        Assert.True(saved.IsPurchasedPart);
        Assert.Equal("Ada",Assert.Single(saved.MyUsers).FirstName);
        Assert.Equal("Mass",Assert.Single(saved.Parameters).Name);
        var json=File.ReadAllText(store.GetJsonPath(saved.ID!));
        Assert.Contains("Flight Vehicle",json);
        Assert.Contains("Lovelace",json);
        Assert.Contains("Mass",json);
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
    [Fact]
    public void NewSubsystemIsPersistedLinkedExportedAndAddedToParentList()
    {
        var store = new SystemsLibraryStore(Db);
        var parent = new SE_System { Name = "Vehicle", SystemType = SE_System.SystemTypeEnum.SoI };
        store.SaveNew(parent, "project");
        var child = new SE_System { Name = "Avionics", Description = "Flight electronics", SystemType = SE_System.SystemTypeEnum.Subsystem };

        store.SaveNewSubsystem("project", parent.ID!, child);

        var savedParent = Assert.Single(store.Load("project"), system => system.ID == parent.ID);
        Assert.Equal(child.ID, Assert.Single(savedParent.Subsystems).ID);
        Assert.Contains(store.Load("project"), system => system.ID == child.ID);
        Assert.True(File.Exists(store.GetJsonPath(child.ID!)));
        Assert.Contains("Avionics", File.ReadAllText(store.GetJsonPath(parent.ID!)));
        using var connection = new SqliteConnection("Data Source=" + Db + ";Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM SystemSubsystem WHERE ParentSystemId=$parent AND ChildSystemId=$child";
        command.Parameters.AddWithValue("$parent", parent.ID);
        command.Parameters.AddWithValue("$child", child.ID);
        Assert.Equal(1L, (long)command.ExecuteScalar()!);
    }
    [Fact]
    public void ExistingSubsystemChoicesAreFilteredAndLinkingIsIdempotent()
    {
        var store = new SystemsLibraryStore(Db);
        var parent = new SE_System { Name = "Vehicle", SystemType = SE_System.SystemTypeEnum.SoI };
        var available = new SE_System { Name = "Payload", SystemType = SE_System.SystemTypeEnum.ConfigurationItem };
        var wrongType = new SE_System { Name = "Enterprise", SystemType = SE_System.SystemTypeEnum.SoS };
        store.SaveNew(parent, "project");
        store.SaveNew(available);
        store.SaveNew(wrongType);

        Assert.Equal(available.ID, Assert.Single(store.LoadAvailableSubsystems(parent.ID!, SE_System.SystemTypeEnum.ConfigurationItem)).ID);
        store.AddSubsystem("project", parent.ID!, available.ID!);
        store.AddSubsystem("project", parent.ID!, available.ID!);

        Assert.Empty(store.LoadAvailableSubsystems(parent.ID!, SE_System.SystemTypeEnum.ConfigurationItem));
        Assert.Equal(available.ID, Assert.Single(store.LoadSubsystems(parent.ID!)).ID);
        Assert.Contains(store.Load("project"), system => system.ID == available.ID);
        Assert.True(File.Exists(store.GetJsonPath(available.ID!)));
        Assert.Throws<ArgumentException>(() => store.LoadAvailableSubsystems(parent.ID!, SE_System.SystemTypeEnum.SoS));
    }
    [Fact]
    public void SubsystemHierarchyRejectsCircularLinks()
    {
        var store = new SystemsLibraryStore(Db);
        var parent = new SE_System { Name = "Parent", SystemType = SE_System.SystemTypeEnum.SoI };
        var child = new SE_System { Name = "Child", SystemType = SE_System.SystemTypeEnum.Subsystem };
        store.SaveNew(parent, "project");
        store.SaveNew(child, "project");
        store.AddSubsystem("project", parent.ID!, child.ID!);
        Assert.Throws<InvalidOperationException>(() => store.AddSubsystem("project", child.ID!, parent.ID!));
    }
    public void Dispose(){if(Directory.Exists(folder))Directory.Delete(folder,true);}
}
