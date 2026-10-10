using DWM.Shared.Tooling.Uav;
using DWM.Shared.Matlab;
using Xunit.Abstractions;
namespace PDQStudio.Tests;
public class SitlLiveTests(ITestOutputHelper output)
{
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
            var comparison=new UavMissionStageService().Run(new(plan,selected,matlabCode,waypoints,directory,UavStage.Comparison,run.Outputs.Single()),session);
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
