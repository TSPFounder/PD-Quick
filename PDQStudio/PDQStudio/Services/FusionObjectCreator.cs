using System.Text;
using System.Net.Http;
using System.Text.Json;
using CAD;
using CAD.Scripting;
using Mathematics;

namespace PDQStudio.Services;
public sealed class FusionObjectCreator(ICADScriptRunner runner)
{
    public static string? Mapping(Type type) => typeof(CAD_Part).IsAssignableFrom(type)||type==typeof(CAD_Assembly)
        ? "Create a component container (does not generate bodies or child components)."
        : type==typeof(CoordinateSystem)?"Create a component frame at the supplied Cartesian origin and axes."
        : type==typeof(Mathematics.Point)?"Create a point in a new 3D sketch."
        : type==typeof(Vector)?"Create a vector as a line in a new 3D sketch."
        : type==typeof(CAD_Sketch)?"Create an empty sketch on the root XY plane."
        : null;

    public static object Describe(object model)
    {
        var name=model.GetType().GetProperty("Name")?.GetValue(model) as string;
        var origin=new double[]{0,0,0};
        var axes=new[]{new double[]{1,0,0},new double[]{0,1,0},new double[]{0,0,1}};
        var end=new double[]{0,0,0};string kind;
        if(model is CoordinateSystem cs)
        {
            if(cs.MyType!=CoordinateSystem.CoordinateSystemTypeEnum.Cartesian)throw new ArgumentException("Fusion frames require Cartesian coordinates.");
            kind="frame";origin=Point(cs.OriginLocation);
            if(cs.Vectors.Count!=0)
            {
                if(cs.Vectors.Count!=3)throw new ArgumentException("Supply exactly three axis vectors (X, Y, Z), or leave Vectors empty for global axes.");
                axes=cs.Vectors.Select(Components).ToArray();
                for(int i=0;i<3;i++)
                {
                    var length=Math.Sqrt(axes[i].Sum(v=>v*v));if(length<1e-10)throw new ArgumentException("Axes must have nonzero length.");
                    axes[i]=axes[i].Select(v=>v/length).ToArray();
                }
                double Dot(double[] a,double[] b)=>a.Zip(b,(x,y)=>x*y).Sum();
                var cross=new[]{axes[0][1]*axes[1][2]-axes[0][2]*axes[1][1],axes[0][2]*axes[1][0]-axes[0][0]*axes[1][2],axes[0][0]*axes[1][1]-axes[0][1]*axes[1][0]};
                if(Math.Abs(Dot(axes[0],axes[1]))>1e-6||Dot(cross,axes[2])<0.999999)throw new ArgumentException("Use orthogonal right-handed X, Y, Z axes.");
            }
            else if(cs.BaseVector is not null)throw new ArgumentException("A single BaseVector does not define orientation. Supply three axis vectors in Vectors.");
        }
        else if(model is CAD_Part || model is CAD_Assembly)kind="component";
        else if(model is Mathematics.Point point){kind="point";origin=Point(point);name=point.PointID;}
        else if(model is Vector vector)
        {
            kind="vector";origin=Point(vector.StartPoint);var delta=Components(vector);
            if(delta.Sum(v=>v*v)<1e-20)throw new ArgumentException("The vector must have nonzero length.");
            end=origin.Zip(delta,(a,b)=>a+b).ToArray();
        }
        else if(model is CAD_Sketch sketch)
        {
            if(sketch.MySketchPlane is not null || sketch.MyPoints.Count>0||sketch.MySegments.Count>0||sketch.MyProfile.Count>0||sketch.My2DGeometry.Count>0||sketch.MySketchElements.Count>0||sketch.MyConstraints.Count>0||sketch.MyDimensions.Count>0)
                throw new ArgumentException("This mapping supports empty XY sketches only. Populated sketches need geometry-specific creation.");
            kind="sketch";name=sketch.SketchID;
        }
        else throw new NotSupportedException("This object type has no creation mapping yet; it may require geometry or references.");
        return new { kind,name=string.IsNullOrWhiteSpace(name)?model.GetType().Name:name,origin,axes,end };
    }
    private static double[] Point(Mathematics.Point? p)
    {
        if(p is null)return [0,0,0];
        if((int)p.MyType!=0)throw new ArgumentException("Use Cartesian point coordinates for Fusion creation.");
        return Finite([p.X_Value,p.Y_Value,p.Z_Value_Cartesian]);
    }
    private static double[] Components(Vector v){var(x,y,z)=v.ToCartesianComponents();return Finite([x,y,z]);}
    private static double[] Finite(double[] values){if(values.Any(v=>!double.IsFinite(v)))throw new ArgumentException("Coordinates must be finite numbers.");return values;}

    public async Task<string> CreateAsync(string projectId,object model,string operationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);ArgumentException.ThrowIfNullOrWhiteSpace(operationId);
        var payload=Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { projectId,operationId, item=Describe(model) })));
        var script= $$"""
import adsk.core, adsk.fusion, base64, json
r = json.loads(base64.b64decode('{{payload}}').decode('utf-8'))
app = adsk.core.Application.get()
design = adsk.fusion.Design.cast(app.activeProduct)
doc = app.activeDocument
if design is None or doc is None or doc.dataFile is None:
    raise RuntimeError('Open a saved Fusion design in the selected project first.')
if doc.dataFile.parentProject.id != r['projectId']:
    raise RuntimeError('The active design belongs to another Fusion project. Open a design in this project first.')
previous = design.findAttributes('PDQCreate', r['operationId'])
if previous:
    print(json.dumps({'operationId': r['operationId'], 'name': previous[0].value, 'existing': True}))
else:
    p = r['item']
    root = design.rootComponent
    entity = None
    def point(x):
        return adsk.core.Point3D.create(x[0]/10.0, x[1]/10.0, x[2]/10.0)
    try:
        if p['kind'] in ('component', 'frame'):
            matrix = adsk.core.Matrix3D.create()
            axes = [adsk.core.Vector3D.create(*a) for a in p['axes']]
            if not matrix.setWithCoordinateSystem(point(p['origin']), axes[0], axes[1], axes[2]):
                raise RuntimeError('Could not build the coordinate frame.')
            entity = root.occurrences.addNewComponent(matrix)
            entity.component.name = p['name']
            if p['kind'] == 'frame':
                entity.component.isOriginFolderLightBulbOn = True
        else:
            entity = root.sketches.add(root.xYConstructionPlane)
            entity.name = p['name']
            if p['kind'] in ('point','vector'):
                # Fusion sketch entities accept 3D coordinates.
                if p['kind'] == 'point':
                    entity.sketchPoints.add(point(p['origin']))
                else:
                    entity.sketchCurves.sketchLines.addByTwoPoints(point(p['origin']), point(p['end']))
        if entity is None or not entity.isValid:
            raise RuntimeError('Fusion did not create a valid entity.')
        if entity.attributes.add('PDQCreate', r['operationId'], p['name']) is None:
            raise RuntimeError('Could not record creation identity.')
        app.activeViewport.refresh()
        print(json.dumps({'operationId': r['operationId'], 'name': p['name'], 'existing': False}))
    except:
        if entity is not None and entity.isValid:
            entity.deleteMe()
        raise
""";
        ScriptResult result;
        try { result=await runner.ExecuteAsync(new GeneratedPackage { Language=ScriptLanguage.Python,Kind=ScriptKind.Script,Metadata=new ScriptMetadata { Name="PDQCreateObject" },EntryFile="create.py",Files=new Dictionary<string,string>{{"create.py",script}} }); }
        catch(Exception ex) when(ex is HttpRequestException or OperationCanceledException)
        {throw new InvalidOperationException("Fusion did not confirm creation. Check the design before retrying; keep this card open to retain the retry identity. Ensure the DWM Fusion add-in is running.",ex);}
        if(!result.Success)throw new InvalidOperationException(result.Error??"Fusion rejected creation.");
        using var receipt=JsonDocument.Parse(result.Output??"{}");
        if(!receipt.RootElement.TryGetProperty("operationId",out var id)||id.GetString()!=operationId)throw new InvalidOperationException("Fusion returned no matching creation receipt. Check the design before retrying.");
        return (receipt.RootElement.GetProperty("existing").GetBoolean()?"Already created: ":"Created in Fusion: ")+receipt.RootElement.GetProperty("name").GetString()+". Save the design in Fusion to keep the change.";
    }
}
