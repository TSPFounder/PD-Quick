using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CAD;
using CAD.Scripting;

namespace PDQStudio.Services;

public sealed record FusionRigidInterfaceResult(string Name,bool Existing);

/// <summary>Joins already aligned, verified root occurrences with an as-built rigid joint.</summary>
public sealed class FusionRigidInterfaceService(ICADScriptRunner runner)
{
    public async Task<FusionRigidInterfaceResult> CreateAsync(string projectId,string documentId,CAD_Interface item,CancellationToken cancellationToken=default)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentException.ThrowIfNullOrWhiteSpace(item.ID);
        ArgumentException.ThrowIfNullOrWhiteSpace(item.Name);
        if(item.MyJoint is not null && item.MyJoint.JointType!=CAD_Joint.JointTypeEnum.Rigid)
            throw new ArgumentException("This operation creates rigid joints only.");
        var inspection=await new FusionInterfaceVerificationService(runner).InspectAsync(projectId,documentId,item,cancellationToken);
        if(!inspection.Alignment.Passes)
            throw new InvalidOperationException("The recorded interface references are not all within tolerance. Align the components and verify attachment points first.");
        var identity=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(item.ID)));
        var definition=JsonSerializer.Serialize(new {first=item.BaseDesignId,second=item.MatingDesignId});
        var encoded=Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new {projectId,documentId,first=item.BaseDesignId,second=item.MatingDesignId,name=item.Name,identity,definition,ma=inspection.BaseTransform,mb=inspection.MatingTransform})));
        var script=$$"""
import adsk.core, adsk.fusion, base64, json
r=json.loads(base64.b64decode('{{encoded}}').decode('utf-8'))
app=adsk.core.Application.get(); doc=app.activeDocument
design=adsk.fusion.Design.cast(app.activeProduct)
if design is None or doc is None or doc.dataFile is None or doc.dataFile.id!=r['documentId'] or doc.dataFile.parentProject.id!=r['projectId']:
    raise RuntimeError('The active Fusion project or document changed.')
root=design.rootComponent
def occurrence(key, expected):
    found=[o for o in root.occurrences if o.isValid and o.attributes.itemByName('PDQDesign',key)]
    if len(found)!=1: raise RuntimeError('Each design must be a unique direct child of the root assembly.')
    m=found[0].transform2
    if any(abs(m.getCell(i//4,i%4)-expected[i])>1e-10 for i in range(16)):
        raise RuntimeError('A component moved after verification. Verify again.')
    return found[0]
first=occurrence(r['first'],r['ma']); second=occurrence(r['second'],r['mb'])
found=design.findAttributes('PDQInterfaceJoint',r['identity'])
if found:
    if len(found)!=1 or found[0].value!=r['definition'] or not found[0].parent.isValid:
        raise RuntimeError('An existing interface joint has a conflicting identity. Resolve it before retrying.')
    joint=found[0].parent; existing=True
else:
    joint=None
    try:
        inp=root.asBuiltJoints.createInput(first,second,None)
        if not inp or not inp.setAsRigidJointMotion(): raise RuntimeError('Fusion rejected the rigid joint input.')
        joint=root.asBuiltJoints.add(inp)
        if not joint or not joint.isValid: raise RuntimeError('Fusion did not create a valid rigid joint.')
        for occ,expected in ((first,r['ma']),(second,r['mb'])):
            m=occ.transform2
            if any(abs(m.getCell(i//4,i%4)-expected[i])>1e-7 for i in range(16)):
                raise RuntimeError('Fusion reverted or changed a component position while creating the joint. Capture the intended position in Fusion, verify it again, and retry.')
        joint.name=r['name']
        if not joint.attributes.add('PDQInterfaceJoint',r['identity'],r['definition']): raise RuntimeError('Could not record the interface identity.')
        existing=False
    except:
        if joint and joint.isValid: joint.deleteMe()
        raise
print(json.dumps({'name':joint.name,'existing':existing}))
""";
        ScriptResult response;
        try { response=await runner.ExecuteAsync(new GeneratedPackage {Language=ScriptLanguage.Python,Kind=ScriptKind.Script,Metadata=new ScriptMetadata {Name="PDQRigidInterface"},EntryFile="joint.py",Files=new Dictionary<string,string>{{"joint.py",script}}},cancellationToken); }
        catch(Exception ex) when(ex is System.Net.Http.HttpRequestException or OperationCanceledException)
        { throw new InvalidOperationException("Fusion did not confirm joint creation. Inspect the assembly before retrying.",ex); }
        if(!response.Success)throw new InvalidOperationException(response.Error??"Fusion rejected the rigid joint.");
        using var receipt=JsonDocument.Parse(response.Output??"{}");
        if(!receipt.RootElement.TryGetProperty("name",out var name) || name.ValueKind!=JsonValueKind.String || !receipt.RootElement.TryGetProperty("existing",out var existing) || existing.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new InvalidOperationException("Fusion returned no valid joint receipt. Inspect the assembly before retrying.");
        return new(name.GetString()!,existing.GetBoolean());
    }
}
