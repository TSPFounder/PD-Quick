using System.Text;
using System.Text.Json;
using CAD;
using CAD.Scripting;

namespace PDQStudio.Services;

/// <summary>Aligns a free root-level mating occurrence to the base interface frame.</summary>
public sealed class FusionInterfacePlacementService(ICADScriptRunner runner)
{
    public async Task<InterfaceAlignmentResult> PlaceAsync(string projectId,string documentId,CAD_Interface item,CancellationToken cancellationToken=default)
    {
        var service=new FusionInterfaceVerificationService(runner);
        var inspection=await service.InspectAsync(projectId,documentId,item,cancellationToken);
        var localBase=FusionInterfaceVerificationService.ToFrame(item.BaseInterfaceFrame!);
        var localMate=FusionInterfaceVerificationService.ToFrame(item.MatingInterfaceFrame!);
        var targetBase=FusionInterfaceVerificationService.TransformFrame(inspection.BaseTransform,localBase);
        double[] target=Target(targetBase,localMate);
        var pairs=(item.AttachmentPairs ?? []).Select(p=>new InterfacePointPair(p.Name ?? "",
            FusionInterfaceVerificationService.TransformPoint(inspection.BaseTransform,FusionInterfaceVerificationService.ToPoint(p.BasePoint)),
            FusionInterfaceVerificationService.TransformPoint(target,FusionInterfaceVerificationService.ToPoint(p.MatingPoint)))).ToArray();
        var predicted=InterfaceAlignment.Compare(targetBase,FusionInterfaceVerificationService.TransformFrame(target,localMate),pairs,
            item.PositionToleranceMillimetres!.Value,item.AngleToleranceDegrees!.Value);
        if(!predicted.Passes)throw new InvalidOperationException("The proposed placement does not align all defined attachment points within tolerance. No component was moved.");
        var data=Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new {projectId,documentId,first=item.BaseDesignId,second=item.MatingDesignId,ma=inspection.BaseTransform,mb=inspection.MatingTransform,target})));
        var source=$$"""
import adsk.core, adsk.fusion, base64, json
r=json.loads(base64.b64decode('{{data}}').decode('utf-8'))
app=adsk.core.Application.get(); doc=app.activeDocument; design=adsk.fusion.Design.cast(app.activeProduct)
if design is None or doc is None or doc.dataFile is None or doc.dataFile.id!=r['documentId'] or doc.dataFile.parentProject.id!=r['projectId']:
    raise RuntimeError('The active Fusion project or document changed. No component was moved.')
root=design.rootComponent
def find(key,expected):
    found=[o for o in root.occurrences if o.isValid and o.attributes.itemByName('PDQDesign',key)]
    if len(found)!=1: raise RuntimeError('Each design must be a unique direct child of the root assembly.')
    m=found[0].transform2
    if any(abs(m.getCell(i//4,i%4)-expected[i])>1e-10 for i in range(16)):
        raise RuntimeError('A component moved after the placement was calculated. Retry.')
    return found[0]
base=find(r['first'],r['ma']); mate=find(r['second'],r['mb'])
if mate.isGrounded: raise RuntimeError('The mating component is grounded; unground it before placement.')
for collection in (root.allJoints,root.allAsBuiltJoints):
    for joint in collection:
        if joint.isValid and ((joint.occurrenceOne and joint.occurrenceOne.fullPathName==mate.fullPathName) or (joint.occurrenceTwo and joint.occurrenceTwo.fullPathName==mate.fullPathName)):
            raise RuntimeError('The mating component already has a joint. Resolve it before automatic placement.')
old=mate.transform2.copy()
matrix=adsk.core.Matrix3D.create()
if not matrix.setWithArray(r['target']): raise RuntimeError('Fusion rejected the proposed transform.')
try:
    mate.transform2=matrix
    actual=mate.transform2
    if any(abs(actual.getCell(i//4,i%4)-r['target'][i])>1e-7 for i in range(16)):
        raise RuntimeError('Fusion did not apply the requested placement.')
except:
    try: mate.transform2=old
    except: pass
    raise
print(json.dumps({'placed':True}))
""";
        ScriptResult reply;
        try { reply=await runner.ExecuteAsync(new GeneratedPackage {Language=ScriptLanguage.Python,Kind=ScriptKind.Script,Metadata=new ScriptMetadata {Name="PDQPlaceInterface"},EntryFile="place.py",Files=new Dictionary<string,string>{{"place.py",source}}},cancellationToken); }
        catch(Exception ex) when(ex is System.Net.Http.HttpRequestException or OperationCanceledException)
        { throw new InvalidOperationException("Fusion did not confirm placement. Inspect the assembly before retrying.",ex); }
        if(!reply.Success)throw new InvalidOperationException(reply.Error??"Fusion rejected interface placement.");
        using var json=JsonDocument.Parse(reply.Output??"{}");
        if(!json.RootElement.TryGetProperty("placed",out var placed) || placed.ValueKind!=JsonValueKind.True)
            throw new InvalidOperationException("Fusion returned no placement receipt. Inspect the assembly before retrying.");
        try { return await service.VerifyAsync(projectId,documentId,item,cancellationToken); }
        catch(Exception ex) { throw new InvalidOperationException("Fusion applied the placement, but the follow-up check failed. Inspect the assembly before retrying.",ex); }
    }

    internal static double[] Target(InterfaceFrame world,InterfaceFrame local)
    {
        world.Validate();local.Validate();
        var w=new[]{world.X,world.Y,world.Z};var l=new[]{local.X,local.Y,local.Z};
        double C(InterfaceVector v,int i)=>i==0?v.X:i==1?v.Y:v.Z;
        var m=new double[16];m[15]=1;
        for(int row=0;row<3;row++)for(int col=0;col<3;col++)
            for(int k=0;k<3;k++)m[row*4+col]+=C(w[k],row)*C(l[k],col);
        var rotated=FusionInterfaceVerificationService.TransformVector(m,local.Origin);
        m[3]=(world.Origin.X-rotated.X)/10;m[7]=(world.Origin.Y-rotated.Y)/10;m[11]=(world.Origin.Z-rotated.Z)/10;
        return m;
    }
}
