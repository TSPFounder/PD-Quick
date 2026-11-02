using CAD;
using CAD.Scripting;
using PDQStudio.Services;

public class FusionInterfaceVerificationTests
{
    private sealed class Fake : ICADScriptRunner
    {
        public ScriptLanguage Language=>ScriptLanguage.Python;
        public GeneratedPackage? Package;
        public Task<ScriptResult> ExecuteAsync(GeneratedPackage package,CancellationToken cancellationToken=default)
        {
            Package=package;
            return Task.FromResult(new ScriptResult {Success=true,Output="{\"first\":[1,0,0,1,0,1,0,0,0,0,1,0,0,0,0,1],\"second\":[1,0,0,2,0,1,0,0,0,0,1,0,0,0,0,1]}"});
        }
    }
    [Fact]
    public async Task AppliesFusionOccurrenceTransformsInCentimetres()
    {
        Mathematics.CoordinateSystem Frame(double x) => new() { OriginLocation=new Mathematics.Point(x,0,0), Vectors=[Mathematics.Vector.FromCartesian(1,0,0),Mathematics.Vector.FromCartesian(0,1,0),Mathematics.Vector.FromCartesian(0,0,1)] };
        var item=new CAD_Interface { BaseDesignId="base",MatingDesignId="tail",BaseInterfaceFrame=Frame(10),MatingInterfaceFrame=Frame(0),PositionToleranceMillimetres=.1,AngleToleranceDegrees=1,
            AttachmentPairs=[new CAD_InterfaceAttachment {Name="bolt",BasePoint=new Mathematics.Point(10,2,0),MatingPoint=new Mathematics.Point(0,2,0)}] };
        var fake=new Fake(); var result=await new FusionInterfaceVerificationService(fake).VerifyAsync("project","document",item);
        Assert.True(result.Passes); Assert.Equal(0,result.OriginGapMillimetres,8);
        Assert.Contains("allOccurrences",fake.Package!.EntrySource);
        Assert.Contains("documentId",fake.Package.EntrySource);
    }
    [Fact]
    public async Task RejectsMissingInputsBeforeCallingFusion()
    {
        var fake=new Fake();
        await Assert.ThrowsAnyAsync<ArgumentException>(()=>new FusionInterfaceVerificationService(fake).VerifyAsync("project","document",new CAD_Interface()));
        Assert.Null(fake.Package);
    }
}
