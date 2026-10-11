using System.Globalization;
using DWM.Shared.Matlab;
using DWM.Shared.Tooling;
using DWM.Shared.Tooling.Uav;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Tests;
public sealed class UavMissionTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "pdq-uav-test-" + Guid.NewGuid().ToString("N"));
    public UavMissionTests() => Directory.CreateDirectory(_dir);
    internal static FlightPlan Plan(string id = "mission") => new() { MissionID = id, HomeLat = 47, HomeLon = 8, HomeElevationM = 500,
        Items = [new() { Seq = 1, Command = 22, Lat = 47, Lon = 8, AltM = 30 }, new() { Seq = 2, Lat = 47.001, Lon = 8.001, AltM = 30 }, new() { Seq = 3, Command = 21, Lat = 47.001, Lon = 8.001, AltM = 0 }] };
    internal static FlightPlan QuadPlan(FlightVehicleProfile profile = FlightVehicleProfile.ArduPlaneQuadPlane, string id="mission")
    {
        var p=Plan(id);p.VehicleProfile=profile;p.Items[0].Command=84;p.Items[0].AcceptanceRadiusM=0;p.Items[^1].Command=85;p.Items[^1].AcceptanceRadiusM=0;
        p.Items.Insert(1,new(){Command=3000,TransitionState=4,AltM=0,AcceptanceRadiusM=0});
        for(var i=0;i<p.Items.Count;i++)p.Items[i].Seq=i+1;
        return p;
    }
    [Fact] public void VtolWaypointsPreserveTransitionAndValidateProfile()
    {
        var p=QuadPlan();var file=Path.Combine(_dir,"vtol.waypoints");WaypointsFile.Write(p,file);var loaded=WaypointsFile.Read(file,p.MissionID);
        Assert.Equal(FlightVehicleProfile.ArduPlaneQuadPlane,loaded.VehicleProfile);Assert.Equal(4,loaded.Items[1].TransitionState);
        Assert.Contains("3\t0\t2\t3000\t4\t0.000",File.ReadAllText(file));
        var again=Path.Combine(_dir,"vtol-again.waypoints");WaypointsFile.Write(loaded,again);Assert.Equal(File.ReadAllText(file),File.ReadAllText(again));
        p.VehicleProfile=FlightVehicleProfile.ArduCopter;Assert.Throws<ArgumentException>(p.Validate);
        p=QuadPlan();p.Items[1].TransitionState=1;Assert.Throws<ArgumentException>(p.Validate);
        p=QuadPlan();p.Items[^1].Command=20;Assert.Throws<ArgumentException>(p.Validate);
        p=QuadPlan();p.Items[0].AcceptanceRadiusM=3;Assert.Throws<ArgumentException>(p.Validate);
    }
    [Fact] public void ExistingDatabaseMigratesAndVtolPlanPersistsToTablesAndJson()
    {
        var db=Path.Combine(_dir,"old.db");var missions=new MissionsStore(db);var mission=new Mission{MissionName="VTOL"};missions.Create("p",mission);
        using(var c=new Microsoft.Data.Sqlite.SqliteConnection("Pooling=False;Data Source="+db))
        {
            c.Open();using var cmd=c.CreateCommand();cmd.CommandText="CREATE TABLE FlightPlan (MissionID TEXT PRIMARY KEY, HomeLat REAL, HomeLon REAL, HomeElevationM REAL, CruiseAltM REAL, SpeedMps REAL, TerrainCheckEnabled INTEGER, DemPath TEXT, MinClearanceM REAL, MaxCrossTrackErrorM REAL, MaxAltitudeErrorM REAL); CREATE TABLE FlightPlanItem (MissionID TEXT, Seq INTEGER, Command INTEGER, Lat REAL, Lon REAL, AltM REAL, AcceptanceRadiusM REAL, PRIMARY KEY(MissionID,Seq));";cmd.ExecuteNonQuery();
        }
        var store=new FlightPlanStore(db);store.Save(Plan(mission.MissionID));Assert.Equal(FlightVehicleProfile.ArduCopter,store.Load(mission.MissionID)!.VehicleProfile);
        var plan=QuadPlan(FlightVehicleProfile.ArduPlaneTailsitter,mission.MissionID);plan.ObserverHeightM=4;plan.RequireLineOfSight=true;plan.HomeElevationToleranceM=7;store.Save(plan);
        var loaded=store.Load(mission.MissionID)!;Assert.Equal(4,loaded.ObserverHeightM);Assert.True(loaded.RequireLineOfSight);Assert.Equal(7,loaded.HomeElevationToleranceM);Assert.Equal(plan.VehicleProfile,loaded.VehicleProfile);Assert.Equal(4,loaded.Items[1].TransitionState);
        var json=System.Text.Json.JsonSerializer.Deserialize<FlightPlan>(File.ReadAllText(Path.Combine(store.MissionDirectory(mission.MissionID),"flight-plan.json")))!;
        Assert.Equal(plan.VehicleProfile,json.VehicleProfile);json.Validate();
    }
    [Fact] public void WaypointsRoundTripAndGoldenRowAreInvariant()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            var path = Path.Combine(_dir, "route.waypoints"); WaypointsFile.Write(Plan(), path);
            Assert.Equal("QGC WPL 110", File.ReadLines(path).First());
            Assert.Contains("3\t0\t3\t16\t0\t3.000\t0\t0\t47.0010000\t8.0010000\t30.000\t1", File.ReadAllText(path));
            var loaded = WaypointsFile.Read(path, "mission"); Assert.Equal(500, loaded.HomeElevationM); Assert.Equal(3, loaded.Items.Count); Assert.Equal(47.001, loaded.Items[1].Lat);
            var again = Path.Combine(_dir, "again.waypoints"); WaypointsFile.Write(loaded, again); Assert.Equal(File.ReadAllText(path), File.ReadAllText(again));
        }
        finally { CultureInfo.CurrentCulture = culture; }
    }
    [Fact] public void ValidationRejectsInvalidOrderCoordinatesAndUnsupportedFrames()
    {
        var p = Plan(); p.Items[0].Command = 16; Assert.Throws<ArgumentException>(p.Validate);
        p = Plan(); p.Items[1].Lat = 91; Assert.Throws<ArgumentException>(p.Validate);
        p = Plan(); p.Items[1].AltM = double.NaN; Assert.Throws<ArgumentException>(p.Validate);
        var path = Path.Combine(_dir, "unsupported.waypoints"); WaypointsFile.Write(Plan(), path);
        File.WriteAllText(path, File.ReadAllText(path).Replace("3\t0\t3", "3\t0\t0"));
        Assert.Throws<InvalidDataException>(() => WaypointsFile.Read(path));
    }
    [Fact] public void StoreReplacesOnePlanAndMissionDeletionCascades()
    {
        var db = Path.Combine(_dir, "app.db"); var missions = new MissionsStore(db); var mission = new Mission { MissionName = "Test" }; missions.Create("p", mission);
        var store = new FlightPlanStore(db); var plan = Plan(mission.MissionID); store.Save(plan);
        plan.Items.RemoveAt(1); plan.Items[1].Seq = 2; plan.SpeedMps = 8; store.Save(plan);
        var loaded = store.Load(mission.MissionID)!; Assert.Equal(2, loaded.Items.Count); Assert.Equal(8, loaded.SpeedMps);
        Assert.True(File.Exists(Path.Combine(store.MissionDirectory(mission.MissionID), "flight-plan.json")));
        Assert.Throws<ArgumentException>(() => { var invalid = Plan(mission.MissionID); invalid.SpeedMps = 0; store.Save(invalid); });
        Assert.Equal(8, store.Load(mission.MissionID)!.SpeedMps);
        Assert.Equal(8, Assert.Single(missions.Load("p")).FlightPlan!.SpeedMps);
        missions.Remove("p", mission.MissionID); Assert.Null(store.Load(mission.MissionID));
    }
    [Fact] public void EvidenceLinksOnlyThisMissionsRequirementsAndPersistsJson()
    {
        var db = Path.Combine(_dir,"evidence.db"); var missions=new MissionsStore(db); var mission=new Mission{MissionName="Flight"};var other=new Mission{MissionName="Other"};
        missions.Create("p",mission);missions.Create("p",other);
        var requirements=new RequirementsStore(db);var id=requirements.Save("p",mission.MissionID,RequirementKind.MissionRequirement,"Cross-track <= 5 m");
        var wrong=requirements.Save("p",other.MissionID,RequirementKind.MissionRequirement,"Other requirement");
        var store=new FlightPlanStore(db);var evidence=new FlightVerification{VerificationID=Guid.NewGuid().ToString(),MissionID=mission.MissionID,PlanSnapshot=Plan(mission.MissionID),EvidenceKind="Simulated",Outcome=FlightEvidenceOutcome.Passed,PassedNumericChecks=true};
        Assert.Throws<InvalidOperationException>(()=>store.SaveEvidence(evidence,[wrong]));
        store.SaveEvidence(evidence,[id]);
        Assert.True(File.Exists(Path.Combine(store.MissionDirectory(mission.MissionID),"Evidence",evidence.VerificationID+".json")));
        using var c=new Microsoft.Data.Sqlite.SqliteConnection("Pooling=False;Data Source="+db);c.Open();using var cmd=c.CreateCommand();cmd.CommandText="SELECT count(*) FROM FlightVerificationRequirement";Assert.Equal(1L,cmd.ExecuteScalar());
    }
    [Theory] [InlineData(false, "", true, "disabled")] [InlineData(true, "", true, "DEM")] [InlineData(true, "terrain.tif", false, "licensed")]
    public void OptionalTerrainSkipsAreVisible(bool enabled, string dem, bool mapping, string reason)
    {
        var plan = Plan(); plan.TerrainCheckEnabled = enabled; plan.DemPath = dem;
        var result = new UavMissionStageService().Run(new(plan, MatlabInstallation.ForRelease("R2025b"), _dir, "route", _dir, UavStage.Terrain), new FakeMatlab { Mapping = mapping });
        Assert.True(result.Skipped); Assert.Equal(ToolRunStatus.SucceededWithWarnings, result.Run.Status); Assert.Contains(reason, Assert.Single(result.Run.Warnings));
    }
    [Fact] public void OldReleaseAndMissingOutputsFail()
    {
        var service = new UavMissionStageService(); var plan = Plan();
        var old = service.Run(new(plan, MatlabInstallation.ForRelease("R2011a"), _dir, "route", _dir, UavStage.Trajectory), new FakeMatlab());
        Assert.Equal(ToolRunStatus.Failed, old.Run.Status); Assert.Contains("R2025b", old.Run.FailureMessage);
        var missing = service.Run(new(plan, MatlabInstallation.ForRelease("R2025b"), _dir, "route", _dir, UavStage.Trajectory), new FakeMatlab());
        Assert.Equal(ToolRunStatus.Failed, missing.Run.Status); Assert.Contains("fresh", missing.Run.FailureMessage);
    }
    [Fact] public void MeasuredTerrainFailureIsNotTreatedAsOptionalSkip()
    {
        var p = Plan(); p.DemPath = "terrain.tif";
        var result = new UavMissionStageService().Run(new(p, MatlabInstallation.ForRelease("R2025b"), _dir, "route", _dir, UavStage.Terrain), new FakeMatlab
        {
            ExecuteFunction = () => { foreach (var name in new[] { "route_clearance.csv", "route_map.png" }) File.WriteAllText(Path.Combine(_dir, name), "test"); File.WriteAllText(Path.Combine(_dir, "route_summary.json"), "{\"MinClearanceM\":10}"); }
        });
        Assert.False(result.Skipped); Assert.Equal(ToolRunStatus.Failed, result.Run.Status); Assert.Contains("clearance", result.Run.FailureMessage);
    }
    [Fact] public void QuadPlanePreviewUsesTemporaryGeometryWithoutChangingVtolMission()
    {
        var plan=QuadPlan();var exported=Path.Combine(_dir,"mission.waypoints");WaypointsFile.Write(plan,exported);var original=File.ReadAllText(exported);
        var result=new UavMissionStageService().Run(new(plan,MatlabInstallation.ForRelease("R2025b"),_dir,exported,_dir,UavStage.Trajectory),new FakeMatlab
        {
            ExecuteFunction=()=> { File.WriteAllText(Path.Combine(_dir,"trajectory.csv"),"data");File.WriteAllText(Path.Combine(_dir,"trajectory.png"),"image");File.WriteAllText(Path.Combine(_dir,"trajectory_summary.json"),"{\"FlightTimeSeconds\":60}"); }
        });
        Assert.True(result.Run.ProducedUsableOutput,result.Run.FailureMessage);Assert.Contains(result.Run.Warnings,w=>w.Contains("geometry only"));
        Assert.Equal(original,File.ReadAllText(exported));Assert.Equal(84,plan.Items[0].Command);
        var preview=WaypointsFile.Read(Path.Combine(_dir,"reference-preview.waypoints"));Assert.Equal(3,preview.Items.Count);Assert.Equal(22,preview.Items[0].Command);
    }
    [Fact] public void PipelineHasManualFlightAndRegisteredTools()
    {
        var pipeline = ProjectPipeline.WithUavMission(); Assert.Equal(7, pipeline.Stages.Count);
        Assert.True(pipeline.Stages.Single(s => s.Id == "route").IsOptional);
        Assert.False(pipeline.Stages.Single(s => s.Id == "real-flight").IsAutomatic);
        Assert.Equal(ToolKind.BatchExecutable, new ToolRegistry().Require(ToolRegistry.ArduPilotSitl).Kind);
    }
    [Theory]
    [InlineData(2, 1, true)]
    [InlineData(6, 1, false)]
    [InlineData(2, 6, false)]
    public void FlightComparisonUsesNumericThresholds(double crossTrack, double altitude, bool passed)
    {
        var result=new UavMissionStageService().Run(new(Plan(),MatlabInstallation.ForRelease("R2025b"),_dir,"route",_dir,UavStage.Comparison,"flight.bin"),new FakeMatlab
        {
            ExecuteFunction=()=> {File.WriteAllText(Path.Combine(_dir,"flight_comparison.csv"),"sample");File.WriteAllText(Path.Combine(_dir,"flight_comparison_summary.json"),System.Text.Json.JsonSerializer.Serialize(new {EvidenceStatus="Evaluated",RouteCompleted=true,MaxCrossTrackErrorM=crossTrack,MaxAltitudeErrorM=altitude}));}
        });
        Assert.Equal(passed,result.Run.ProducedUsableOutput);Assert.False(result.Skipped);
    }
    private sealed class FakeMatlab : IMatlabSession
    {
        public bool Mapping = true; public Action? ExecuteFunction;
        public bool IsAttachedToExistingInstance => false;
        public void Dispose() { }
        public string Execute(string command) { if (command.Contains("pdqSimulateMission(") || command.Contains("pdqCheckRoute(") || command.Contains("pdqCompareFlight(")) ExecuteFunction?.Invoke(); return ""; }
        public string GetCharArray(string variableName) => variableName switch { "pdq_release_check" => "2025b", "pdq_mapping_available" => Mapping ? "1" : "0", _ => "" };
    }
    public void Dispose() => Directory.Delete(_dir, true);
}
