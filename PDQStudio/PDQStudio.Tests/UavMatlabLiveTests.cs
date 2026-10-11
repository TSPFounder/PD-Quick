using DWM.Shared.Matlab;
using DWM.Shared.Tooling.Uav;

namespace PDQStudio.Tests;
public sealed class UavMatlabLiveTests
{
    [EnvironmentTheory("PDQ_QUADPLANE_LOG")]
    [InlineData(false)] [InlineData(true)]
    [Trait("Category","LiveMatlab")]
    public void ArchivedVtolLogsExposeOrderedCompletionAndParameterEvidence(bool tailsitter)
    {
        var profile=tailsitter?SE_Library.FlightVehicleProfile.ArduPlaneTailsitter:SE_Library.FlightVehicleProfile.ArduPlaneQuadPlane;
        var plan=new SE_Library.FlightPlan{MissionID="archive",VehicleProfile=profile,HomeLat=47.397742,HomeLon=8.545594,HomeElevationM=500,CruiseAltM=60,SpeedMps=22};
        plan.Items=[new(){Seq=1,Command=84,Lat=plan.HomeLat,Lon=plan.HomeLon,AltM=60,AcceptanceRadiusM=0},
            new(){Seq=2,Command=16,Lat=plan.HomeLat+.003,Lon=plan.HomeLon,AltM=60,AcceptanceRadiusM=30},
            new(){Seq=3,Command=16,Lat=plan.HomeLat+.003,Lon=plan.HomeLon+.003,AltM=60,AcceptanceRadiusM=30},
            new(){Seq=4,Command=85,Lat=plan.HomeLat,Lon=plan.HomeLon,AltM=0,AcceptanceRadiusM=0}];
        var dir=Path.Combine(Path.GetTempPath(),"pdq-vtol-comparison-"+profile+"-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        var selected=MatlabInstallation.ForRelease("R2025b");using var session=new MatlabComSession(allowLaunch:true,progId:selected.ProgId);
        var mission=Path.Combine(dir,"mission.waypoints");WaypointsFile.Write(plan,mission);
        var result=new UavMissionStageService().Run(new(plan,selected,Environment.GetEnvironmentVariable("PDQ_MATLAB_UAV_CODE")!,mission,dir,UavStage.Comparison,
            Environment.GetEnvironmentVariable(tailsitter?"PDQ_TAILSITTER_LOG":"PDQ_QUADPLANE_LOG"),RequireParameterParity:true),session);
        Assert.True(result.Outcome is SE_Library.FlightEvidenceOutcome.Passed or SE_Library.FlightEvidenceOutcome.FailedRequirements,result.Run.FailureMessage);
        using var summary=System.Text.Json.JsonDocument.Parse(result.SummaryJson!);
        Assert.True(summary.RootElement.GetProperty("RouteCompleted").GetBoolean(),result.SummaryJson);
        Assert.Equal("POS.RelHomeAlt",summary.RootElement.GetProperty("AltitudeSource").GetString());
    }
    [EnvironmentTheory("PDQ_MATLAB_UAV_CODE")]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Category", "LiveMatlab")]
    public void TerrainAndTrajectoryUseInstalledR2025bWithFreshOutputs(bool quadPlane)
    {
        var code=Environment.GetEnvironmentVariable("PDQ_MATLAB_UAV_CODE")!;
        var root=Path.Combine(Path.GetTempPath(),"pdq-matlab-uav-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        var plan=quadPlane ? UavMissionTests.QuadPlan() : UavMissionTests.Plan();var selected=MatlabInstallation.ForRelease("R2025b");
        using var session=new MatlabComSession(allowLaunch:true,progId:selected.ProgId);
        try
        {
            plan.DemPath=Path.Combine(root,"terrain.tif");var literal=MatlabStageService.MatlabLiteral(plan.DemPath);
            session.Execute(MatlabStageService.BuildGuardedCommand($"pdq_R=georefcells([46.995 47.005],[7.995 8.005],[100 100]); geotiffwrite({literal},500*ones(100),pdq_R);"));
            Assert.True(string.IsNullOrEmpty(session.GetCharArray(MatlabStageService.ErrorSentinel)),session.GetCharArray(MatlabStageService.ErrorSentinel));
            var file=Path.Combine(root,"mission.waypoints");WaypointsFile.Write(plan,file);
            foreach(var stage in new[]{UavStage.Terrain,UavStage.Trajectory})
            {
                var directory=Path.Combine(root,stage.ToString());Directory.CreateDirectory(directory);
                var result=new UavMissionStageService().Run(new(plan,selected,code,file,directory,stage),session);
                Assert.True(result.Run.ProducedUsableOutput,result.Run.FailureMessage);Assert.False(result.Skipped);Assert.NotNull(result.SummaryJson);
            }
        }
        finally { Directory.Delete(root,true); }
    }
}
