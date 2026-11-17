using Microsoft.Data.Sqlite;
using PDQStudio.Services;
using SE_Library;
namespace PDQStudio.Tests;
public sealed class MissionElementStoreTests : IDisposable
{
    private readonly string folder=Path.Combine(Path.GetTempPath(),"MissionElements-"+Guid.NewGuid().ToString("N"));
    private string Db=>Path.Combine(folder,"app.db");
    [Fact]
    public void EveryEnumTypePersistsWithItsMissionAndBackReference()
    {
        var store=new MissionsStore(Db);
        var mission=new Mission{MissionName="Mission"};
        store.Create("a",mission);
        foreach(var type in Enum.GetValues<MissionElement.ElementTypeEnum>()){
            var element=new MissionElement{Name="  "+type+"  ",Description="O'Brien's element",MyType=type};
            store.AddElement("a",mission,element);
            Assert.Same(mission,element.MyMission);
            Assert.Same(element,mission.CurrentElement);
            Assert.False(string.IsNullOrWhiteSpace(element.MissionElementID));
        }
        var loaded=Assert.Single(new MissionsStore(Db).Load("a"));
        Assert.Equal(Enum.GetValues<MissionElement.ElementTypeEnum>().Length,loaded.Elements.Count);
        foreach(var type in Enum.GetValues<MissionElement.ElementTypeEnum>()){
            var element=Assert.Single(loaded.Elements.Where(e=>e.MyType==type));
            Assert.Equal(type.ToString(),element.Name);
            Assert.Equal("O'Brien's element",element.Description);
            Assert.Same(loaded,element.MyMission);
        }
        Assert.Empty(store.Load("b"));
    }
    [Fact]
    public void WrongProjectAndMissingMissionCannotReceiveElements()
    {
        var store=new MissionsStore(Db);
        var mission=new Mission{MissionName="Mission"};
        store.Create("a",mission);
        Assert.Throws<InvalidOperationException>(()=>store.AddElement("b",mission,new MissionElement{Name="Wrong"}));
        store.Remove("a",mission.MissionID);
        Assert.Throws<InvalidOperationException>(()=>store.AddElement("a",mission,new MissionElement{Name="Deleted"}));
        Assert.Empty(mission.Elements);
    }
    [Fact]
    public void InvalidElementsDoNotMutateMissionOrDatabase()
    {
        var store=new MissionsStore(Db);
        var mission=new Mission{MissionName="Mission"};
        store.Create("a",mission);
        Assert.Throws<ArgumentException>(()=>store.AddElement("a",mission,new MissionElement{Name=" "}));
        Assert.Throws<ArgumentException>(()=>store.AddElement("a",mission,new MissionElement{Name="Invalid",MyType=(MissionElement.ElementTypeEnum)999}));
        Assert.Empty(mission.Elements);
        Assert.Empty(store.Load("a").Single().Elements);
    }
    [Fact]
    public void RemovingMissionRetainsItsElementsInTheProjectPool()
    {
        var store=new MissionsStore(Db);
        var first=new Mission{MissionName="First"};
        var second=new Mission{MissionName="Second"};
        store.Create("a",first);store.Create("b",second);
        store.AddElement("a",first,new MissionElement{Name="Element one"});
        store.AddElement("b",second,new MissionElement{Name="Element two"});
        first.MissionName="Edited";
        store.Update("a",first);
        Assert.Single(store.Load("a").Single().Elements);
        store.Remove("a",first.MissionID);
        Assert.Single(store.Load("b").Single().Elements);
        using var connection=new SqliteConnection($"Data Source={Db};Pooling=False");
        connection.Open();
        using var command=connection.CreateCommand();
        command.CommandText="SELECT COUNT(*) FROM MissionElement;";
        Assert.Equal(2L,command.ExecuteScalar());
        Assert.Equal("Element one", Assert.Single(store.LoadProjectElements("a", first.Elements[0].MyType)).Name);
    }
    [Fact]
    public void ProjectPoolCanShareUnlinkAndDeleteElements()
    {
        var store = new MissionsStore(Db);
        var pooled = new MissionElement { Name = "Pooled", MyType = MissionElement.ElementTypeEnum.Stakeholder };
        store.AddElement("project", null, pooled);
        Assert.Empty(store.Load("project"));
        Assert.Equal(pooled.MissionElementID, Assert.Single(store.LoadActorChoices("project")).Id);

        var first = new Mission { MissionName = "First" };
        var second = new Mission { MissionName = "Second" };
        store.Create("project", first);
        store.Create("project", second);
        store.AddExistingElement("project", first, pooled.MissionElementID!);
        store.AddExistingElement("project", second, pooled.MissionElementID!);
        var local = new MissionElement { Name = "Local", MyType = pooled.MyType };
        store.AddElement("project", first, local);
        store.AddExistingElement("project", second, local.MissionElementID!);
        store.UpdateElement("project", local.MissionElementID!, "Revised", "", new Dictionary<string, string>());
        Assert.Equal(2, store.LoadProjectElements("project", pooled.MyType).Count);

        Assert.False(store.RemoveElementFromMission("other", first.MissionID, local.MissionElementID!));
        Assert.True(store.RemoveElementFromMission("project", first.MissionID, local.MissionElementID!));
        var reloaded = new MissionsStore(Db);
        Assert.Equal("Pooled", Assert.Single(reloaded.Load("project").Single(m => m.MissionID == first.MissionID).Elements).Name);
        Assert.Contains(reloaded.Load("project").Single(m => m.MissionID == second.MissionID).Elements, e => e.Name == "Revised");
        reloaded.AddExistingElement("project", first, local.MissionElementID!);
        Assert.False(reloaded.RemoveElementFromProject("other", local.MissionElementID!));
        Assert.True(reloaded.RemoveElementFromProject("project", local.MissionElementID!));
        Assert.Equal(pooled.MissionElementID, Assert.Single(reloaded.LoadActorChoices("project")).Id);
        Assert.All(reloaded.Load("project"), m => Assert.Equal("Pooled", Assert.Single(m.Elements).Name));
    }

    [Fact]
    public void LegacyOwnerIsMigratedToProjectAndUnlinkedOnlyOnce()
    {
        Directory.CreateDirectory(folder);
        using (var connection = new SqliteConnection($"Data Source={Db};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE Missions (
                    MissionID TEXT PRIMARY KEY, ProjectId TEXT NOT NULL, MissionName TEXT NOT NULL,
                    Description TEXT NOT NULL DEFAULT '', Narrative TEXT NOT NULL DEFAULT '', Theme TEXT NOT NULL DEFAULT '');
                CREATE TABLE MissionElement (
                    MissionElementID TEXT PRIMARY KEY, MissionID TEXT NOT NULL REFERENCES Missions(MissionID) ON DELETE CASCADE,
                    Name TEXT NOT NULL, Description TEXT NOT NULL DEFAULT '', MyType INTEGER NOT NULL);
                INSERT INTO Missions(MissionID,ProjectId,MissionName) VALUES('owner','project','Owner'),('shared','project','Shared');
                INSERT INTO MissionElement(MissionElementID,MissionID,Name,MyType) VALUES('legacy','owner','Legacy',0);
                CREATE TABLE MissionElementMembership (
                    MissionID TEXT NOT NULL REFERENCES Missions(MissionID) ON DELETE CASCADE,
                    MissionElementID TEXT NOT NULL REFERENCES MissionElement(MissionElementID) ON DELETE CASCADE,
                    PRIMARY KEY(MissionID,MissionElementID));
                INSERT INTO MissionElementMembership VALUES('shared','legacy');
                """;
            command.ExecuteNonQuery();
        }

        var store = new MissionsStore(Db);
        Assert.All(store.Load("project"), mission => Assert.Equal("legacy", Assert.Single(mission.Elements).MissionElementID));
        Assert.True(store.RemoveElementFromMission("project", "owner", "legacy"));
        Assert.Empty(new MissionsStore(Db).Load("project").Single(m => m.MissionID == "owner").Elements);
        Assert.True(store.Remove("project", "shared"));
        Assert.Equal("legacy", Assert.Single(store.LoadActorChoices("project")).Id);
    }

    public void Dispose(){if(Directory.Exists(folder))Directory.Delete(folder,true);}
}
