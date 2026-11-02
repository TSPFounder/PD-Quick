using CAD;
using CAD.Scripting;
using PDQStudio.Services;

public class FusionInterfaceHoleTests
{
    private sealed class Runner : ICADScriptRunner
    {
        public ScriptLanguage Language=>ScriptLanguage.Python;
        public List<GeneratedPackage> Calls=[];
        public Task<ScriptResult> ExecuteAsync(GeneratedPackage package,CancellationToken ct=default)
        { Calls.Add(package);return Task.FromResult(new ScriptResult { Success=true,Output="{\"baseFeature\":\"A\",\"matingFeature\":\"B\",\"existing\":false}" }); }
    }
    private static CAD_Interface Item()=>new(){ID="id",Name="Interface",BaseDesignId="base",MatingDesignId="mate",BaseStationId="a",MatingStationId="b",BaseHoleDiameterMillimetres=2,BaseHoleDepthMillimetres=4,MatingHoleDiameterMillimetres=3,MatingHoleDepthMillimetres=5,AttachmentPairs=[new CAD_InterfaceAttachment{Name="Bolt",BasePoint=new Mathematics.Point(1,0,0),MatingPoint=new Mathematics.Point(2,0,0)}]};
    [Fact]
    public async Task HoleCreationRequiresExplicitSizeAndChecksFeatureHealth()
    {
        var runner=new Runner();var item=Item();item.BaseHoleDiameterMillimetres=null;
        await Assert.ThrowsAsync<ArgumentException>(()=>new FusionInterfaceHoleService(runner).CreateAsync("project","document",item));
        Assert.Empty(runner.Calls);
        item.BaseHoleDiameterMillimetres=2;
        var result=await new FusionInterfaceHoleService(runner).CreateAsync("project","document",item);
        Assert.False(result.Existing);
        Assert.Contains("participantBodies",runner.Calls[0].EntrySource);
        Assert.Contains("HealthyFeatureHealthState",runner.Calls[0].EntrySource);
        Assert.Contains("isPointOnFace",runner.Calls[0].EntrySource);
        Assert.Contains("retry=bool(priorA)",runner.Calls[0].EntrySource);
    }
}
