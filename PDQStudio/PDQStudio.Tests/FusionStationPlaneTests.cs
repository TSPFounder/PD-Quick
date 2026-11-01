using CAD.Scripting;
using PDQStudio.Services;
using System.Text.Json;

namespace PDQStudio.Tests;
public sealed class FusionStationPlaneTests
{
    private sealed class Runner : ICADScriptRunner
    {
        public ScriptLanguage Language=>ScriptLanguage.Python;
        public GeneratedPackage? Package;
        public ScriptResult Result=new() {Success=true,Output="{\"name\":\"Station 1\",\"entityToken\":\"token\",\"existing\":false}"};
        public Task<ScriptResult> ExecuteAsync(GeneratedPackage package,CancellationToken ct=default){Package=package;return Task.FromResult(Result);}
    }
    [Fact] public async Task CreatesScopedPlaneWithStableIdentityAndUnitConversion()
    {
        var runner=new Runner(); var request=new FusionStationPlaneRequest("project","document","parent","station","Station 1",StationAxis.X,123);
        var result=await new FusionStationPlaneService(runner).CreateAsync(request);
        Assert.Equal("token",result.EntityToken); Assert.False(result.Existing);
        var script=runner.Package!.EntrySource;
        using var payload=JsonDocument.Parse(Convert.FromBase64String(script.Split("b64decode('")[1].Split("'")[0]));
        Assert.Equal("document",payload.RootElement.GetProperty("DocumentId").GetString());
        Assert.Equal("X",payload.RootElement.GetProperty("axis").GetString());
        Assert.Contains("r['offset']/10.0",script); Assert.Contains("PDQStation",script); Assert.Contains("different definition",script);
    }
    [Fact] public async Task RejectsInvalidRequestsAndUnconfirmedResults()
    {
        var runner=new Runner(); var service=new FusionStationPlaneService(runner);
        await Assert.ThrowsAsync<ArgumentException>(()=>service.CreateAsync(new("p","d","parent","s","Station",StationAxis.X,double.NaN)));
        Assert.Null(runner.Package);
        runner.Result=new() {Success=true,Output="{}"};
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.CreateAsync(new("p","d","parent","s","Station",StationAxis.X,0)));
        runner.Result=new() {Success=false,Error="Wrong document"};
        var e=await Assert.ThrowsAsync<InvalidOperationException>(()=>service.CreateAsync(new("p","d","parent","s","Station",StationAxis.X,0)));
        Assert.Contains("Wrong document",e.Message);
    }
}
