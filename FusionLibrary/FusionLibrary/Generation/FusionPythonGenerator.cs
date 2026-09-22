// FusionPythonGenerator.cs
// The Python track of FusionLibrary's script-generation subsystem.
//
//  - FusionPythonGenerator : ICADScriptGenerator
//      Renders a CadOperationSequence into Fusion 360 Python. ScriptKind.Script
//      produces a single in-memory source suitable for live execution through
//      the DWM add-in's POST /scripts/execute. ScriptKind.AddIn additionally
//      produces the standard Fusion add-in folder contents (<Name>.py +
//      <Name>.manifest) for installation into the AddIns directory.
//
//  - FusionPythonHttpRunner : ICADScriptRunner
//      Executes generated Python through the DWM-Fusion-AddIn local HTTP API.

using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CAD.Scripting;
using Newtonsoft.Json;

namespace Fusion.Scripting
{
    public sealed class FusionPythonGenerator : ICADScriptGenerator
    {
        public ScriptLanguage Language => ScriptLanguage.Python;

        public GeneratedPackage Generate(CadOperationSequence ops, ScriptKind kind, ScriptMetadata meta)
        {
            var body = EmitOperations(ops);
            var files = new Dictionary<string, string>();

            string entry;
            if (kind == ScriptKind.Script)
            {
                entry = $"{meta.Name}.py";
                files[entry] = WrapAsScript(body, meta);
            }
            else
            {
                // Fusion add-in package: folder named <Name> containing
                // <Name>.py and <Name>.manifest. The caller writes the package
                // into .../Autodesk/Autodesk Fusion 360/API/AddIns/.
                entry = $"{meta.Name}/{meta.Name}.py";
                files[entry] = WrapAsAddIn(body, meta);
                files[$"{meta.Name}/{meta.Name}.manifest"] = Manifest(kind, meta);
            }

            return new GeneratedPackage
            {
                Language = Language,
                Kind = kind,
                Metadata = meta,
                EntryFile = entry,
                Files = files
            };
        }

        // -----------------------------------------------------------------
        // Operation emission — one case per IR operation type
        // -----------------------------------------------------------------

        private static string EmitOperations(CadOperationSequence ops)
        {
            var sb = new StringBuilder();
            foreach (var op in ops.Operations)
            {
                if (!string.IsNullOrWhiteSpace(op.Comment))
                    sb.AppendLine($"    # {op.Comment}");

                switch (op)
                {
                    case CreateDocumentOp o:
                        sb.AppendLine("    doc = app.documents.add(adsk.core.DocumentTypes.FusionDesignDocumentType)");
                        if (!string.IsNullOrEmpty(o.Name))
                            sb.AppendLine($"    doc.name = {Py(o.Name)}");
                        sb.AppendLine("    design = adsk.fusion.Design.cast(app.activeProduct)");
                        sb.AppendLine("    root = design.rootComponent");
                        break;

                    case OpenDocumentOp o:
                        sb.AppendLine($"    _import_mgr = app.importManager");
                        sb.AppendLine($"    _opts = _import_mgr.createFusionArchiveImportOptions({Py(o.Path)})");
                        sb.AppendLine($"    doc = _import_mgr.importToNewDocument(_opts)");
                        sb.AppendLine("    design = adsk.fusion.Design.cast(app.activeProduct)");
                        sb.AppendLine("    root = design.rootComponent");
                        break;

                    case SaveDocumentOp o:
                        sb.AppendLine($"    app.activeDocument.save({Py(o.Description ?? "DWM update")})");
                        break;

                    case SetParameterOp o:
                        sb.AppendLine("    design = adsk.fusion.Design.cast(app.activeProduct)");
                        sb.AppendLine($"    _p = design.userParameters.itemByName({Py(o.ParameterName)})");
                        if (o.CreateIfMissing)
                        {
                            sb.AppendLine("    if _p is None:");
                            sb.AppendLine($"        _v = adsk.core.ValueInput.createByString({Py(o.Expression)})");
                            sb.AppendLine($"        _p = design.userParameters.add({Py(o.ParameterName)}, _v, {Py(o.Unit ?? "")}, '')");
                            sb.AppendLine("    else:");
                            sb.AppendLine($"        _p.expression = {Py(o.Expression)}");
                        }
                        else
                        {
                            sb.AppendLine($"    if _p is None: raise RuntimeError('Parameter not found: ' + {Py(o.ParameterName)})");
                            sb.AppendLine($"    _p.expression = {Py(o.Expression)}");
                        }
                        break;

                    case CreateSketchOp o:
                        sb.AppendLine($"    _plane = {PlaneRef(o.Plane)}");
                        sb.AppendLine($"    sketches[{Py(o.SketchId)}] = root.sketches.add(_plane)");
                        break;

                    case SketchRectangleOp o:
                        sb.AppendLine($"    _sk = sketches[{Py(o.SketchId)}]");
                        sb.AppendLine($"    _hw, _hh = {F(o.WidthCm)} / 2.0, {F(o.HeightCm)} / 2.0");
                        sb.AppendLine("    _sk.sketchCurves.sketchLines.addTwoPointRectangle(");
                        sb.AppendLine("        adsk.core.Point3D.create(-_hw, -_hh, 0),");
                        sb.AppendLine("        adsk.core.Point3D.create(_hw, _hh, 0))");
                        break;

                    case SketchCircleOp o:
                        sb.AppendLine($"    _sk = sketches[{Py(o.SketchId)}]");
                        sb.AppendLine("    _sk.sketchCurves.sketchCircles.addByCenterRadius(");
                        sb.AppendLine($"        adsk.core.Point3D.create({F(o.CentreXCm)}, {F(o.CentreYCm)}, 0), {F(o.RadiusCm)})");
                        break;

                    case SketchPolylineOp o:
                        EmitPolyline(sb, o);
                        break;

                    case ExtrudeOp o:
                        sb.AppendLine($"    _prof = _dwm_profile(sketches[{Py(o.SketchId)}], {o.ProfileIndex}, {Py(o.SketchId)})");
                        sb.AppendLine("    _ext_in = root.features.extrudeFeatures.createInput(");
                        sb.AppendLine("        _prof, adsk.fusion.FeatureOperations.NewBodyFeatureOperation)");
                        sb.AppendLine($"    _dist = adsk.core.ValueInput.createByReal({F(o.DistanceCm)})");
                        sb.AppendLine(o.Symmetric
                            ? "    _ext_in.setSymmetricExtent(_dist, True)"
                            : "    _ext_in.setDistanceExtent(False, _dist)");
                        sb.AppendLine("    root.features.extrudeFeatures.add(_ext_in)");
                        break;

                    case RevolveOp o:
                        sb.AppendLine($"    _prof = _dwm_profile(sketches[{Py(o.SketchId)}], {o.ProfileIndex}, {Py(o.SketchId)})");
                        sb.AppendLine($"    _axis = {AxisRef(o.Axis)}");
                        sb.AppendLine("    _rev_in = root.features.revolveFeatures.createInput(");
                        sb.AppendLine("        _prof, _axis, adsk.fusion.FeatureOperations.NewBodyFeatureOperation)");
                        // RADIANS. Fusion's internal angular unit, the same way the internal
                        // length unit is the centimetre -- createByReal does no conversion.
                        sb.AppendLine($"    _ang = adsk.core.ValueInput.createByReal(math.radians({F(o.AngleDeg)}))");
                        sb.AppendLine($"    _rev_in.setAngleExtent({(o.Symmetric ? "True" : "False")}, _ang)");
                        sb.AppendLine("    root.features.revolveFeatures.add(_rev_in)");
                        break;

                    case ExportOp o:
                        sb.AppendLine("    design = adsk.fusion.Design.cast(app.activeProduct)");
                        sb.AppendLine("    _em = design.exportManager");
                        sb.AppendLine(o.Format switch
                        {
                            ExportFormat.Step => $"    _eo = _em.createSTEPExportOptions({Py(o.OutputPath)})",
                            ExportFormat.F3d => $"    _eo = _em.createFusionArchiveExportOptions({Py(o.OutputPath)})",
                            ExportFormat.Obj  => $"    _eo = _em.createOBJExportOptions({Py(o.OutputPath)})",
                            ExportFormat.Stl  => $"    _eo = _em.createSTLExportOptions(root, {Py(o.OutputPath)})",
                            _ => throw new NotSupportedException($"Export format {o.Format}")
                        });
                        sb.AppendLine("    _em.execute(_eo)");
                        sb.AppendLine($"    outputs.append({Py(o.OutputPath)})");
                        break;

                    case RawCodeOp o when o.Language == ScriptLanguage.Python:
                        foreach (var line in o.Source.Replace("\r\n", "\n").Split('\n'))
                            sb.AppendLine("    " + line);
                        break;

                    case RawCodeOp o:
                        throw new InvalidOperationException(
                            $"RawCodeOp targets {o.Language}, but this generator emits Python.");

                    default:
                        throw new NotSupportedException(
                            $"FusionPythonGenerator has no emitter for '{op.Kind}'.");
                }
                sb.AppendLine();
            }
            return sb.ToString();
        }

        /// <summary>
        /// Emits a polyline as a CHAIN, not as independent segments.
        ///
        /// addByTwoPoints called with fresh Point3Ds each time produces lines whose
        /// endpoints merely share coordinates. Fusion does not necessarily merge them into
        /// one loop, and a run that does not close yields NO PROFILE -- so the extrude or
        /// revolve that follows fails several operations later, pointing at the wrong thing.
        /// Passing the previous line's endSketchPoint makes the connection explicit.
        /// </summary>
        private static void EmitPolyline(StringBuilder sb, SketchPolylineOp o)
        {
            var minimum = o.Closed ? 3 : 2;
            if (o.PointsCm.Count < minimum)
                throw new ArgumentException(
                    $"SketchPolylineOp on '{o.SketchId}' has {o.PointsCm.Count} point(s); " +
                    $"{(o.Closed ? "a closed profile" : "an open run")} needs at least {minimum}. " +
                    "Caught here rather than in Fusion, where it surfaces as a missing profile " +
                    "on whatever feature comes next.");

            foreach (var p in o.PointsCm)
                if (p is null || p.Length != 2)
                    throw new ArgumentException(
                        $"SketchPolylineOp on '{o.SketchId}' has a point with " +
                        $"{p?.Length ?? 0} coordinate(s). Points are {{x, y}} in the sketch plane.");

            sb.AppendLine($"    _sk = sketches[{Py(o.SketchId)}]");
            sb.AppendLine("    _lines = _sk.sketchCurves.sketchLines");
            sb.AppendLine("    _pts = [");
            foreach (var p in o.PointsCm)
                sb.AppendLine($"        adsk.core.Point3D.create({F(p[0])}, {F(p[1])}, 0),");
            sb.AppendLine("    ]");
            sb.AppendLine("    _first = _lines.addByTwoPoints(_pts[0], _pts[1])");
            sb.AppendLine("    _prev = _first");
            sb.AppendLine("    for _i in range(2, len(_pts)):");
            sb.AppendLine("        _prev = _lines.addByTwoPoints(_prev.endSketchPoint, _pts[_i])");
            if (o.Closed)
                sb.AppendLine("    _lines.addByTwoPoints(_prev.endSketchPoint, _first.startSketchPoint)");
        }

        // -----------------------------------------------------------------
        // Templates
        // -----------------------------------------------------------------

        /// <summary>
        /// Module-level helpers shared by both wrappers.
        ///
        /// _dwm_profile EXISTS SO A MISSING PROFILE IS NOT A SHRUG. sk.profiles.item(0) on an
        /// empty collection returns None, and the createInput that follows raises somewhere
        /// that says nothing about which sketch failed to close.
        /// </summary>
        private const string Preamble = @"
def _dwm_profile(sk, idx, sketch_id):
    n = sk.profiles.count
    if n == 0:
        raise RuntimeError(
            ""Sketch '"" + sketch_id + ""' has no closed profile. A profile needs a closed ""
            ""loop -- check that the polyline closes and that no segment is duplicated."")
    if idx < 0 or idx >= n:
        raise RuntimeError(
            ""Sketch '"" + sketch_id + ""' has "" + str(n) + "" profile(s); index "" + str(idx) +
            "" does not exist. A sketch has one profile per closed region."")
    return sk.profiles.item(idx)
";

        // BOTH WRAPPERS SEED design AND root FROM THE ACTIVE PRODUCT. Only CreateDocumentOp
        // and OpenDocumentOp used to define them, so any sequence that operated on an already
        // open document -- which is every sequence DWM sends, since nothing outside Fusion can
        // make it open a file -- hit NameError on the first sketch or export.
        private static string WrapAsScript(string body, ScriptMetadata meta) => $@"# {meta.Name} — {meta.Description}
# Generated by DWM FusionLibrary (Python track) v{meta.Version}
import math, adsk.core, adsk.fusion, traceback
{Preamble}

def run(context):
    try:
        app = adsk.core.Application.get()
        design = adsk.fusion.Design.cast(app.activeProduct)
        root = design.rootComponent if design else None
        sketches = {{}}
        outputs = []

{Indent(body, "    ")}
    except:
        # NO ui.messageBox HERE, DELIBERATELY. A script run through the add-in's
        # POST /scripts/execute is executing ON FUSION'S MAIN THREAD, and a modal dialog
        # holds that thread -- the one thread the add-in needs to answer anything. The
        # caller's request times out and every later request queues behind the dialog,
        # which reads as a dead add-in rather than a failed script. Printing puts the
        # traceback in the reply body, where the caller is already looking.
        print('DWM script failed:\n{{}}'.format(traceback.format_exc()))
        raise
";

        private static string WrapAsAddIn(string body, ScriptMetadata meta) => $@"# {meta.Name} — {meta.Description}
# Generated by DWM FusionLibrary (Python track) v{meta.Version}
import math, adsk.core, adsk.fusion, traceback
{Preamble}

_app = None

def _dwm_main():
    app = adsk.core.Application.get()
    design = adsk.fusion.Design.cast(app.activeProduct)
    root = design.rootComponent if design else None
    sketches = {{}}
    outputs = []

{body}

def run(context):
    global _app
    try:
        _app = adsk.core.Application.get()
        _dwm_main()
    except:
        ui = _app.userInterface if _app else None
        if ui:
            ui.messageBox('DWM add-in failed:\n{{}}'.format(traceback.format_exc()))
        raise

def stop(context):
    pass
";

        private static string Manifest(ScriptKind kind, ScriptMetadata meta) =>
            JsonConvert.SerializeObject(new
            {
                autodeskProduct = "Fusion360",
                type = kind == ScriptKind.AddIn ? "addin" : "script",
                author = meta.Author,
                description = new Dictionary<string, string> { [""] = meta.Description },
                supportedOS = "windows|mac",
                editEnabled = true,
                version = meta.Version
            }, Formatting.Indented);

        // -----------------------------------------------------------------
        // Helpers
        // -----------------------------------------------------------------

        /// <summary>
        /// Push every line of an emitted body across by one level.
        ///
        /// EmitOperations writes at ONE indent, which is correct directly under a def and
        /// wrong inside a try. WrapAsAddIn puts the body under `def _dwm_main():` and was
        /// fine; WrapAsScript puts it inside `try:` in `run(context)`, two levels deep, and
        /// produced Python that dedents straight out of the block:
        ///
        ///     SyntaxError: expected 'except' or 'finally' block
        ///
        /// Found 2026-08-06 by the first generated script ever sent to Fusion. Every test of
        /// this generator asserts on SUBSTRINGS of the output, so none of them could see it --
        /// "contains revolveFeatures" is true of source that will not parse.
        /// </summary>
        private static string Indent(string body, string prefix)
        {
            var sb = new StringBuilder();
            foreach (var line in body.Replace("\r\n", "\n").Split('\n'))
                sb.AppendLine(line.Length == 0 ? line : prefix + line);
            return sb.ToString();
        }

        /// <summary>Python string literal with escaping.</summary>
        private static string Py(string s) =>
            "'" + s.Replace("\\", "\\\\").Replace("'", "\\'") + "'";

        /// <summary>Invariant-culture float literal (no locale commas).</summary>
        private static string F(double d) =>
            d.ToString("R", System.Globalization.CultureInfo.InvariantCulture);

        private static string PlaneRef(string plane) => plane.ToUpperInvariant() switch
        {
            "XY" => "root.xYConstructionPlane",
            "XZ" => "root.xZConstructionPlane",
            "YZ" => "root.yZConstructionPlane",
            _ => throw new ArgumentException($"Unknown plane '{plane}'. Use XY, XZ, or YZ.")
        };

        private static string AxisRef(string axis) => axis.ToUpperInvariant() switch
        {
            "X" => "root.xConstructionAxis",
            "Y" => "root.yConstructionAxis",
            "Z" => "root.zConstructionAxis",
            _ => throw new ArgumentException($"Unknown revolve axis '{axis}'. Use X, Y, or Z.")
        };
    }
}
