using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CAD;
using CAD.Scripting;

namespace PDQStudio.Services;

public sealed record FusionInterfaceHoleResult(string BaseFeature,string MatingFeature,bool Existing);

/// <summary>Creates explicitly sized, blind simple holes from existing interface reference sketches.</summary>
public sealed class FusionInterfaceHoleService(ICADScriptRunner runner)
{
    public async Task<FusionInterfaceHoleResult> CreateAsync(string projectId,string documentId,CAD_Interface item,CancellationToken cancellationToken=default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);ArgumentException.ThrowIfNullOrWhiteSpace(documentId);ArgumentNullException.ThrowIfNull(item);
        ArgumentException.ThrowIfNullOrWhiteSpace(item.ID);ArgumentException.ThrowIfNullOrWhiteSpace(item.Name);
        ArgumentException.ThrowIfNullOrWhiteSpace(item.BaseDesignId);ArgumentException.ThrowIfNullOrWhiteSpace(item.MatingDesignId);
        ArgumentException.ThrowIfNullOrWhiteSpace(item.BaseStationId);ArgumentException.ThrowIfNullOrWhiteSpace(item.MatingStationId);
        if(item.BaseDesignId==item.MatingDesignId)throw new ArgumentException("Choose two different designs.");
        static double Dimension(double? value,string name)=>value is double d && double.IsFinite(d) && d>0?d:throw new ArgumentException($"Enter a positive finite {name} in millimetres.");
        var dimensions=new {baseDiameter=Dimension(item.BaseHoleDiameterMillimetres,"base hole diameter"),baseDepth=Dimension(item.BaseHoleDepthMillimetres,"base hole depth"),mateDiameter=Dimension(item.MatingHoleDiameterMillimetres,"mating hole diameter"),mateDepth=Dimension(item.MatingHoleDepthMillimetres,"mating hole depth")};
        var points=(item.AttachmentPairs??[]).Select(p=>new {p.Name,first=FusionInterfaceVerificationService.ToPoint(p.BasePoint),second=FusionInterfaceVerificationService.ToPoint(p.MatingPoint)}).ToArray();
        if(points.Length==0 || points.Any(p=>string.IsNullOrWhiteSpace(p.Name)||!p.first.IsFinite||!p.second.IsFinite))throw new ArgumentException("Define named, finite attachment points first.");
        var identity=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(item.ID)));
        var sketchDefinition=JsonSerializer.Serialize(new {item.BaseDesignId,item.MatingDesignId,item.BaseStationId,item.MatingStationId,points});
        var request=Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new {projectId,documentId,item.Name,item.BaseDesignId,item.MatingDesignId,identity,sketchDefinition,points,dimensions})));
        var source=$$"""
import adsk.core,adsk.fusion,base64,json
r=json.loads(base64.b64decode('{{request}}').decode('utf-8'))
app=adsk.core.Application.get();doc=app.activeDocument;design=adsk.fusion.Design.cast(app.activeProduct)
if design is None or doc is None or doc.dataFile is None or doc.dataFile.id!=r['documentId'] or doc.dataFile.parentProject.id!=r['projectId']:
    raise RuntimeError('The active Fusion project or document changed.')
root=design.rootComponent
priorA=design.findAttributes('PDQInterfaceHole',r['identity']+'A')
priorB=design.findAttributes('PDQInterfaceHole',r['identity']+'B')
if len(priorA)>1 or len(priorB)>1 or bool(priorA)!=bool(priorB):
    raise RuntimeError('The prior interface hole features are incomplete or duplicated; resolve them before retrying.')
retry=bool(priorA)
selections=app.userInterface.activeSelections
if selections.count!=2: raise RuntimeError('Select exactly one planar face on each interface component in Fusion.')
owners={}
for i in range(2):
    face=adsk.fusion.BRepFace.cast(selections.item(i).entity)
    if not face or not face.isValid or not adsk.core.Plane.cast(face.geometry) or not face.assemblyContext:
        raise RuntimeError('Both selections must be planar faces in assembly context.')
    occ=face.assemblyContext;native=occ.nativeObject or occ
    keys=[k for k in (r['BaseDesignId'],r['MatingDesignId']) if native.attributes.itemByName('PDQDesign',k)]
    if len(keys)!=1 or keys[0] in owners: raise RuntimeError('Select one planar face on each linked design.')
    if root.allOccurrencesByComponent(occ.component).count!=1: raise RuntimeError('A selected component is reused; creating holes would affect other occurrences.')
    local=face.nativeObject or face
    if not local.body.isSolid: raise RuntimeError('Both selected faces must belong to solid bodies.')
    owners[keys[0]]=(occ,local)
def prepare(key,suffix,side):
    entries=design.findAttributes('PDQInterfaceSketch',r['identity']+suffix)
    if len(entries)!=1 or entries[0].value!=r['sketchDefinition'] or not entries[0].parent.isValid:
        raise RuntimeError('The matching interface reference sketch is missing or out of date. Create it first.')
    sk=adsk.fusion.Sketch.cast(entries[0].parent);occ,face=owners[key]
    if not sk or sk.parentComponent!=occ.component: raise RuntimeError('The reference sketch belongs to a different component.')
    collection=adsk.core.ObjectCollection.create()
    for pair in r['points']:
        p=pair[side];local=adsk.core.Point3D.create(p['X']/10,p['Y']/10,p['Z']/10)
        if not retry and not face.isPointOnFace(local): raise RuntimeError('Attachment point is not on the selected face: '+pair['Name'])
        expected=sk.modelToSketchSpace(local)
        found=[point for point in sk.sketchPoints if point.geometry.distanceTo(expected)<1e-7]
        if len(found)!=1: raise RuntimeError('Attachment point is missing or ambiguous in the reference sketch: '+pair['Name'])
        collection.add(found[0])
    return sk,face.body,collection
a=prepare(r['BaseDesignId'],'A','first');b=prepare(r['MatingDesignId'],'B','second')
definition=json.dumps({'sketch':r['sketchDefinition'],'dimensions':r['dimensions'],'bodyA':a[1].entityToken,'bodyB':b[1].entityToken},sort_keys=True)
def prior(suffix):
    entries=design.findAttributes('PDQInterfaceHole',r['identity']+suffix)
    if len(entries)>1: raise RuntimeError('Duplicate hole features exist for this interface.')
    if entries and (entries[0].value!=definition or not entries[0].parent.isValid or entries[0].parent.healthState!=adsk.fusion.FeatureHealthStates.HealthyFeatureHealthState): raise RuntimeError('The hole definition changed or its feature is unhealthy; reconcile existing features first.')
    return entries[0].parent if entries else None
ha=prior('A');hb=prior('B')
if bool(ha)!=bool(hb): raise RuntimeError('Only one prior hole feature exists; resolve it before retrying.')
if ha and hb:
    print(json.dumps({'baseFeature':ha.name,'matingFeature':hb.name,'existing':True}))
else:
    made=[]
    try:
        def create(data,diameter,depth,label):
            sketch,body,points=data
            holes=sketch.parentComponent.features.holeFeatures
            inp=holes.createSimpleInput(adsk.core.ValueInput.createByReal(diameter/10))
            if not inp or not inp.setPositionBySketchPoints(points) or not inp.setDistanceExtent(adsk.core.ValueInput.createByReal(depth/10)):
                raise RuntimeError('Fusion rejected the hole definition.')
            inp.participantBodies=[body]
            hole=holes.add(inp)
            if not hole or not hole.isValid: raise RuntimeError('Fusion did not create a valid hole feature.')
            made.append(hole)
            if hole.healthState!=adsk.fusion.FeatureHealthStates.HealthyFeatureHealthState:
                raise RuntimeError('Fusion reported an unhealthy hole feature: '+hole.errorOrWarningMessage)
            hole.name=r['Name']+' '+label+' holes'
            return hole
        ha=create(a,r['dimensions']['baseDiameter'],r['dimensions']['baseDepth'],'base')
        hb=create(b,r['dimensions']['mateDiameter'],r['dimensions']['mateDepth'],'mating')
        if not ha.attributes.add('PDQInterfaceHole',r['identity']+'A',definition):raise RuntimeError('Could not record base hole identity.')
        if not hb.attributes.add('PDQInterfaceHole',r['identity']+'B',definition):raise RuntimeError('Could not record mating hole identity.')
        print(json.dumps({'baseFeature':ha.name,'matingFeature':hb.name,'existing':False}))
    except:
        for feature in reversed(made):
            if feature and feature.isValid: feature.deleteMe()
        raise
""";
        ScriptResult reply;
        try { reply=await runner.ExecuteAsync(new GeneratedPackage {Language=ScriptLanguage.Python,Kind=ScriptKind.Script,Metadata=new ScriptMetadata{Name="PDQInterfaceHoles"},EntryFile="holes.py",Files=new Dictionary<string,string>{{"holes.py",source}}},cancellationToken); }
        catch(Exception ex) when(ex is System.Net.Http.HttpRequestException or OperationCanceledException)
        {throw new InvalidOperationException("Fusion did not confirm hole creation. Inspect both components before retrying.",ex);}
        if(!reply.Success)throw new InvalidOperationException(reply.Error??"Fusion rejected hole creation.");
        using var receipt=JsonDocument.Parse(reply.Output??"{}");var root=receipt.RootElement;
        if(!root.TryGetProperty("baseFeature",out var first)||first.ValueKind!=JsonValueKind.String||!root.TryGetProperty("matingFeature",out var second)||second.ValueKind!=JsonValueKind.String||!root.TryGetProperty("existing",out var existing)||existing.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new InvalidOperationException("Fusion returned no valid hole receipt. Inspect the components before retrying.");
        return new(first.GetString()!,second.GetString()!,existing.GetBoolean());
    }
}
