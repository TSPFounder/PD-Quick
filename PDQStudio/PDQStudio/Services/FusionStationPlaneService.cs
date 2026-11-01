using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CAD.Scripting;

namespace PDQStudio.Services;

public enum StationAxis { X, Y, Z }
public sealed record FusionStationPlaneRequest(string ProjectId,string DocumentId,string ParentDesignId,
    string StationId,string Name,StationAxis Axis,double OffsetMillimetres);
public sealed record FusionStationPlaneResult(string Name,string EntityToken,bool Existing);

/// <summary>Creates a station plane within a previously linked Fusion component.</summary>
public sealed class FusionStationPlaneService(ICADScriptRunner runner)
{
    public async Task<FusionStationPlaneResult> CreateAsync(FusionStationPlaneRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.ProjectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.DocumentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.ParentDesignId);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.StationId);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Name);
        if(!Enum.IsDefined(request.Axis) || !double.IsFinite(request.OffsetMillimetres)) throw new ArgumentException("Choose a valid axis and finite station offset.");
        // Attribute names are stable across retries, while values detect conflicting changes.
        var identity=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(request.ParentDesignId+"\n"+request.StationId)));
        var definition=JsonSerializer.Serialize(new { axis=request.Axis.ToString(),offset=request.OffsetMillimetres });
        var payload=Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { request.ProjectId,request.DocumentId,request.ParentDesignId,request.Name,identity,definition,axis=request.Axis.ToString(),offset=request.OffsetMillimetres })));
        var script=$$"""
import adsk.core, adsk.fusion, base64, json
r=json.loads(base64.b64decode('{{payload}}').decode('utf-8'))
app=adsk.core.Application.get()
design=adsk.fusion.Design.cast(app.activeProduct)
doc=app.activeDocument
if design is None or doc is None or doc.dataFile is None:
    raise RuntimeError('Open the saved test design first.')
if doc.dataFile.id != r['DocumentId'] or doc.dataFile.parentProject.id != r['ProjectId']:
    raise RuntimeError('The active Fusion design or project changed. Open the intended design first.')
owners=[]
for a in design.findAttributes('PDQDesign',r['ParentDesignId']):
    occurrence=adsk.fusion.Occurrence.cast(a.parent)
    if occurrence and occurrence.isValid: owners.append(occurrence)
if len(owners)!=1:
    raise RuntimeError('The parent design must be present exactly once in this Fusion design. Add or resolve it first.')
owner=owners[0].component
found=design.findAttributes('PDQStation',r['identity'])
if found:
    if len(found)!=1 or found[0].value!=r['definition'] or not found[0].parent.isValid:
        raise RuntimeError('This station already exists with a different definition. Reconcile it before retrying.')
    plane=found[0].parent
    print(json.dumps({'name':plane.name,'entityToken':plane.entityToken,'existing':True}))
else:
    refs={'X':owner.yZConstructionPlane,'Y':owner.xZConstructionPlane,'Z':owner.xYConstructionPlane}
    inp=owner.constructionPlanes.createInput()
    if not inp.setByOffset(refs[r['axis']],adsk.core.ValueInput.createByReal(r['offset']/10.0)):
        raise RuntimeError('Fusion rejected the station plane definition.')
    plane=None
    try:
        plane=owner.constructionPlanes.add(inp)
        if not plane or not plane.isValid: raise RuntimeError('Fusion did not create a valid station plane.')
        plane.name=r['Name']
        if not plane.attributes.add('PDQStation',r['identity'],r['definition']): raise RuntimeError('Could not record the station identity.')
        print(json.dumps({'name':plane.name,'entityToken':plane.entityToken,'existing':False}))
    except:
        if plane and plane.isValid: plane.deleteMe()
        raise
""";
        ScriptResult result;
        try { result=await runner.ExecuteAsync(new GeneratedPackage { Language=ScriptLanguage.Python,Kind=ScriptKind.Script,Metadata=new ScriptMetadata { Name="PDQStationPlane" },EntryFile="station.py",Files=new Dictionary<string,string>{{"station.py",script}} }); }
        catch(Exception ex) when(ex is HttpRequestException or OperationCanceledException)
        { throw new InvalidOperationException("Fusion did not confirm station creation. Check the active design before retrying.",ex); }
        if(!result.Success) throw new InvalidOperationException(result.Error??"Fusion rejected station creation.");
        using var json=JsonDocument.Parse(result.Output??"{}"); var root=json.RootElement;
        if(!root.TryGetProperty("entityToken",out var token) || token.ValueKind!=JsonValueKind.String || string.IsNullOrWhiteSpace(token.GetString()) ||
           !root.TryGetProperty("name",out var name) || name.ValueKind!=JsonValueKind.String ||
           !root.TryGetProperty("existing",out var existing) || existing.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new InvalidOperationException("Fusion returned no valid station receipt. Check the active design before retrying.");
        return new(name.GetString()!,token.GetString()!,existing.GetBoolean());
    }
}
