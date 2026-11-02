using System.Text;
using System.Text.Json;
using CAD;
using CAD.Scripting;

namespace PDQStudio.Services;

public sealed record FusionInterfaceInspection(InterfaceAlignmentResult Alignment,double[] BaseTransform,double[] MatingTransform);

/// <summary>Measures explicitly defined local interface references in a saved Fusion design.</summary>
public sealed class FusionInterfaceVerificationService(ICADScriptRunner runner)
{
    public async Task<InterfaceAlignmentResult> VerifyAsync(string projectId,string documentId,CAD_Interface item,CancellationToken cancellationToken=default)
        => (await InspectAsync(projectId,documentId,item,cancellationToken)).Alignment;

    public async Task<FusionInterfaceInspection> InspectAsync(string projectId,string documentId,CAD_Interface item,CancellationToken cancellationToken=default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId); ArgumentException.ThrowIfNullOrWhiteSpace(documentId);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentException.ThrowIfNullOrWhiteSpace(item.BaseDesignId); ArgumentException.ThrowIfNullOrWhiteSpace(item.MatingDesignId);
        if(item.BaseDesignId==item.MatingDesignId) throw new ArgumentException("Choose two different design occurrences.");
        if(item.BaseInterfaceFrame is null || item.MatingInterfaceFrame is null || item.PositionToleranceMillimetres is not double position || item.AngleToleranceDegrees is not double angle)
            throw new ArgumentException("Define both local interface frames and the position and angle tolerances.");
        var a=ToFrame(item.BaseInterfaceFrame); var b=ToFrame(item.MatingInterfaceFrame);
        a.Validate(); b.Validate();
        var pairs=(item.AttachmentPairs ?? []).Select(x=>new InterfacePointPair(x.Name ?? "",ToPoint(x.BasePoint),ToPoint(x.MatingPoint))).ToArray();
        // Check input validity before asking Fusion to inspect any objects.
        InterfaceAlignment.Compare(a,b,pairs,position,angle);
        var payload=Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { projectId,documentId,first=item.BaseDesignId,second=item.MatingDesignId })));
        var source=$$"""
import adsk.core, adsk.fusion, base64, json
r=json.loads(base64.b64decode('{{payload}}').decode('utf-8'))
app=adsk.core.Application.get()
doc=app.activeDocument
design=adsk.fusion.Design.cast(app.activeProduct)
if design is None or doc is None or doc.dataFile is None:
    raise RuntimeError('Open the saved Fusion assembly design first.')
if doc.dataFile.id != r['documentId'] or doc.dataFile.parentProject.id != r['projectId']:
    raise RuntimeError('The active Fusion document or project changed. Open the intended design.')
def matrix_for(key):
    matches=[]
    for occurrence in design.rootComponent.allOccurrences:
        native=occurrence.nativeObject or occurrence
        attribute=native.attributes.itemByName('PDQDesign',key)
        if attribute and occurrence.isValid:
            matches.append(occurrence)
    if len(matches)!=1:
        raise RuntimeError('The linked design '+key+' must occur exactly once in the active Fusion assembly.')
    matrix=matches[0].transform2
    return [matrix.getCell(row,column) for row in range(4) for column in range(4)]
print(json.dumps({'first':matrix_for(r['first']),'second':matrix_for(r['second'])}))
""";
        var result=await runner.ExecuteAsync(new GeneratedPackage { Language=ScriptLanguage.Python,Kind=ScriptKind.Script,Metadata=new ScriptMetadata { Name="PDQInspectInterface" },EntryFile="inspect.py",Files=new Dictionary<string,string>{{"inspect.py",source}} },cancellationToken);
        if(!result.Success)throw new InvalidOperationException(result.Error ?? "Fusion could not inspect the interface.");
        using var json=JsonDocument.Parse(result.Output ?? "{}");
        var ma=ReadMatrix(json.RootElement,"first"); var mb=ReadMatrix(json.RootElement,"second");
        var measuredPairs=pairs.Select(p=>new InterfacePointPair(p.Name,TransformPoint(ma,p.First),TransformPoint(mb,p.Second))).ToArray();
        return new(InterfaceAlignment.Compare(TransformFrame(ma,a),TransformFrame(mb,b),measuredPairs,position,angle),ma,mb);
    }

    internal static InterfaceFrame ToFrame(Mathematics.CoordinateSystem cs)
    {
        if(cs.MyType!=Mathematics.CoordinateSystem.CoordinateSystemTypeEnum.Cartesian || cs.Vectors is null || cs.Vectors.Count!=3)
            throw new ArgumentException("Each local frame needs three Cartesian axes.");
        InterfaceVector Axis(Mathematics.Vector v) { var (x,y,z)=v.ToCartesianComponents(); return new(x,y,z); }
        return new(ToPoint(cs.OriginLocation),Axis(cs.Vectors[0]),Axis(cs.Vectors[1]),Axis(cs.Vectors[2]));
    }
    internal static InterfaceVector ToPoint(Mathematics.Point? p)
    {
        if(p is null || p.MyType!=Mathematics.Point.PointTypeEnum.Cartesian)throw new ArgumentException("Supply Cartesian local coordinates in millimetres.");
        return new(p.X_Value,p.Y_Value,p.Z_Value_Cartesian);
    }
    private static double[] ReadMatrix(JsonElement root,string key)
    {
        var values=root.GetProperty(key).EnumerateArray().Select(x=>x.GetDouble()).ToArray();
        if(values.Length!=16 || values.Any(x=>!double.IsFinite(x)))throw new InvalidOperationException("Fusion returned an invalid occurrence transform.");
        return values;
    }
    // Values above are explicitly read row by row; translation entries are in centimetres.
    internal static InterfaceVector TransformVector(double[] m,InterfaceVector v) => new(m[0]*v.X+m[1]*v.Y+m[2]*v.Z,m[4]*v.X+m[5]*v.Y+m[6]*v.Z,m[8]*v.X+m[9]*v.Y+m[10]*v.Z);
    internal static InterfaceVector TransformPoint(double[] m,InterfaceVector p) { var v=TransformVector(m,p); return new(v.X+10*m[3],v.Y+10*m[7],v.Z+10*m[11]); }
    internal static InterfaceFrame TransformFrame(double[] m,InterfaceFrame f) => new(TransformPoint(m,f.Origin),TransformVector(m,f.X),TransformVector(m,f.Y),TransformVector(m,f.Z));
}
