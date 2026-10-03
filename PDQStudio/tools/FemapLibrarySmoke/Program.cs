// FemapLibrarySmoke -- end-to-end check of FemapModelExchange against the installed tools.
//
//   dotnet run --project PDQStudio/tools/FemapLibrarySmoke/FemapLibrarySmoke.csproj [deck]
//
// Requires FEMAP 10.2 and MYSTRAN, and NO FEMAP ALREADY RUNNING: it launches private FEMAP
// sessions and closes them, and will not attach to (or close) one you have open. Works on a
// copy of the deck in a temporary folder; the original is not touched.
//
//   1. MYSTRAN solves the deck                               -> f1 from the .f06
//   2. FEMAP reads deck + .op2; FEMAP_Library imports it     -> f1 from FEMAP's output sets
//   3. FEMAP writes the imported model as a new deck; MYSTRAN solves that -> f1 again
//
// All three must agree. Step 3 is the path a C#-built or C#-modified model takes to a solver.

using DWM.Shared.Tooling.Fea;
using FEMAP_Library;

const double Tolerance = 1e-3;   // relative
var source = args.Length > 0 ? args[0] : @"C:\DreamWorldMaker\Repos\DWM_Dev\Models\Mystran\wtTowerModal.dat";
var work = Path.Combine(Path.GetTempPath(), "pdq_femap_smoke_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
Directory.CreateDirectory(work);
var deck = Path.Combine(work, Path.GetFileName(source));
File.Copy(source, deck);
Console.WriteLine($"Working in {work}");

int failures = 0;
void Check(bool ok, string what) { Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {what}"); if (!ok) failures++; }
bool Near(double a, double b) => Math.Abs(a - b) <= Tolerance * Math.Max(Math.Abs(a), Math.Abs(b));

// ---- 1. MYSTRAN on the original deck --------------------------------------------------------
var solve = new MystranRunner().Run(deck, "smoke-solve");
Check(solve.Succeeded && solve.Op2Path is not null, $"MYSTRAN solved {Path.GetFileName(deck)} ({solve.Run.Status})");
if (!solve.Succeeded) { Console.WriteLine(solve.Run.FailureMessage); return 1; }
double f1Mystran = solve.Modal!.Modes[0].Hertz;
Console.WriteLine($"      .f06: {solve.Modal.Modes.Count} modes, f1 = {f1Mystran:G6} Hz");

// ---- 2. FEMAP reads deck + results; FEMAP_Library imports the lot ---------------------------
var exchange = new FemapModelExchange(() => FEMAP_Connection.Launch(visible: false), leaveFemapOpen: false);
var loaded = exchange.LoadSolvedDeck(deck, solve.Op2Path, stageId: "smoke-load");
Check(loaded.Succeeded, $"FEMAP loaded deck + results ({loaded.Run.Status})");
if (!loaded.Succeeded) { Console.WriteLine(loaded.Run.FailureMessage); return 1; }
var model = loaded.Model!;
Console.WriteLine($"      {loaded.Transfer}");
foreach (var warning in loaded.Run.Warnings) Console.WriteLine($"      note: {warning}");

var modes = model.MyOutputSets.OrderBy(s => s.FEMAP_ID).ToList();
Check(modes.Count == solve.Modal.Modes.Count, $"Output sets = MYSTRAN modes ({modes.Count} vs {solve.Modal.Modes.Count})");
foreach (var set in modes.Take(3))
    Console.WriteLine($"      output set {set.FEMAP_ID} '{set.Name}': value {set.Value:G6}, {set.MyVectors.Count} vectors");
Check(modes.Count > 0 && Near(modes[0].Value, f1Mystran), $"FEMAP output set 1 value {modes.FirstOrDefault()?.Value:G6} = f1 {f1Mystran:G6}");
var translation = modes.FirstOrDefault()?.FindVector(1);
Check(translation is not null && translation.Values.Count == model.MyNodes.Count(),
      $"Mode 1 total translation read at every node ({translation?.Values.Count} of {model.MyNodes.Count()}), max at node {translation?.MaxAbsID}");
var issues = model.Validate();
Check(issues.All(i => i.Contains("analysis cases") || i.Contains("no constraints")), "Imported model validates: [" + string.Join(" | ", issues) + "]");

// ---- 3. Imported model -> FEMAP -> new deck -> MYSTRAN ------------------------------------
//  The imported results are not part of the model being solved again.
model.MyOutputSets.Clear();
model.CurrentOutputSet = null;
model.MyAnalysisSets.Clear();
var modal = model.AddAnalysisSet("Round trip modes", FEMAP_AnalysisSet.AnalysisTypeEnum.NormalModes,
                                  FEMAP_AnalysisSet.AnalysisProgramEnum.MSC_Nastran);
modal.NumberOfModes = solve.Modal.Modes.Count;
modal.AddCase(model.MyConstraintSets.FirstOrDefault(), null, "Modes");

var roundTrip = Path.Combine(work, "roundtrip.bdf");
var written = exchange.WriteDeck(model, roundTrip, modal.FEMAP_ID, stageId: "smoke-write");
Check(written.Succeeded && File.Exists(roundTrip), $"FEMAP wrote {Path.GetFileName(roundTrip)} ({written.Run.Status})");
if (!written.Succeeded) { Console.WriteLine(written.Run.FailureMessage); return 1; }

var resolve = new MystranRunner().Run(roundTrip, "smoke-resolve");
Check(resolve.Succeeded, $"MYSTRAN solved the FEMAP-written deck ({resolve.Run.Status})");
if (!resolve.Succeeded) { Console.WriteLine(resolve.Run.FailureMessage); return 1; }
double f1RoundTrip = resolve.Modal!.Modes[0].Hertz;
Check(Near(f1RoundTrip, f1Mystran), $"Round-trip f1 {f1RoundTrip:G6} Hz = original {f1Mystran:G6} Hz");
for (int i = 0; i < Math.Min(4, Math.Min(resolve.Modal.Modes.Count, solve.Modal.Modes.Count)); i++)
    Console.WriteLine($"      mode {i + 1}: original {solve.Modal.Modes[i].Hertz,10:G6} Hz   round trip {resolve.Modal.Modes[i].Hertz,10:G6} Hz");

Console.WriteLine(failures == 0 ? "ALL PASSED" : $"{failures} FAILED");
return failures;
