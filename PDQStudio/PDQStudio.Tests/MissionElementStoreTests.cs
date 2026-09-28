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
    public void RemovingMissionCascadesOnlyItsElementsAndEditingPreservesThem()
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
        Assert.Equal(1L,command.ExecuteScalar());
    }
    public void Dispose(){if(Directory.Exists(folder))Directory.Delete(folder,true);}
}
