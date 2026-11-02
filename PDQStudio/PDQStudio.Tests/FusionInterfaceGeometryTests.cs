using CAD;
using CAD.Scripting;
using PDQStudio.Services;

public class FusionInterfaceGeometryTests
{
    private sealed class Runner(string response) : ICADScriptRunner
    {
        public ScriptLanguage Language=>ScriptLanguage.Python;
        public List<GeneratedPackage> Calls=[];
        public Task<ScriptResult> ExecuteAsync(GeneratedPackage package,CancellationToken ct=default){Calls.Add(package);return Task.FromResult(new ScriptResult{Success=true,Output=response});}
    }
    private static CAD_Interface Item()=>new(){ID="id",Name="Interface",BaseDesignId="base",MatingDesignId="mate",BaseStationId="one",MatingStationId="two",AttachmentPairs=[new CAD_InterfaceAttachment{Name="Bolt",BasePoint=new Mathematics.Point(1,0,0),MatingPoint=new Mathematics.Point(2,0,0)}]};
    [Fact]
    public async Task SketchCreationUsesStationIdentityAndRejectsConflictingRetries()
    {
        var runner=new Runner("{\"baseSketch\":\"A\",\"matingSketch\":\"B\",\"existing\":false}");
        var result=await new FusionInterfaceSketchService(runner).CreateAsync("project","document",Item());
        Assert.False(result.Existing);
        Assert.Contains("PDQStation",runner.Calls[0].EntrySource);
        Assert.Contains("definition changed",runner.Calls[0].EntrySource);
        var item=Item();item.AttachmentPairs.Clear();
        await Assert.ThrowsAsync<ArgumentException>(()=>new FusionInterfaceSketchService(runner).CreateAsync("project","document",item));
        Assert.Single(runner.Calls);
    }
    [Fact]
    public async Task FaceMeasurementsPreserveUnknownDiameterAndRequireTwoDifferentComponents()
    {
        var runner=new Runner("{\"distance\":2.5,\"diameter1\":10,\"diameter2\":null,\"interferenceCount\":1,\"interferenceVolume\":3}");
        var result=await new FusionInterfaceMeasurementService(runner).MeasureSelectedFacesAsync("project","document",Item());
        Assert.Equal(2.5,result.MinimumDistanceMillimetres);Assert.Equal(10,result.FirstCylinderDiameterMillimetres);Assert.Null(result.SecondCylinderDiameterMillimetres);
        Assert.Equal(1,result.InterferenceCount);Assert.Equal(3,result.InterferenceVolumeCubicMillimetres);
        Assert.Contains("one face on each",runner.Calls[0].EntrySource);
    }
}
