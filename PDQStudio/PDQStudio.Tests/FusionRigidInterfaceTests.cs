using CAD;
using CAD.Scripting;
using PDQStudio.Services;

public class FusionRigidInterfaceTests
{
    private sealed class Runner : ICADScriptRunner
    {
        public ScriptLanguage Language=>ScriptLanguage.Python;
        public List<GeneratedPackage> Calls=[];
        public Task<ScriptResult> ExecuteAsync(GeneratedPackage package,CancellationToken cancellationToken=default)
        {
            Calls.Add(package);
            return Task.FromResult(new ScriptResult { Success=true,Output=Calls.Count==1?"{\"first\":[1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1],\"second\":[1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1]}":"{\"name\":\"Joint\",\"existing\":false}" });
        }
    }
    private static CAD_Interface Item()
    {
        Mathematics.CoordinateSystem Frame()=>new(){OriginLocation=new Mathematics.Point(0,0,0),Vectors=[Mathematics.Vector.FromCartesian(1,0,0),Mathematics.Vector.FromCartesian(0,1,0),Mathematics.Vector.FromCartesian(0,0,1)]};
        return new CAD_Interface { ID="interface",Name="Joint",BaseDesignId="a",MatingDesignId="b",BaseInterfaceFrame=Frame(),MatingInterfaceFrame=Frame(),PositionToleranceMillimetres=.1,AngleToleranceDegrees=.5,
            AttachmentPairs=[new CAD_InterfaceAttachment{Name="bolt",BasePoint=new Mathematics.Point(0,0,0),MatingPoint=new Mathematics.Point(0,0,0)}] };
    }
    [Fact]
    public async Task RechecksVerifiedTransformsBeforeCreatingJoint()
    {
        var runner=new Runner();var result=await new FusionRigidInterfaceService(runner).CreateAsync("project","document",Item());
        Assert.False(result.Existing);Assert.Equal(2,runner.Calls.Count);
        Assert.Contains("component moved after verification",runner.Calls[1].EntrySource);
        Assert.Contains("setAsRigidJointMotion",runner.Calls[1].EntrySource);
        Assert.Contains("Fusion reverted or changed a component position",runner.Calls[1].EntrySource);
    }
    [Fact]
    public async Task RefusesToJoinWhenNoAttachmentPointsWereChecked()
    {
        var runner=new Runner();var item=Item();item.AttachmentPairs.Clear();
        await Assert.ThrowsAsync<InvalidOperationException>(()=>new FusionRigidInterfaceService(runner).CreateAsync("project","document",item));
        Assert.Single(runner.Calls);
    }
}
