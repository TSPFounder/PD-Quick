using DWM.Shared.Matlab;
using DWM.Shared.Tooling.Uav;

namespace PDQStudio.Tests;
public sealed class UavMatlabLiveTests
{
    [EnvironmentFact("PDQ_MATLAB_UAV_CODE")]
    [Trait("Category", "LiveMatlab")]
    public void TerrainAndTrajectoryUseInstalledR2025bWithFreshOutputs()
    {
        var code=Environment.GetEnvironmentVariable("PDQ_MATLAB_UAV_CODE")!;
        var root=Path.Combine(Path.GetTempPath(),"pdq-matlab-uav-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        var plan=UavMissionTests.Plan();var selected=MatlabInstallation.ForRelease("R2025b");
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
