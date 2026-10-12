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
        var system = new SE_System { Name = name, SystemType = SE_System.SystemTypeEnum.SoI };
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
        var blocker = New("Blocked"); Directory.CreateDirectory(store.GetJsonPath(blocker.ID!));
        Assert.ThrowsAny<IOException>(() => store.SaveNewParentSystem("p", child, newParent));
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
}