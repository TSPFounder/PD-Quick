using System.Globalization;
using System.Text.Json;
using DWM.Shared.Tooling;
using SE_Library;
using DWM.Shared.Tooling.Uav;

namespace DWM.Shared.Matlab;

public enum UavStage { Terrain, Trajectory, Comparison }
public sealed record UavMissionStageRequest(FlightPlan Plan, MatlabInstallation Installation,
    string CodeDirectory, string PlanFile, string OutputDirectory, UavStage Stage, string? FlightLog = null, bool RequireParameterParity = false);
public sealed record UavMissionStageResult(ToolRun Run, string? SummaryJson, bool Skipped)
{ public FlightEvidenceOutcome Outcome { get; init; } = FlightEvidenceOutcome.Inconclusive; }

public sealed class UavMissionStageService
{
    private static readonly object SessionGate = new();
    public UavMissionStageResult Run(UavMissionStageRequest r, IMatlabSession session)
    {
        lock (SessionGate) return RunCore(r, session);
    }
    private UavMissionStageResult RunCore(UavMissionStageRequest r, IMatlabSession session)
    {
        var started = DateTime.UtcNow; var warnings = new List<string>();
        var outcome = FlightEvidenceOutcome.ExecutionError;
        string? failure = null, summary = null; bool skipped = false;
        var prefix = r.Stage switch { UavStage.Terrain => "route", UavStage.Trajectory => "trajectory", _ => "flight_comparison" };
        var outputs = new List<string>();
        void Guard(string command)
        {
            session.Execute(MatlabStageService.BuildGuardedCommand(command));
            var error = session.GetCharArray(MatlabStageService.ErrorSentinel);
            if (!string.IsNullOrWhiteSpace(error)) throw new MatlabStageException(error);
        }
        string L(string text) => MatlabStageService.MatlabLiteral(text);
        try
        {
            r.Plan.Validate();
            if (r.Installation.Release != "R2025b") throw new MatlabStageException("UAV missions require the project's MATLAB R2025b installation. R2011a is unsupported.");
            r.Installation.VerifySession(session);
            if (r.Stage == UavStage.Terrain)
            {
                if (!r.Plan.TerrainCheckEnabled) warnings.Add("Terrain check skipped: disabled for this flight plan.");
                else if (string.IsNullOrWhiteSpace(r.Plan.DemPath)) warnings.Add("Terrain check skipped: no DEM file selected.");
                else
                {
                    Guard("pdq_mapping_available = num2str(~isempty(ver('map')) && license('test','MAP_Toolbox'));");
                    if (session.GetCharArray("pdq_mapping_available").Trim() != "1") warnings.Add("Terrain check skipped: Mapping Toolbox is not installed or licensed.");
                }
                skipped = warnings.Count > 0;
            }
            if (!skipped)
            {
                Directory.CreateDirectory(r.OutputDirectory);
                var requestFile = Path.Combine(r.OutputDirectory, "plan.json");
                var planRequest = JsonSerializer.SerializeToNode(r.Plan)!;
                planRequest["RequireParameterParity"] = r.RequireParameterParity;
                planRequest["ExpectedParameters"] = JsonSerializer.SerializeToNode(WaypointsFile.RequiredParameters(r.Plan));
                File.WriteAllText(requestFile, planRequest.ToJsonString());
                Guard($"addpath({L(r.CodeDirectory)});");
                if (r.Stage != UavStage.Terrain)
                    Guard("assert(~isempty(ver('uav')) && license('test','UAV_Toolbox'),'UAV Toolbox is not installed or licensed.');");
                var function = r.Stage switch { UavStage.Terrain => "pdqCheckRoute", UavStage.Trajectory => "pdqSimulateMission", _ => "pdqCompareFlight" };
                var stagePlanFile = r.PlanFile;
                if (r.Stage == UavStage.Trajectory)
                {
                    // The multirotor parser cannot model fixed-wing turns or transition dynamics.
                    // Translate only a temporary geometry preview; exported and uploaded missions stay VTOL.
                    var preview = JsonSerializer.Deserialize<FlightPlan>(JsonSerializer.Serialize(r.Plan))!;
                    preview.VehicleProfile = FlightVehicleProfile.ArduCopter;
                    preview.Items.RemoveAll(i => i.Command == 3000);
                    for (var i = 0; i < preview.Items.Count; i++)
                    {
                        preview.Items[i].Seq = i + 1;
                        if (preview.Items[i].Command == 84) preview.Items[i].Command = 22;
                        if (preview.Items[i].Command == 85) preview.Items[i].Command = 21;
                    }
                    stagePlanFile = Path.Combine(r.OutputDirectory, "reference-preview.waypoints");
                    WaypointsFile.Write(preview, stagePlanFile, includeSpeed: false);
                    if (r.Plan.IsQuadPlane) warnings.Add("QuadPlane/tailsitter preview shows route geometry only, with VTOL endpoints translated for MATLAB. It excludes airspeed, turn-radius, aerodynamic and transition dynamics; the original VTOL mission is used by SITL.");
                }
                Guard($"{function}({L(stagePlanFile)},{L(requestFile)},{L(r.OutputDirectory)},{L(r.FlightLog ?? "")});");
                outputs.AddRange((r.Stage switch
                {
                    UavStage.Terrain => new[] { "route_clearance.csv", "route_summary.json", "route_map.png" },
                    UavStage.Trajectory => new[] { "trajectory.csv", "trajectory_summary.json", "trajectory.png" },
                    _ => new[] { "flight_comparison.csv", "flight_comparison_summary.json" }
                }).Select(name => Path.Combine(r.OutputDirectory, name)));
                if (ToolRun.FindStaleOrMissing(outputs, started, TimeSpan.Zero).Count > 0 || outputs.Any(p => new FileInfo(p).Length == 0))
                    throw new IOException("MATLAB did not produce fresh, nonempty output files for this run.");
                summary = File.ReadAllText(Path.Combine(r.OutputDirectory, prefix + "_summary.json"));
                using var doc = JsonDocument.Parse(summary);
                if (doc.RootElement.TryGetProperty("Warning", out var warning) && warning.GetString() is { Length: > 0 } text)
                    warnings.Add(text);
                double Metric(string name)
                {
                    var n = doc.RootElement.GetProperty(name).GetDouble();
                    if (!double.IsFinite(n) || n < 0 && name != "MinClearanceM") throw new InvalidDataException("Invalid metric: " + name);
                    return n;
                }
                if (r.Stage == UavStage.Terrain)
                {
                    if (doc.RootElement.TryGetProperty("HomeElevationMismatchM", out var mismatch) && mismatch.GetDouble() > r.Plan.HomeElevationToleranceM)
                        warnings.Add($"Typed home elevation differs from DEM by {mismatch.GetDouble():G} m; verify the home elevation and vertical datum.");
                    if (r.Plan.RequireLineOfSight && doc.RootElement.GetProperty("LineOfSight").EnumerateArray().Any(v => !v.GetBoolean()))
                    { outcome = FlightEvidenceOutcome.FailedRequirements; throw new InvalidDataException("Required home-to-waypoint line of sight is obstructed."); }
                }
                if (r.Stage == UavStage.Terrain && Metric("MinClearanceM") < r.Plan.MinClearanceM)
                { outcome = FlightEvidenceOutcome.FailedRequirements; throw new InvalidDataException($"Minimum terrain clearance is below {r.Plan.MinClearanceM.ToString(CultureInfo.InvariantCulture)} m."); }
                if (r.Stage == UavStage.Trajectory) _ = Metric("FlightTimeSeconds");
                if (r.Stage == UavStage.Comparison)
                {
                    if (!doc.RootElement.TryGetProperty("EvidenceStatus", out var status) || status.GetString() != "Evaluated")
                    { outcome = status.ValueKind == JsonValueKind.String && status.GetString() == "ExecutionError" ? FlightEvidenceOutcome.ExecutionError : FlightEvidenceOutcome.Inconclusive; throw new InvalidDataException(doc.RootElement.TryGetProperty("Reason", out var reason) ? reason.GetString() : "Log lacks ordered completion and relative-home altitude evidence."); }
                    outcome = FlightEvidenceOutcome.ExecutionError;
                    var cross = Metric("MaxCrossTrackErrorM"); var altitude = Metric("MaxAltitudeErrorM");
                    var completed = doc.RootElement.GetProperty("RouteCompleted").GetBoolean();
                    outcome = FlightEvidenceOutcome.FailedRequirements;
                    if (!completed) throw new InvalidDataException("Flight did not reach every mission endpoint in order and land; see MissingSeq in the summary.");
                    if (cross > r.Plan.MaxCrossTrackErrorM || altitude > r.Plan.MaxAltitudeErrorM)
                        throw new InvalidDataException("Flight log exceeds the plan's cross-track or altitude-error threshold.");
                }
                outcome = FlightEvidenceOutcome.Passed;
            }
        }
        catch (Exception ex) { failure = ex.Message; }
        return new(new ToolRun { StageId = prefix, ToolId = ToolRegistry.Matlab, StartedUtc = started, Duration = DateTime.UtcNow - started,
            ResolvedVia = r.Installation.ProgId, Status = failure is not null ? ToolRunStatus.Failed : warnings.Count > 0 ? ToolRunStatus.SucceededWithWarnings : ToolRunStatus.Succeeded,
            Inputs = new[] { r.PlanFile, r.FlightLog ?? "" }, Outputs = outputs, Warnings = warnings, FailureMessage = failure }, summary, skipped) { Outcome = skipped ? FlightEvidenceOutcome.Inconclusive : outcome };
    }
}
