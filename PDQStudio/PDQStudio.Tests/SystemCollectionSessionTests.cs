using System.Collections;
using PDQStudio.Services;
using SE_Library;
namespace PDQStudio.Tests;
public sealed class SystemCollectionSessionTests
{
    [Fact]
    public void ClearAllAssociationsClearsDesignsAnalysesAndInterfacingComponents()
    {
        var system = new SE_System { Name = "Vehicle", ID = "system-id" };
        var collections = new[] { "Designs", "Analyses", "InterfacingComponents" }
            .Select(name => (IList)typeof(SE_System).GetProperty(name)!.GetValue(system)!).ToArray();
        foreach (var collection in collections)
        {
            var type = collection.GetType().GetGenericArguments()[0];
            collection.Add(CadPropertyEditing.Create(type));
            Assert.Single(collection.Cast<object>());
        }
        system.ClearAllAssociations();
        foreach (var collection in collections) Assert.Empty(collection.Cast<object>());
        system.ClearAllAssociations();
        Assert.Equal("Vehicle", system.Name);
        Assert.Equal("system-id", system.ID);
    }

    [Theory]
    [InlineData("Analyses")]
    [InlineData("Designs")]
    [InlineData("InterfacingComponents")]
    public void CollectionChangesAreStagedResetAndPersisted(string propertyName)
    {
        var property = typeof(SE_System).GetProperty(propertyName)!;
        var itemType = property.PropertyType.GetGenericArguments()[0];
        var system = new SE_System { Name = "Collection test" };
        var target = (IList)property.GetValue(system)!;
        object Item(string name) {
            var item = CadPropertyEditing.Create(itemType);
            itemType.GetProperty("Name")!.SetValue(item, name);
            itemType.GetProperty("ID")?.SetValue(item, Guid.NewGuid().ToString());
            return item;
        }
        var original = Item("Original"); target.Add(original);
        var session = new SystemCollectionSession(itemType, target);
        var edited = SystemCollectionSession.Clone(session.Items[0]);
        itemType.GetProperty("Name")!.SetValue(edited, "Edited"); session.Replace(0, edited);
        session.Add(Item("Created"));
        Assert.Single(target.Cast<object>());
        Assert.Equal("Original", itemType.GetProperty("Name")!.GetValue(original));
        session.Reset();
        Assert.Single(session.Items);
        Assert.Equal("Original", itemType.GetProperty("Name")!.GetValue(session.Items[0]));
        session.Items.RemoveAt(0); session.Add(Item("Saved")); session.ApplyTo(target);
        itemType.GetProperty("Name")!.SetValue(session.Items[0], "Later unsaved edit");
        Assert.Equal("Saved", itemType.GetProperty("Name")!.GetValue(target[0]));
        var folder = Path.Combine(Path.GetTempPath(), "SystemCollections", Guid.NewGuid().ToString("N"));
        try {
            var path = Path.Combine(folder, "test.db");
            new SystemsLibraryStore(path).SaveNew(system, "project");
            var loaded = Assert.Single(new SystemsLibraryStore(path).Load("project"));
            var saved = Assert.Single(((IList)property.GetValue(loaded)!).Cast<object>());
            Assert.Equal("Saved", itemType.GetProperty("Name")!.GetValue(saved));
            Assert.Throws<ArgumentException>(() => session.Add(SystemCollectionSession.Clone(session.Items[0])));
            Assert.Throws<ArgumentException>(() => session.Add(new object()));
        } finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }
}
