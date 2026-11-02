using System.Text;
using System.Text.Json;
using CAD;
using CAD.Scripting;

namespace PDQStudio.Services;

public sealed record FusionFaceMeasurement(double MinimumDistanceMillimetres,double? FirstCylinderDiameterMillimetres,double? SecondCylinderDiameterMillimetres);

/// <summary>Measures two explicitly selected Fusion faces; no interference or fit conclusion is inferred.</summary>
public sealed class FusionInterfaceMeasurementService(ICADScriptRunner runner)
{
    public async Task<FusionFaceMeasurement> MeasureSelectedFacesAsync(string projectId,string documentId,CAD_Interface item,CancellationToken cancellationToken=default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);ArgumentException.ThrowIfNullOrWhiteSpace(documentId);ArgumentNullException.ThrowIfNull(item);
        ArgumentException.ThrowIfNullOrWhiteSpace(item.BaseDesignId);ArgumentException.ThrowIfNullOrWhiteSpace(item.MatingDesignId);
        if(item.BaseDesignId==item.MatingDesignId)throw new ArgumentException("Choose two different designs.");
        var payload=Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new {projectId,documentId,first=item.BaseDesignId,second=item.MatingDesignId})));
        var source=$$"""
import adsk.core, adsk.fusion, base64, json
r=json.loads(base64.b64decode('{{payload}}').decode('utf-8'))
app=adsk.core.Application.get(); doc=app.activeDocument; design=adsk.fusion.Design.cast(app.activeProduct)
if design is None or doc is None or doc.dataFile is None or doc.dataFile.id!=r['documentId'] or doc.dataFile.parentProject.id!=r['projectId']:
    raise RuntimeError('The active Fusion project or document changed.')
selections=app.userInterface.activeSelections
if selections.count!=2: raise RuntimeError('Select exactly two faces in Fusion, one on each interface component.')
faces=[]
for i in range(2):
    face=adsk.fusion.BRepFace.cast(selections.item(i).entity)
    if not face or not face.isValid: raise RuntimeError('Both selections must be valid solid-model faces.')
    occurrence=face.assemblyContext
    if not occurrence: raise RuntimeError('Select faces in the assembly context, not in an isolated component.')
    matches=[key for key in (r['first'],r['second']) if occurrence.attributes.itemByName('PDQDesign',key)]
    if len(matches)!=1: raise RuntimeError('Each face must belong to one of the two linked interface components.')
    surface=adsk.core.Cylinder.cast(face.geometry)
    faces.append((matches[0],face,None if surface is None else 20.0*surface.radius))
if faces[0][0]==faces[1][0]: raise RuntimeError('Select one face on each interface component.')
measured=app.measureManager.measureMinimumDistance(faces[0][1],faces[1][1])
if not measured or not measured.isValid: raise RuntimeError('Fusion could not measure the selected faces.')
print(json.dumps({'distance':10.0*measured.value,'diameter1':faces[0][2],'diameter2':faces[1][2]}))
""";
        var reply=await runner.ExecuteAsync(new GeneratedPackage {Language=ScriptLanguage.Python,Kind=ScriptKind.Script,Metadata=new ScriptMetadata{Name="PDQMeasureInterfaceFaces"},EntryFile="measure.py",Files=new Dictionary<string,string>{{"measure.py",source}}},cancellationToken);
        if(!reply.Success)throw new InvalidOperationException(reply.Error??"Fusion could not measure the selected faces.");
        using var json=JsonDocument.Parse(reply.Output??"{}");var root=json.RootElement;
        double Number(string key) { var value=root.GetProperty(key).GetDouble(); if(!double.IsFinite(value) || value<0)throw new InvalidOperationException("Fusion returned an invalid measurement."); return value; }
        double? Optional(string key)=>root.GetProperty(key).ValueKind==JsonValueKind.Null?null:Number(key);
        return new(Number("distance"),Optional("diameter1"),Optional("diameter2"));
    }
}
