using Microsoft.Data.Sqlite;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Tests;

public sealed class ParentSystemTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "ParentSystems-" + Guid.NewGuid().ToString("N"));
    private readonly SystemsLibraryStore store;
    public ParentSystemTests() { Directory.CreateDirectory(folder); store = new(Path.Combine(folder, "app.db")); }
    public void Dispose() { SqliteConnection.ClearAllPools(); Directory.Delete(folder, true); }
    private SE_System New(string name, string project = "p")
    {
        var system = new SE_System { Name = name, SystemType = SE_System.SystemTypeEnum.SoI, WBS_Level=2 };
        store.SaveNew(system, project); return system;
    }

    [Fact]
    public void AssignReplaceAndRemoveKeepObjectsAndBothJsonSidesConsistent()
    {
        var child = New("Airframe"); var first = New("Aircraft"); var second = New("Fleet");
        store.SetParentSystem("p", child, first.ID);
        Assert.Equal(first.ID, store.Load("p").Single(s => s.ID == child.ID).ParentSystem!.ID);
        Assert.Equal(child.ID, Assert.Single(store.LoadSubsystems(first.ID!)).ID);
        Assert.Contains("Aircraft", File.ReadAllText(store.GetJsonPath(child.ID!)));
        store.SetParentSystem("p", child, second.ID);
        Assert.Empty(store.LoadSubsystems(first.ID!));
        Assert.Equal(second.ID, Assert.Single(store.LoadParentSystems(child.ID!)).ID);
        Assert.DoesNotContain("Airframe", File.ReadAllText(store.GetJsonPath(first.ID!)));
        store.SetParentSystem("p", child, null);
        Assert.Empty(store.LoadParentSystems(child.ID!));
        Assert.Empty(store.LoadSubsystems(second.ID!));
        Assert.Null(store.Load("p").Single(s => s.ID == child.ID).ParentSystem);
        Assert.Equal(3, store.Load("p").Count);
    }

    [Fact]
    public void NewParentIsCreatedAndLinkedWithJsonInOneSave()
    {
        var child = New("Airframe");
        var parent = new SE_System { Name = "Aircraft", SystemType = SE_System.SystemTypeEnum.SoS };
        store.SaveNewParentSystem("p", child, parent);
        Assert.Equal(parent.ID, Assert.Single(store.LoadParentSystems(child.ID!)).ID);
        Assert.Equal(child.ID, Assert.Single(store.LoadSubsystems(parent.ID!)).ID);
        Assert.True(File.Exists(store.GetJsonPath(parent.ID!)));
        Assert.True(File.Exists(store.GetJsonPath(child.ID!)));
    }

    [Fact]
    public void PickerAndSaveRejectSelfDescendantsAndOtherProjects()
    {
        var root = New("Root"); var child = New("Child"); var leaf = New("Leaf"); var other = New("Other", "other"); var valid = New("Valid");
        store.AddSubsystem("p", root.ID!, child.ID!); store.AddSubsystem("p", child.ID!, leaf.ID!);
        Assert.Equal(valid.ID, Assert.Single(store.LoadAvailableParents("p", root.ID!)).ID);
        Assert.Throws<InvalidOperationException>(() => store.SetParentSystem("p", root, root.ID));
        Assert.Throws<InvalidOperationException>(() => store.SetParentSystem("p", root, leaf.ID));
        Assert.Throws<InvalidOperationException>(() => store.SetParentSystem("p", root, other.ID));
        Assert.Empty(store.LoadParentSystems(root.ID!));
    }

    [Fact]
    public void JsonFailureRollsBackNewParentAndRelationship()
    {
        var child = New("Airframe"); var parent = New("Aircraft");
        store.SetParentSystem("p", child, parent.ID);
        var original = File.ReadAllText(store.GetJsonPath(child.ID!));
        var newParent = new SE_System { Name = "Fleet" };
        // A directory at a JSON destination prevents publication after the SQL changes.
        var blockedPath=store.GetJsonPath(parent.ID!);File.Move(blockedPath,blockedPath+".saved");Directory.CreateDirectory(blockedPath);
        Assert.ThrowsAny<IOException>(() => store.SaveNewParentSystem("p", child, newParent));
        Directory.Delete(blockedPath);File.Move(blockedPath+".saved",blockedPath);
        Assert.DoesNotContain(store.Load(), s => s.Name == "Fleet");
        Assert.Equal(parent.ID, Assert.Single(store.LoadParentSystems(child.ID!)).ID);
        Assert.Equal(parent.ID, child.ParentSystem!.ID);
        Assert.Equal(original, File.ReadAllText(store.GetJsonPath(child.ID!)));
    }

    [Fact]
    public void EditingChildRetainsAuthoritativeParentAndEditingParentRefreshesChildren()
    {
        var child = New("Airframe"); var parent = New("Aircraft");
        store.SetParentSystem("p", child, parent.ID);
        parent.Name = "Renamed Aircraft"; store.Update("p", parent);
        child.Description = "Updated"; store.Update("p", child);
        Assert.Equal("Renamed Aircraft", store.Load("p").Single(s => s.ID == child.ID).ParentSystem!.Name);
        Assert.Contains("Renamed Aircraft", File.ReadAllText(store.GetJsonPath(child.ID!)));
        Assert.Single(store.LoadSubsystems(parent.ID!));
    }
    [Fact] public void ExistingParentGetsLevelAboveChildInTablesReferencesAndJson()
    {
        var child=New("UAV");child.WBS_Level=3;store.Update("p",child);var parent=New("UAV System");
        parent.WBS_Level=9;store.Update("p",parent);
        store.SetParentSystem("p",child,parent.ID);
        Assert.Equal(2,Assert.Single(store.LoadParentSystems(child.ID!)).WBS_Level);
        Assert.Equal(3,Assert.Single(store.LoadSubsystems(parent.ID!)).WBS_Level);
        var saved=store.Load("p");Assert.Equal(2,saved.Single(s=>s.ID==parent.ID).WBS_Level);
        Assert.Equal(3,saved.Single(s=>s.ID==child.ID).WBS_Level);
        Assert.Equal(2,(int)Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(store.GetJsonPath(parent.ID!)))["WBS_Level"]!);
        Assert.Equal(3,(int)Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(store.GetJsonPath(child.ID!)))["WBS_Level"]!);
    }
    [Fact] public void NewParentUsesChildCatalogLevelAndPersistsIt()
    {
        var child=New("Catalog system");child.WBS_Level=0;child.Description="WBS 1.1.1; imported item";store.Update("p",child);
        var parent=new SE_System { Name="New parent" };store.SaveNewParentSystem("p",child,parent);
        Assert.Equal(3,child.WBS_Level);Assert.Equal(2,parent.WBS_Level);
        Assert.Equal(2,Assert.Single(store.LoadParentSystems(child.ID!)).WBS_Level);
    }
    [Theory] [InlineData(0)] [InlineData(1)]
    public void UnassignedOrRootChildRequiresExplicitLevelBeforeAddingParent(short level)
    {
        var child=New("Child");child.WBS_Level=level;store.Update("p",child);var parent=New("Parent");
        Assert.Throws<InvalidOperationException>(()=>store.SetParentSystem("p",child,parent.ID));
        Assert.Empty(store.LoadParentSystems(child.ID!));Assert.Equal(level,store.Load("p").Single(s=>s.ID==child.ID).WBS_Level);
        Assert.Equal(2,store.Load("p").Single(s=>s.ID==parent.ID).WBS_Level);
    }
    [Fact] public void FailedJsonPublicationRollsBackBothLevels()
    {
        var child=New("Child");var parent=New("Parent");
        Directory.CreateDirectory(store.GetJsonPath(parent.ID!));child.WBS_Level=4;
        Assert.ThrowsAny<IOException>(()=>store.SetParentSystem("p",child,parent.ID));
        var saved=store.Load("p");Assert.Equal(2,saved.Single(s=>s.ID==child.ID).WBS_Level);Assert.Equal(2,saved.Single(s=>s.ID==parent.ID).WBS_Level);
        Assert.Empty(store.LoadParentSystems(child.ID!));
    }

    [Fact] public void AddingUserAndRepairingParentDoesNotLoadOrRewriteUnrelatedSystems()
    {
        var child=New("UAV");var parent=New("UAV System");var unrelated=New("Unrelated","other");
        store.AddSubsystem("p",parent.ID!,child.ID!);
        using(var db=new SqliteConnection("Data Source="+store.DatabasePath))
        {
            db.Open();using var cmd=db.CreateCommand();cmd.CommandText="UPDATE SE_System SET WBS_Level=NULL WHERE ID=$parent; UPDATE SE_System SET MyAssemblyJson='invalid unrelated payload' WHERE ID=$other";
            cmd.Parameters.AddWithValue("$parent",parent.ID);cmd.Parameters.AddWithValue("$other",unrelated.ID);cmd.ExecuteNonQuery();
        }
        var sentinel=store.GetJsonPath(unrelated.ID!);File.WriteAllText(sentinel,"UNTOUCHED");
        child.MyUsers.Add(new Person { FirstName="Bob",LastName="Johnson" });
        store.SetParentSystem("p",child,parent.ID);
        Assert.Equal("UNTOUCHED",File.ReadAllText(sentinel));
        var saved=store.Load("p").Single(s=>s.ID==child.ID);
        Assert.Equal("Bob Johnson",Assert.Single(saved.MyUsers).FullName);
        Assert.Equal(1,Assert.Single(store.LoadParentSystems(child.ID!)).WBS_Level);
        Assert.True(new FileInfo(store.GetJsonPath(parent.ID!)).Length<100_000);
        Assert.Contains("Bob",File.ReadAllText(store.GetJsonPath(child.ID!)));
    }

}