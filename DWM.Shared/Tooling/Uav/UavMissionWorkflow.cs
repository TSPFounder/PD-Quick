using DWM.Shared.Matlab;
namespace DWM.Shared.Tooling.Uav;
/// <summary>Runs the automatic half of the UAV pipeline with one owned MATLAB session.</summary>
public sealed class UavMissionWorkflow
{
    public async Task RunAsync(Action export, Func<CancellationToken,Task<IMatlabSession>> sessionFactory,
        Func<UavStage,IMatlabSession,string?,CancellationToken,Task<UavMissionStageResult>> matlab,
        Func<CancellationToken,Task<ToolRun>> fly, CancellationToken ct)
    {
        export(); IMatlabSession? session=null;ToolRun? flight=null;
        try
        {
            foreach(var stage in ProjectPipeline.WithUavMission().Stages)
            {
                ct.ThrowIfCancellationRequested();
                if(stage.Id=="real-flight")break;
                if(stage.Id=="flight-plan-export")continue;
                if(stage.Id=="sitl-flight") {flight=await fly(ct);if(!flight.ProducedUsableOutput)return;continue;}
                session??=await sessionFactory(ct);
                var kind=stage.Id switch {"route"=>UavStage.Terrain,"trajectory"=>UavStage.Trajectory,_=>UavStage.Comparison};
                var result=await matlab(kind,session,kind==UavStage.Comparison?flight!.Outputs.Single(p=>p.EndsWith(".bin",StringComparison.OrdinalIgnoreCase)):null,ct);
                if(!result.Run.ProducedUsableOutput)return;
            }
        }
        finally {session?.Dispose();}
    }
}
