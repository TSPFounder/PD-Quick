using DWM.Shared.Tooling.Uav;
using DWM.Shared.Matlab;
using Xunit.Abstractions;
using SE_Library;
namespace PDQStudio.Tests;
public class SitlLiveTests(ITestOutputHelper output)
{
    [EnvironmentTheory("PDQ_PLANE_SITL_EXECUTABLE")]
    [InlineData(FlightVehicleProfile.ArduPlaneQuadPlane, "PDQ_QUADPLANE_PARAMETERS")]
    [InlineData(FlightVehicleProfile.ArduPlaneTailsitter, "PDQ_TAILSITTER_PARAMETERS")]
    [Trait("Category", "LiveSitl")]
    public async Task OwnedQuadPlaneVtolMission(FlightVehicleProfile profile, string parameterVariable)
    {
        var plan=new FlightPlan { MissionID="vtol-smoke", VehicleProfile=profile,HomeLat=47.397742,HomeLon=8.545594,HomeElevationM=500,CruiseAltM=60,SpeedMps=22 };
        plan.Items = [new(){Seq=1,Command=84,Lat=plan.HomeLat,Lon=plan.HomeLon,AltM=60,AcceptanceRadiusM=0},
            new(){Seq=2,Command=16,Lat=plan.HomeLat+.003,Lon=plan.HomeLon,AltM=60,AcceptanceRadiusM=30},
            new(){Seq=3,Command=16,Lat=plan.HomeLat+.003,Lon=plan.HomeLon+.003,AltM=60,AcceptanceRadiusM=30},
            new(){Seq=4,Command=85,Lat=plan.HomeLat,Lon=plan.HomeLon,AltM=0,AcceptanceRadiusM=0}];
        var directory=Path.Combine(Path.GetTempPath(),"pdq-plane-smoke-"+profile+"-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
        output.WriteLine(directory);
        var run=await new SitlStageService(progress:text => { output.WriteLine(text);File.AppendAllText(Path.Combine(directory,"progress.log"),text+Environment.NewLine); }).RunAsync(new(plan,Environment.GetEnvironmentVariable("PDQ_PLANE_SITL_EXECUTABLE")!,Environment.GetEnvironmentVariable(parameterVariable)!,directory){FlightTimeout=TimeSpan.FromMinutes(3)});
        output.WriteLine(run.FailureMessage??"Success");Assert.True(run.ProducedUsableOutput,run.FailureMessage);
        var evidence=File.ReadAllText(Path.Combine(directory,"mission-completion.json"));Assert.Contains("VtolStates",evidence);
    }
    [EnvironmentTheory("PDQ_SITL_EXECUTABLE")]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Category", "LiveSitl")]
    public async Task ThreeItemMissionInOwnedLocalSimulator(bool returnHome)
    {
        var executable = Environment.GetEnvironmentVariable("PDQ_SITL_EXECUTABLE");
        Assert.False(string.IsNullOrEmpty(executable));
        var parameters = Environment.GetEnvironmentVariable("PDQ_SITL_PARAMETERS")!;
        var plan = UavMissionTests.Plan();
        plan.HomeLat = 47.397742; plan.HomeLon = 8.545594;
        plan.Items[0].Lat = plan.HomeLat; plan.Items[0].Lon = plan.HomeLon;
        plan.Items[1].Lat = plan.HomeLat + .0002; plan.Items[1].Lon = plan.HomeLon + .0002;
        plan.Items[2].Lat = plan.Items[1].Lat; plan.Items[2].Lon = plan.Items[1].Lon;
        if(returnHome) { plan.Items[2].Command=20;plan.Items[2].Lat=plan.HomeLat;plan.Items[2].Lon=plan.HomeLon; }
        var directory = Path.Combine(Path.GetTempPath(), "pdq-sitl-smoke-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var waypoints=Path.Combine(directory,"mission.waypoints");WaypointsFile.Write(plan,waypoints);
        var run = await new SitlStageService(progress: output.WriteLine).RunAsync(new(plan,executable!,parameters,directory) { FlightTimeout=TimeSpan.FromMinutes(2) });
        output.WriteLine(directory); output.WriteLine(run.FailureMessage ?? "Success");
        Assert.True(run.ProducedUsableOutput, run.FailureMessage);
        var matlabCode=Environment.GetEnvironmentVariable("PDQ_MATLAB_UAV_CODE");
        if(!string.IsNullOrWhiteSpace(matlabCode))
        {
            var selected=MatlabInstallation.ForRelease("R2025b");
            using var session=new MatlabComSession(allowLaunch:true,progId:selected.ProgId);
            var comparison=new UavMissionStageService().Run(new(plan,selected,matlabCode,waypoints,directory,UavStage.Comparison,run.Outputs.Single(),RequireParameterParity:true),session);
            output.WriteLine(comparison.SummaryJson ?? comparison.Run.FailureMessage ?? "No comparison summary");
            Assert.True(comparison.Run.ProducedUsableOutput,comparison.Run.FailureMessage);
        }
    }
}
public sealed class EnvironmentTheoryAttribute : TheoryAttribute
{
    public EnvironmentTheoryAttribute(string variable) { if(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(variable))) Skip="Set " + variable + " to run this live integration test."; }
}
public sealed class EnvironmentFactAttribute : FactAttribute
{
    public EnvironmentFactAttribute(string variable) { if(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(variable))) Skip="Set " + variable + " to run this live integration test."; }
}
