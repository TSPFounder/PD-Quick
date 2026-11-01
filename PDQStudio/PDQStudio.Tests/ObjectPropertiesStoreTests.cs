using CAD;
using Microsoft.Data.Sqlite;
using PDQStudio.Services;
using SE_Library;
namespace PDQStudio.Tests;
public sealed class ObjectPropertiesStoreTests : IDisposable
{
    private readonly string folder=Path.Combine(Path.GetTempPath(),"ObjectProperties-"+Guid.NewGuid());
    private string Db=>Path.Combine(folder,"app.db");
    public void Dispose(){if(Directory.Exists(folder))Directory.Delete(folder,true);}
    [Fact] public void SystemScalarsAndReadOnlyCollectionsRoundTrip()
    {
        var system=new SE_System { Name="System", Version="2", SystemCategoryName="Vehicle", WBS_Level=3, IsPurchasedPart=true };
        var parameter=new CAD_Parameter { Name="Mass", Comments="Saved" };
        system.AddParameter(parameter);system.CurrentParameter=parameter;
        var store=new SystemsLibraryStore(Db);store.SaveNew(system,"p");
        var loaded=Assert.Single(store.Load("p"));
        Assert.Equal("2",loaded.Version);Assert.Equal("Vehicle",loaded.SystemCategoryName);
        Assert.Equal(3,loaded.WBS_Level);Assert.True(loaded.IsPurchasedPart);
        Assert.Equal("Saved",Assert.Single(loaded.Parameters).Comments);
        Assert.Same(loaded.CurrentParameter,loaded.Parameters[0]);
    }
    [Fact] public void MissionGoalsRoundTrip()
    {
        var mission=new Mission{MissionName="Mission"};
        var goal=new MissionGoal {Name="Reach orbit",Outcome="Science"};
        mission.Goals.Add(goal);mission.CurrentGoal=goal;
        var store=new MissionsStore(Db);store.Create("p",mission);
        var loaded=Assert.Single(store.Load("p"));
        Assert.Equal("Science",Assert.Single(loaded.Goals).Outcome);
        Assert.Same(loaded.CurrentGoal,loaded.Goals[0]);
    }
    [Fact] public void RequirementPropertiesAndImmutableIdentitySurviveTitleEdit()
    {
        var mission=new Mission{MissionName="M"};new MissionsStore(Db).Create("p",mission);
        var store=new RequirementsStore(Db);
        var system=new SystemRequirement("SYS-10","Title","Shall achieve X",SE_RequirementType.Performance)
            { Priority=RequirementPriority.Should, Verification=VerificationMethod.Test, UModelDiagramRef="diagram" };
        system.RecordVerification(VerificationResult.Pass,"Verified");
        var id=store.Save("p",mission.MissionID,RequirementKind.SystemRequirement,system.Title,properties:system);
        var loaded=Assert.Single(store.Load("p",mission.MissionID).SystemRequirements);
        Assert.Equal(system.RequirementId,loaded.RequirementId);Assert.Equal(system.CreatedAt,loaded.CreatedAt);
        Assert.Equal(system.UpdatedAt,loaded.UpdatedAt);Assert.Equal(VerificationResult.Pass,loaded.VerificationResultValue);
        Assert.Equal("Verified",loaded.VerificationNotes);Assert.Equal("SYS-10",loaded.RequirementNumber);
        Assert.Equal("Shall achieve X",loaded.Text);
        store.Save("p",mission.MissionID,RequirementKind.SystemRequirement,"Edited",id);
        loaded=Assert.Single(store.Load("p",mission.MissionID).SystemRequirements);
        Assert.Equal("Edited",loaded.Title);Assert.Equal("Shall achieve X",loaded.Text);
        var req=new MissionRequirement("MR-1","Mission title") {Version="v3",Given="G",When="W",Then="T",AdoId="123",RequirementId="domain-id"};
        store.Save("p",mission.MissionID,RequirementKind.MissionRequirement,req.Title!,properties:req);
        var mr=Assert.Single(store.Load("p",mission.MissionID).MissionRequirements);
        Assert.Equal("v3",mr.Version);Assert.Equal("domain-id",mr.RequirementId);Assert.Equal("G",mr.Given);Assert.Equal("123",mr.AdoId);
    }
    [Fact] public void DesignReferencesRoundTrip()
    {
        var model=new CAD_Model{Name="Design"};
        var station=new CAD_Station("s",CAD_Station.StationTypeEnum.Axial,12) { Name="Station" };
        station.MyModel=model;model.MyStations.Add(station);model.CurrentStation=station;
        var store=new DesignsStore(Db);store.Create("p",model);
        var loaded=Assert.Single(store.Load("p")).Model;
        Assert.Equal(12,Assert.Single(loaded.MyStations).AxialLocation);
        Assert.Equal("s",loaded.CurrentStation!.ID);
        loaded.CurrentStation.Location=15; Assert.Equal(15,loaded.CurrentStation.AxialLocation);
        Assert.Same(loaded.CurrentStation,loaded.MyStations[0]);Assert.Same(loaded,loaded.CurrentStation!.MyModel);
    }
    [Fact] public void NewStationEditorObjectsReceiveDistinctStableIds()
    {
        var a=(CAD_Station)CadPropertyEditing.Create(typeof(CAD_Station));
        var b=(CAD_Station)CadPropertyEditing.Create(typeof(CAD_Station));
        Assert.True(Guid.TryParse(a.ID,out _)); Assert.True(Guid.TryParse(b.ID,out _)); Assert.NotEqual(a.ID,b.ID);
    }
    [Fact] public void LegacySchemaUpgradePreservesRowsAndIsRepeatable()
    {
        Directory.CreateDirectory(folder);
        using(var c=new SqliteConnection($"Data Source={Db};Pooling=False")) {
            c.Open();using var cmd=c.CreateCommand();
            cmd.CommandText="CREATE TABLE SE_System(ID TEXT PRIMARY KEY,Name TEXT,Description TEXT,SystemType INTEGER); INSERT INTO SE_System VALUES('old','Legacy','Keep',4);";cmd.ExecuteNonQuery();
        }
        var store=new SystemsLibraryStore(Db);
        Assert.Equal("Keep",Assert.Single(store.Load()).Description);
        Assert.Equal("old",Assert.Single(store.Load()).ID);
        using var connection=new SqliteConnection($"Data Source={Db};Pooling=False");connection.Open();
        using var query=connection.CreateCommand();query.CommandText="SELECT Version,WBS_Level,ParametersJson FROM SE_System";
        using var reader=query.ExecuteReader();Assert.True(reader.Read());
    }
}
