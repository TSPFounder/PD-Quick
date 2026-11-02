using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CAD;
using CAD.Scripting;

namespace PDQStudio.Services;

public sealed record FusionInterfaceSketchResult(string BaseSketch,string MatingSketch,bool Existing);

/// <summary>Creates paired reference sketches on previously created station planes.</summary>
public sealed class FusionInterfaceSketchService(ICADScriptRunner runner)
{
    public async Task<FusionInterfaceSketchResult> CreateAsync(string projectId,string documentId,CAD_Interface item,CancellationToken cancellationToken=default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);ArgumentException.ThrowIfNullOrWhiteSpace(documentId);ArgumentNullException.ThrowIfNull(item);
        ArgumentException.ThrowIfNullOrWhiteSpace(item.ID);ArgumentException.ThrowIfNullOrWhiteSpace(item.Name);
        ArgumentException.ThrowIfNullOrWhiteSpace(item.BaseDesignId);ArgumentException.ThrowIfNullOrWhiteSpace(item.MatingDesignId);
        ArgumentException.ThrowIfNullOrWhiteSpace(item.BaseStationId);ArgumentException.ThrowIfNullOrWhiteSpace(item.MatingStationId);
        if(item.BaseDesignId==item.MatingDesignId)throw new ArgumentException("Choose two different designs.");
        var points=(item.AttachmentPairs??[]).Select(p=>new {p.Name,first=FusionInterfaceVerificationService.ToPoint(p.BasePoint),second=FusionInterfaceVerificationService.ToPoint(p.MatingPoint)}).ToArray();
        if(points.Length==0 || points.Any(p=>string.IsNullOrWhiteSpace(p.Name) || !p.first.IsFinite || !p.second.IsFinite))
            throw new ArgumentException("Define named, finite attachment point pairs first.");
        string Hash(string value)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
        var identity=Hash(item.ID);var firstPlane=Hash(item.BaseDesignId+"\n"+item.BaseStationId);var secondPlane=Hash(item.MatingDesignId+"\n"+item.MatingStationId);
        var definition=JsonSerializer.Serialize(new {item.BaseDesignId,item.MatingDesignId,item.BaseStationId,item.MatingStationId,points});
        var payload=Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new {projectId,documentId,item.Name,item.BaseDesignId,item.MatingDesignId,identity,firstPlane,secondPlane,definition,points})));
        var source=$$"""
import adsk.core, adsk.fusion, base64, json
r=json.loads(base64.b64decode('{{payload}}').decode('utf-8'))
app=adsk.core.Application.get(); doc=app.activeDocument; design=adsk.fusion.Design.cast(app.activeProduct)
if design is None or doc is None or doc.dataFile is None or doc.dataFile.id!=r['documentId'] or doc.dataFile.parentProject.id!=r['projectId']:
    raise RuntimeError('The active Fusion project or document changed.')
root=design.rootComponent
def occurrence(key):
    items=[o for o in root.occurrences if o.isValid and o.attributes.itemByName('PDQDesign',key)]
    if len(items)!=1: raise RuntimeError('Each design must be a unique direct child of the root assembly.')
    return items[0]
def plane(key,owner):
    items=design.findAttributes('PDQStation',key)
    if len(items)!=1: raise RuntimeError('The required station plane was not found uniquely. Create it first.')
    p=adsk.fusion.ConstructionPlane.cast(items[0].parent)
    if not p or not p.isValid or p.component!=owner.component: raise RuntimeError('The station plane belongs to a different component.')
    return p
a=occurrence(r['BaseDesignId']); b=occurrence(r['MatingDesignId'])
pa=plane(r['firstPlane'],a); pb=plane(r['secondPlane'],b)
def prior(suffix):
    entries=design.findAttributes('PDQInterfaceSketch',r['identity']+suffix)
    if len(entries)>1: raise RuntimeError('Duplicate interface reference sketches exist.')
    if entries and (entries[0].value!=r['definition'] or not entries[0].parent.isValid):
        raise RuntimeError('The interface sketch definition changed. Reconcile the existing sketches before retrying.')
    return entries[0].parent if entries else None
sa=prior('A'); sb=prior('B')
if bool(sa)!=bool(sb): raise RuntimeError('Only one interface sketch exists. Resolve the incomplete prior operation before retrying.')
if sa and sb:
    print(json.dumps({'baseSketch':sa.name,'matingSketch':sb.name,'existing':True}))
else:
    made=[]
    try:
        def create(owner,plane,suffix,side):
            sketch=owner.component.sketches.add(plane)
            if not sketch or not sketch.isValid: raise RuntimeError('Fusion could not create the interface sketch.')
            made.append(sketch); sketch.name=r['Name']+' '+side+' references'
            for pair in r['points']:
                p=pair[suffix]
                local=adsk.core.Point3D.create(p['X']/10.0,p['Y']/10.0,p['Z']/10.0)
                pt=sketch.modelToSketchSpace(local)
                if abs(pt.z)>1e-6: raise RuntimeError('An attachment point is not on its selected station plane: '+pair['Name'])
                if not sketch.sketchPoints.add(adsk.core.Point3D.create(pt.x,pt.y,0)): raise RuntimeError('Fusion rejected an attachment point.')
            return sketch
        sa=create(a,pa,'first','base'); sb=create(b,pb,'second','mating')
        if not sa.attributes.add('PDQInterfaceSketch',r['identity']+'A',r['definition']): raise RuntimeError('Could not record base sketch identity.')
        if not sb.attributes.add('PDQInterfaceSketch',r['identity']+'B',r['definition']): raise RuntimeError('Could not record mating sketch identity.')
        print(json.dumps({'baseSketch':sa.name,'matingSketch':sb.name,'existing':False}))
    except:
        for entity in reversed(made):
            if entity and entity.isValid: entity.deleteMe()
        raise
""";
        ScriptResult response;
        try { response=await runner.ExecuteAsync(new GeneratedPackage {Language=ScriptLanguage.Python,Kind=ScriptKind.Script,Metadata=new ScriptMetadata {Name="PDQInterfaceSketches"},EntryFile="sketches.py",Files=new Dictionary<string,string>{{"sketches.py",source}}},cancellationToken); }
        catch(Exception ex) when(ex is System.Net.Http.HttpRequestException or OperationCanceledException)
        { throw new InvalidOperationException("Fusion did not confirm sketch creation. Inspect the assembly before retrying.",ex); }
        if(!response.Success)throw new InvalidOperationException(response.Error??"Fusion rejected interface sketch creation.");
        using var receipt=JsonDocument.Parse(response.Output??"{}");
        if(!receipt.RootElement.TryGetProperty("baseSketch",out var a) || a.ValueKind!=JsonValueKind.String || !receipt.RootElement.TryGetProperty("matingSketch",out var b) || b.ValueKind!=JsonValueKind.String || !receipt.RootElement.TryGetProperty("existing",out var existing) || existing.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new InvalidOperationException("Fusion returned no valid sketch receipt. Inspect the assembly before retrying.");
        return new(a.GetString()!,b.GetString()!,existing.GetBoolean());
    }
}
