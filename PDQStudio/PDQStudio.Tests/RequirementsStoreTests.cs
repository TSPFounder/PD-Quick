using Microsoft.Data.Sqlite;
using PDQStudio.Services;
using SE_Library;
namespace PDQStudio.Tests;
public sealed class RequirementsStoreTests : IDisposable
{
    private readonly string folder=Path.Combine(Path.GetTempPath(),"Requirements-"+Guid.NewGuid().ToString("N"));
    private string Db=>Path.Combine(folder,"app.db");
    private Mission MakeMission(string projectId) {
        var mission=new Mission{MissionName="Test mission"};
        new MissionsStore(Db).Create(projectId,mission);return mission;
    }
    [Theory]
    [InlineData(RequirementKind.MissionRequirement)]
    [InlineData(RequirementKind.SystemRequirement)]
    public void TypedRequirementsPersistEditAndRemove(RequirementKind kind) {
        var mission=MakeMission("a");var store=new RequirementsStore(Db);
        var id=store.Save("a",mission.MissionID,kind,"  Requirement's title  ");
        var rows=new RequirementsStore(Db).Load("a",mission.MissionID);
        if(kind==RequirementKind.MissionRequirement) {
            var model=Assert.Single(rows.MissionRequirements);Assert.IsType<MissionRequirement>(model);
            Assert.Equal(id,model.ID);Assert.Equal(id,model.RequirementId);
            Assert.Equal("Requirement's title",model.Title);Assert.Empty(rows.SystemRequirements);
        } else {
            var model=Assert.Single(rows.SystemRequirements);Assert.IsType<SystemRequirement>(model);
            Assert.Equal(id,model.RequirementNumber);Assert.Equal("Requirement's title",model.Title);Assert.Empty(rows.MissionRequirements);
        }
        Assert.Equal(id,store.Save("a",mission.MissionID,kind,"Edited title",id));
        rows=store.Load("a",mission.MissionID);
        Assert.Equal("Edited title",kind==RequirementKind.MissionRequirement?rows.MissionRequirements.Single().Title:rows.SystemRequirements.Single().Title);
        Assert.True(store.Remove("a",mission.MissionID,kind,id));Assert.False(store.Remove("a",mission.MissionID,kind,id));
        Assert.Empty(store.Load("a",mission.MissionID).MissionRequirements);Assert.Empty(store.Load("a",mission.MissionID).SystemRequirements);
    }
    [Fact]
    public void MissionProjectAndKindScopePreventCrossEditingAndRemoval() {
        var first=MakeMission("a");var second=MakeMission("a");var foreign=MakeMission("b");var store=new RequirementsStore(Db);
        var id=store.Save("a",first.MissionID,RequirementKind.MissionRequirement,"Original");
        Assert.Throws<InvalidOperationException>(()=>store.Save("b",first.MissionID,RequirementKind.MissionRequirement,"Wrong",id));
        Assert.Throws<InvalidOperationException>(()=>store.Save("a",second.MissionID,RequirementKind.MissionRequirement,"Wrong",id));
        Assert.Throws<InvalidOperationException>(()=>store.Save("a",first.MissionID,RequirementKind.SystemRequirement,"Wrong",id));
        Assert.Throws<InvalidOperationException>(()=>store.Save("a",foreign.MissionID,RequirementKind.SystemRequirement,"Wrong"));
        Assert.False(store.Remove("b",first.MissionID,RequirementKind.MissionRequirement,id));
        Assert.False(store.Remove("a",second.MissionID,RequirementKind.MissionRequirement,id));
        Assert.False(store.Remove("a",first.MissionID,RequirementKind.SystemRequirement,id));
        Assert.Empty(store.Load("b",first.MissionID).MissionRequirements);Assert.Empty(store.Load("a",second.MissionID).MissionRequirements);
        Assert.Equal("Original",Assert.Single(store.Load("a",first.MissionID).MissionRequirements).Title);
    }
    [Fact]
    public void RemovingMissionCascadesBothKindsOnlyForThatMission() {
        var first=MakeMission("a");var second=MakeMission("a");var store=new RequirementsStore(Db);
        store.Save("a",first.MissionID,RequirementKind.MissionRequirement,"Mission requirement");
        store.Save("a",first.MissionID,RequirementKind.SystemRequirement,"System requirement");
        store.Save("a",second.MissionID,RequirementKind.SystemRequirement,"Keep");
        new MissionsStore(Db).Remove("a",first.MissionID);
        Assert.Single(store.Load("a",second.MissionID).SystemRequirements);
        using var connection=new SqliteConnection($"Data Source={Db};Pooling=False");connection.Open();
        using var command=connection.CreateCommand();command.CommandText="SELECT COUNT(*) FROM Requirements";
        Assert.Equal(1L,command.ExecuteScalar());
    }
    [Fact]
    public void InvalidInputsAreRejected() {
        var mission=MakeMission("a");var store=new RequirementsStore(Db);
        Assert.Throws<ArgumentException>(()=>store.Save("a",mission.MissionID,RequirementKind.MissionRequirement," "));
        Assert.Throws<ArgumentException>(()=>store.Save("a",mission.MissionID,(RequirementKind)99,"Invalid"));
        Assert.Throws<ArgumentException>(()=>store.Save("a","",RequirementKind.SystemRequirement,"Missing"));
        Assert.Throws<InvalidOperationException>(()=>store.Save("a","deleted-mission",RequirementKind.SystemRequirement,"Missing"));
        Assert.Empty(store.Load("a",mission.MissionID).MissionRequirements);Assert.Empty(store.Load("a",mission.MissionID).SystemRequirements);
    }
    [Fact]
    public void EditingDeletedRequirementDoesNotRecreateIt() {
        var mission=MakeMission("a");var store=new RequirementsStore(Db);
        var id=store.Save("a",mission.MissionID,RequirementKind.MissionRequirement,"Removed");
        store.Remove("a",mission.MissionID,RequirementKind.MissionRequirement,id);
        Assert.Throws<InvalidOperationException>(()=>store.Save("a",mission.MissionID,RequirementKind.MissionRequirement,"Edit",id));
        Assert.Empty(store.Load("a",mission.MissionID).MissionRequirements);
    }
    public void Dispose(){if(Directory.Exists(folder))Directory.Delete(folder,true);}
}
