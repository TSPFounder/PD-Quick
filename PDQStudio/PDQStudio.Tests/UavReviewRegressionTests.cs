using DWM.Shared.Matlab;
using DWM.Shared.Tooling;
using DWM.Shared.Tooling.Uav;
using SE_Library;
namespace PDQStudio.Tests;
public sealed class UavReviewRegressionTests
{
    [Theory][InlineData(false)][InlineData(true)]
    public void MissionPlannerZeroCoordinatesAndSpeedImport(bool rtl)
    {
        var file=Path.GetTempFileName();
        try {
            // Mission Planner WPL rows: zero takeoff position, and zero RTL/current-position LAND.
            File.WriteAllText(file,"QGC WPL 110\n0\t1\t0\t16\t0\t0\t0\t0\t47\t8\t500\t1\n1\t0\t3\t22\t0\t0\t0\t0\t0\t0\t30\t1\n2\t0\t3\t178\t1.000000\t9.000000\t-1.000000\t0\t0\t0\t0\t1\n3\t0\t3\t16\t0\t3\t0\t0\t47.001\t8.001\t30\t1\n4\t0\t3\t"+(rtl?20:21)+"\t0\t0\t0\t0\t0\t0\t0\t1\n");
            if(rtl)File.WriteAllText(file,File.ReadAllText(file).Replace("4\t0\t3\t20","4\t0\t0\t20"));
            var plan=WaypointsFile.Read(file);
            Assert.Equal(9,plan.SpeedMps);Assert.Equal(plan.HomeLat,plan.Items[0].Lat);
            Assert.Equal(rtl?plan.HomeLat:plan.Items[1].Lat,plan.Items[^1].Lat);
            Assert.Equal(3,plan.Items.Count);
            WaypointsFile.Write(plan,file);var rows=File.ReadAllLines(file);
            Assert.Equal("0.000",rows[2].Split('\t')[5]);Assert.Equal("0.000",rows[^1].Split('\t')[5]);
            Assert.Contains("178",rows[3]);Assert.True(File.Exists(file+".parameters.json"));
        } finally {File.Delete(file);File.Delete(file+".parameters.json");}
    }
    [Theory][InlineData(false)][InlineData(true)]
    public async Task WorkflowUsesOneSessionAndStopsOnTerrainFailure(bool failTerrain)
    {
        var calls=new List<string>();var session=new Session();int starts=0;
        await new UavMissionWorkflow().RunAsync(()=>calls.Add("export"),ct=> {starts++;return Task.FromResult<IMatlabSession>(session);},
            (stage,s,log,ct)=> {Assert.Same(session,s);calls.Add(stage.ToString());if(stage==UavStage.Comparison)Assert.Equal("flight.bin",log);
                return Task.FromResult(new UavMissionStageResult(new ToolRun {Status=failTerrain && stage==UavStage.Terrain?ToolRunStatus.Failed:ToolRunStatus.Succeeded},"{}",false));},
            ct=>{calls.Add("fly");return Task.FromResult(new ToolRun{Status=ToolRunStatus.Succeeded,Outputs=["flight.bin"]});},CancellationToken.None);
        Assert.Equal(1,starts);Assert.True(session.Disposed);
        Assert.Equal(failTerrain?["export","Terrain"]:["export","Terrain","Trajectory","fly","Comparison"],calls);
    }
    [Fact] public async Task WorkflowDisposesSessionOnCancellation()
    {
        var session=new Session();using var cancel=new CancellationTokenSource();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>new UavMissionWorkflow().RunAsync(()=>{},ct=>Task.FromResult<IMatlabSession>(session),
            (stage,s,log,ct)=>{cancel.Cancel();ct.ThrowIfCancellationRequested();return Task.FromResult<UavMissionStageResult>(null!);},ct=>Task.FromResult(new ToolRun()),cancel.Token));
        Assert.True(session.Disposed);
    }
    [Fact] public async Task FinalizationRejectsEmptyLogAndExitedOwner()
    {
        var file=Path.GetTempFileName();try {
            await Assert.ThrowsAsync<TimeoutException>(()=>FlightLogFinalizer.WaitForStableAsync(file,new Owner(true),TimeSpan.FromMilliseconds(300),CancellationToken.None));
            await Assert.ThrowsAsync<IOException>(()=>FlightLogFinalizer.WaitForStableAsync(file,new Owner(false),TimeSpan.FromSeconds(3),CancellationToken.None));
        } finally {File.Delete(file);}
    }
    [Fact] public void DatcomConfigurationBuildsAgainstCurrentCadAndAircraftLibraries()
    {
        var model=new DATCOM.DATCOM_Model {Name="UAV",BasicConfiguration=DATCOM.DATCOM_Model.BasicConfigurationEnum.BodyWing};
        model.AddRequiredBasicConfigurationNamelists();Assert.Contains(model.Namelists,n=>n is DATCOM.DATCOM_FLTCON);Assert.Contains(model.Namelists,n=>n is DATCOM.DATCOM_WGPLNF);
        var file=new DATCOM.DATCOM_File();model.AddModelDataToFile(file);Assert.Same(model,Assert.Single(file.DATCOM_Models));
        Assert.NotNull(model.SpeedRegimes);
    }
    [Theory]
    [InlineData("{\"EvidenceStatus\":\"Evaluated\",\"RouteCompleted\":false,\"MaxCrossTrackErrorM\":0,\"MaxAltitudeErrorM\":0}",FlightEvidenceOutcome.FailedRequirements)]
    [InlineData("{\"EvidenceStatus\":\"Inconclusive\",\"Reason\":\"Missing POS\"}",FlightEvidenceOutcome.Inconclusive)]
    [InlineData("{\"EvidenceStatus\":\"ExecutionError\",\"Reason\":\"MATLAB error\"}",FlightEvidenceOutcome.ExecutionError)]
    [InlineData("{\"EvidenceStatus\":\"Evaluated\",\"RouteCompleted\":true}",FlightEvidenceOutcome.ExecutionError)]
    public void ComparisonDistinguishesIncompleteFlightMissingEvidenceAndErrors(string json,FlightEvidenceOutcome expected)
    {
        var dir=Path.Combine(Path.GetTempPath(),"pdq-outcome-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        try {
            var session=new Session {OnExecute=c=> {if(c.Contains("pdqCompareFlight(")) {File.WriteAllText(Path.Combine(dir,"flight_comparison.csv"),"data");File.WriteAllText(Path.Combine(dir,"flight_comparison_summary.json"),json);}}};
            var result=new UavMissionStageService().Run(new(UavMissionTests.Plan(),MatlabInstallation.ForRelease("R2025b"),dir,"route",dir,UavStage.Comparison,"log.bin"),session);
            Assert.Equal(expected,result.Outcome);Assert.False(result.Run.ProducedUsableOutput);
        } finally {Directory.Delete(dir,true);}
    }
    [Fact] public void LegacyPassIsPreservedAsHistoryButMigratedToInconclusiveInDatabaseAndJson()
    {
        var dir=Path.Combine(Path.GetTempPath(),"pdq-legacy-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);var db=Path.Combine(dir,"app.db");
        try {
            var missions=new PDQStudio.Services.MissionsStore(db);var mission=new Mission{MissionName="Legacy"};missions.Create("project",mission);
            using(var c=new Microsoft.Data.Sqlite.SqliteConnection("Pooling=False;Data Source="+db)) {
                c.Open();using var cmd=c.CreateCommand();cmd.CommandText="CREATE TABLE FlightVerification(VerificationID TEXT PRIMARY KEY,MissionID TEXT,EvidenceKind TEXT,PassedNumericChecks INTEGER,CreatedUtc TEXT,EvidenceJson TEXT); INSERT INTO FlightVerification VALUES('legacy',$mission,'Flown',1,'2026-10-09','{\"PassedNumericChecks\":true}');";
                cmd.Parameters.AddWithValue("$mission",mission.MissionID);cmd.ExecuteNonQuery();
            }
            var store=new PDQStudio.Services.FlightPlanStore(db);Assert.Null(store.Load(mission.MissionID));
            using(var c=new Microsoft.Data.Sqlite.SqliteConnection("Pooling=False;Data Source="+db)) {
                c.Open();using var cmd=c.CreateCommand();cmd.CommandText="SELECT PassedNumericChecks,Outcome FROM FlightVerification";using var reader=cmd.ExecuteReader();Assert.True(reader.Read());Assert.Equal(0,reader.GetInt32(0));Assert.Equal("Inconclusive",reader.GetString(1));
            }
            using var json=System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(store.MissionDirectory(mission.MissionID),"Evidence","legacy.json")));
            Assert.False(json.RootElement.GetProperty("PassedNumericChecks").GetBoolean());Assert.Equal(1,json.RootElement.GetProperty("LegacyPassedNumericChecks").GetInt32());
        } finally {Directory.Delete(dir,true);}
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void TerrainMismatchWarnsAndRequiredVisibilityCanFail(bool requireVisibility)
    {
        var dir=Path.Combine(Path.GetTempPath(),"pdq-los-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        try {
            var plan=UavMissionTests.Plan();plan.DemPath="terrain.tif";plan.RequireLineOfSight=requireVisibility;
            var session=new Session{OnExecute=c=> {if(c.Contains("pdqCheckRoute(")) {
                foreach(var file in new[]{"route_map.png","route_clearance.csv"})File.WriteAllText(Path.Combine(dir,file),"data");
                File.WriteAllText(Path.Combine(dir,"route_summary.json"),"{\"MinClearanceM\":30,\"HomeElevationMismatchM\":20,\"LineOfSight\":[true,false,true]}");
            }}};
            var result=new UavMissionStageService().Run(new(plan,MatlabInstallation.ForRelease("R2025b"),dir,"route",dir,UavStage.Terrain),session);
            Assert.Equal(requireVisibility?FlightEvidenceOutcome.FailedRequirements:FlightEvidenceOutcome.Passed,result.Outcome);
            Assert.Contains(result.Run.Warnings,w=>w.Contains("differs from DEM"));
        } finally {Directory.Delete(dir,true);}
    }
    private sealed class Session : IMatlabSession {public bool Disposed;public bool IsAttachedToExistingInstance=>false;public void Dispose()=>Disposed=true;public Action<string>? OnExecute;public string Execute(string c){OnExecute?.Invoke(c);return "";}public string GetCharArray(string v)=>v=="pdq_release_check"?"2025b":v=="pdq_mapping_available"?"1":"";}
    private sealed class Owner(bool running) : ISitlProcess {public bool IsRunning=>running;public void Stop(){}public void Dispose(){}}
}


