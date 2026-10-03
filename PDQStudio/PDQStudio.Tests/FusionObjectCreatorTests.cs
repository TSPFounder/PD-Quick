using CAD;
using CAD.Scripting;
using Mathematics;
using PDQStudio.Services;
using System.Text.Json;
namespace PDQStudio.Tests;
public sealed class FusionObjectCreatorTests
{
    private sealed class Runner : ICADScriptRunner
    {
        public ScriptLanguage Language=>ScriptLanguage.Python;
        public GeneratedPackage? Package;
        public ScriptResult Result=new() { Success=true,Output="""{"operationId":"op","name":"Frame","existing":false}""" };
        public Task<ScriptResult> ExecuteAsync(GeneratedPackage package,CancellationToken ct=default){Package=package;return Task.FromResult(Result);}
    }
    [Fact]
    public async Task CreatesEncodedFrameWithProjectGuardAndRetryIdentity()
    {
        var runner=new Runner();
        var result=await new FusionObjectCreator(runner).CreateAsync("project-'Δ",new CoordinateSystem { Name="Frame",OriginLocation=new Point(10,20,30) },"op");
        Assert.Contains("Created in Fusion",result);
        var script=runner.Package!.EntrySource;
        var payload=JsonDocument.Parse(Convert.FromBase64String(script.Split("b64decode('")[1].Split("'")[0]));
        Assert.Equal("project-'Δ",payload.RootElement.GetProperty("projectId").GetString());
        Assert.Equal(10,payload.RootElement.GetProperty("item").GetProperty("origin")[0].GetDouble());
        Assert.Contains("doc.dataFile.parentProject.id",script);Assert.Contains("design.findAttributes",script);
        Assert.Contains("entity.deleteMe()",script);Assert.Contains("/10.0",script);
    }
    [Fact]
    public async Task InvalidFrameDoesNotContactFusion()
    {
        var runner=new Runner();
        await Assert.ThrowsAsync<ArgumentException>(()=>new FusionObjectCreator(runner).CreateAsync("project",new CoordinateSystem { Vectors=new(){Vector.FromCartesian(0,0,0),Vector.FromCartesian(0,1,0),Vector.FromCartesian(0,0,1)} },"op"));
        Assert.Null(runner.Package);
        Assert.Throws<NotSupportedException>(()=>FusionObjectCreator.Describe(new CAD_Drawing()));
    }
    [Fact]
    public async Task FusionErrorAndUnconfirmedSuccessDoNotReportCreation()
    {
        var runner=new Runner { Result=new() { Success=false,Error="Wrong project" } };
        await Assert.ThrowsAsync<InvalidOperationException>(()=>new FusionObjectCreator(runner).CreateAsync("project",new CAD_Assembly(),"op"));
        runner.Result=new() {Success=true,Output="{}"};
        await Assert.ThrowsAsync<InvalidOperationException>(()=>new FusionObjectCreator(runner).CreateAsync("project",new CAD_Assembly(),"op"));
    }
}
