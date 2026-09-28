using PDQStudio.Services;
using SE_Library;
namespace PDQStudio.Tests;
public sealed class MissionsStoreTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "Missions-" + Guid.NewGuid().ToString("N"));
    private string Db => Path.Combine(folder, "app.db");
    [Fact]
    public void CreateAndEditRoundTripAllEditableMissionFields()
    {
        var store = new MissionsStore(Db);
        var mission = new Mission { MissionName="  First  ", Description="O'Brien's mission", Theme="Exploration", Narrative="Line 1\nLine 2" };
        store.Create("a", mission);
        Assert.False(string.IsNullOrWhiteSpace(mission.MissionID));
        var loaded = Assert.Single(new MissionsStore(Db).Load("a"));
        Assert.Equal("First", loaded.MissionName);
        Assert.Equal(mission.Description, loaded.Description);
        Assert.Equal(mission.Theme, loaded.Theme);
        Assert.Equal(mission.Narrative, loaded.Narrative);
        var id = loaded.MissionID;
        loaded.MissionName="Updated"; loaded.Description="Edited"; loaded.Theme="New theme"; loaded.Narrative="New narrative";
        store.Update("a",loaded);
        var edited=Assert.Single(store.Load("a"));
        Assert.Equal(id,edited.MissionID);
        Assert.Equal("Updated",edited.MissionName);
        Assert.Equal("Edited",edited.Description);
        Assert.Equal("New theme",edited.Theme);
        Assert.Equal("New narrative",edited.Narrative);
    }
    [Fact]
    public void ProjectCannotEditOrRemoveAnotherProjectsMission()
    {
        var store=new MissionsStore(Db);
        var mission=new Mission{MissionName="Original"};
        store.Create("a",mission);
        mission.MissionName="Wrong project";
        Assert.Throws<InvalidOperationException>(()=>store.Update("b",mission));
        Assert.False(store.Remove("b",mission.MissionID));
        Assert.Empty(store.Load("b"));
        Assert.Equal("Original",Assert.Single(store.Load("a")).MissionName);
    }
    [Fact]
    public void RemoveDeletesOnlyTheSelectedMissionAndPersists()
    {
        var store=new MissionsStore(Db);
        var first=new Mission{MissionName="Shared name"};
        var second=new Mission{MissionName="Shared name"};
        store.Create("a",first);store.Create("a",second);
        store.Create("b",new Mission{MissionName="Another project"});
        Assert.NotEqual(first.MissionID,second.MissionID);
        Assert.True(store.Remove("a",first.MissionID));
        Assert.False(store.Remove("a",first.MissionID));
        Assert.Equal(second.MissionID,Assert.Single(new MissionsStore(Db).Load("a")).MissionID);
        Assert.Single(store.Load("b"));
    }
    [Fact]
    public void InvalidInputDoesNotPersistOrChangeExistingMission()
    {
        var store=new MissionsStore(Db);
        Assert.Throws<ArgumentException>(()=>store.Create("a",new Mission{MissionName=" "}));
        Assert.Throws<ArgumentException>(()=>store.Create("",new Mission{MissionName="Name"}));
        var mission=new Mission{MissionName="Valid"};
        store.Create("a",mission);
        mission.MissionName=" ";
        Assert.Throws<ArgumentException>(()=>store.Update("a",mission));
        Assert.Equal("Valid",Assert.Single(store.Load("a")).MissionName);
    }
    [Fact]
    public void EditingADeletedMissionDoesNotRecreateIt()
    {
        var store=new MissionsStore(Db);
        var mission=new Mission{MissionName="Stale"};
        store.Create("a",mission);
        store.Remove("a",mission.MissionID);
        Assert.Throws<InvalidOperationException>(()=>store.Update("a",mission));
        Assert.Empty(store.Load("a"));
    }
    public void Dispose(){if(Directory.Exists(folder))Directory.Delete(folder,true);}
}
