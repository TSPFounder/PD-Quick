using CAD;
using CAD.Scripting;
using PDQStudio.Services;

public class FusionInterfacePlacementTests
{
    private sealed class Runner : ICADScriptRunner
    {
        public ScriptLanguage Language=>ScriptLanguage.Python;
        public List<GeneratedPackage> Calls=[];
        public Task<ScriptResult> ExecuteAsync(GeneratedPackage package,CancellationToken ct=default)
        {
            Calls.Add(package);
            return Task.FromResult(new ScriptResult {Success=true,Output="{\"first\":[1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1],\"second\":[1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1]}"});
        }
    }
    [Fact]
    public void TargetAlignsTranslatedAndRotatedFrames()
    {
        var world=new InterfaceFrame(new(100,20,0),new(0,1,0),new(-1,0,0),new(0,0,1));
        var local=new InterfaceFrame(new(10,0,0),new(1,0,0),new(0,1,0),new(0,0,1));
        var target=FusionInterfacePlacementService.Target(world,local);
        var placed=FusionInterfaceVerificationService.TransformFrame(target,local);
        Assert.Equal(world.Origin.X,placed.Origin.X,8);Assert.Equal(world.Origin.Y,placed.Origin.Y,8);
        Assert.Equal(world.X,placed.X);Assert.Equal(world.Y,placed.Y);
    }
    [Fact]
    public async Task RefusesToMoveIfPredictedAttachmentsDoNotMatch()
    {
        Mathematics.CoordinateSystem Frame()=>new(){OriginLocation=new Mathematics.Point(0,0,0),Vectors=[Mathematics.Vector.FromCartesian(1,0,0),Mathematics.Vector.FromCartesian(0,1,0),Mathematics.Vector.FromCartesian(0,0,1)]};
        var item=new CAD_Interface {BaseDesignId="a",MatingDesignId="b",BaseInterfaceFrame=Frame(),MatingInterfaceFrame=Frame(),PositionToleranceMillimetres=.1,AngleToleranceDegrees=1,
            AttachmentPairs=[new CAD_InterfaceAttachment{Name="bolt",BasePoint=new Mathematics.Point(0,0,0),MatingPoint=new Mathematics.Point(10,0,0)}]};
        var runner=new Runner();
        await Assert.ThrowsAsync<InvalidOperationException>(()=>new FusionInterfacePlacementService(runner).PlaceAsync("project","document",item));
        Assert.Single(runner.Calls);
    }
}
