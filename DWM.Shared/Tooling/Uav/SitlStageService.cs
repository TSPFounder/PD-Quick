using System.Diagnostics;
using System.Globalization;
using System.Net.NetworkInformation;
using SE_Library;

namespace DWM.Shared.Tooling.Uav;

// The synchronous solver IProcessRunner cannot keep a child alive during a MAVLink conversation.
// This managed extension supplies the same process boundary, with explicit start/stop ownership.
public interface ISitlProcess : IDisposable { bool IsRunning { get; } void Stop(); }
public interface ISitlProcessRunner { ISitlProcess Start(string executable, IReadOnlyList<string> arguments, string directory); }
public sealed class SitlProcessRunner : ISitlProcessRunner
{
    private sealed class OwnedProcess(Process process) : ISitlProcess
    {
        public bool IsRunning => !process.HasExited;
        public void Stop() { if (!process.HasExited) { process.Kill(true); if (!process.WaitForExit(5000)) throw new IOException("SITL did not stop."); } }
        public void Dispose() { try { Stop(); } finally { process.Dispose(); } }
    }
    public ISitlProcess Start(string executable, IReadOnlyList<string> arguments, string directory)
    {
        if (IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(e => e.Port == 5760))
            throw new InvalidOperationException("Port 5760 is occupied. PD Quick will not connect to a pre-existing vehicle or simulator.");
        var info = new ProcessStartInfo(executable) { WorkingDirectory = directory, UseShellExecute = false,
            CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in arguments) info.ArgumentList.Add(argument);
        var process = Process.Start(info) ?? throw new IOException("Could not start SITL.");
        var output = Path.Combine(directory, "sitl-console.log");
        var gate = new object();
        void Log(object sender, DataReceivedEventArgs e) { if (e.Data is not null) lock(gate) { try { File.AppendAllText(output, e.Data + Environment.NewLine); } catch (IOException) { } } }
        process.OutputDataReceived += Log;
        process.ErrorDataReceived += Log;
        process.BeginOutputReadLine(); process.BeginErrorReadLine(); return new OwnedProcess(process);
    }
}
public sealed record SitlRequest(FlightPlan Plan, string ExecutablePath, string ParameterPath, string OutputDirectory)
{
    public TimeSpan StepTimeout { get; init; } = TimeSpan.FromSeconds(20);
    public TimeSpan FlightTimeout { get; init; } = TimeSpan.FromMinutes(10);
}
public sealed class SitlStageService
{
    private static readonly SemaphoreSlim Lease = new(1);
    private readonly ISitlProcessRunner _processes;
    private readonly Func<ISitlProcess, CancellationToken, Task<IMavLinkSession>> _connect;
    private readonly Action<string>? _progress;
    public SitlStageService(ISitlProcessRunner? processes = null, Func<ISitlProcess, CancellationToken, Task<IMavLinkSession>>? connect = null, Action<string>? progress = null)
    {
        _processes = processes ?? new SitlProcessRunner();
        _progress = progress;
        _connect = connect ?? (async (owner, ct) => await MavLinkTcpSession.ConnectOwnedAsync(owner, ct));
    }
    public async Task<ToolRun> RunAsync(SitlRequest request, CancellationToken ct = default)
    {
        request.Plan.Validate();
        var profile = SitlVehicleProfile.For(request.Plan.VehicleProfile);
        if (!File.Exists(request.ExecutablePath)) throw new FileNotFoundException("Configure the selected vehicle profile's SITL executable.", request.ExecutablePath);
        if (!File.Exists(request.ParameterPath)) throw new FileNotFoundException("Choose the vehicle's SITL parameter file.", request.ParameterPath);
        await Lease.WaitAsync(ct);
        var started = DateTime.UtcNow; var step = "Start simulator"; ISitlProcess? process = null; FileStream? fileLease = null;
        var warnings = new List<string>(); string? failure = null; var outputs = new List<string>();
        try
        {
            Directory.CreateDirectory(request.OutputDirectory);
            var previousLogs = Directory.GetFiles(request.OutputDirectory, "*.bin", SearchOption.AllDirectories)
                .ToDictionary(p => p, p => (File.GetLastWriteTimeUtc(p), new FileInfo(p).Length));
            // Cross-process lease: a second PD Quick instance cannot use the simulator concurrently.
            fileLease = new FileStream(Path.Combine(Path.GetTempPath(), "pdq-ardupilot-sitl.lease"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            string N(double number) => number.ToString("R", CultureInfo.InvariantCulture);
            process = _processes.Start(Path.GetFullPath(request.ExecutablePath),
                ["-w", "--model", profile.Model, "--home", $"{N(request.Plan.HomeLat)},{N(request.Plan.HomeLon)},{N(request.Plan.HomeElevationM)},0",
                 "--speedup", "5", "--defaults", Path.GetFullPath(request.ParameterPath), "--serial0", "tcp:5760"], request.OutputDirectory);
            await using var session = await _connect(process, ct);
            byte sys = 0, comp = 0; string? lastStep = null;
            var observedReached = new HashSet<int>(); bool trackMission = false;
            async Task<MavMessage> Wait(Func<MavMessage, bool> predicate, TimeSpan? timeout = null)
            {
                var end = DateTime.UtcNow + (timeout ?? request.StepTimeout);
                if (lastStep != step) { _progress?.Invoke(step); lastStep = step; }
                while (DateTime.UtcNow < end)
                {
                    ct.ThrowIfCancellationRequested();
                    var m = await session.ReceiveAsync(end - DateTime.UtcNow, ct);
                    if (m.Id == 46) { _progress?.Invoke("Reached mission item " + m.Number("seq")); if(trackMission) observedReached.Add((int)m.Number("seq")); }
                    if (m.Id == 253 && m.Fields.TryGetValue("text", out var status))
                        _progress?.Invoke(status is char[] chars ? new string(chars).TrimEnd('\0') : status.ToString() ?? "");
                    if ((sys == 0 || m.SystemId == sys) && predicate(m)) return m;
                }
                throw new TimeoutException(step + " timed out.");
            }
            Dictionary<string, object> Target() => new() { ["target_system"] = sys, ["target_component"] = comp, ["mission_type"] = 0 };
            async Task Command(int command, params float[] values)
            {
                var fields = Target(); fields.Remove("mission_type"); fields["command"] = command; fields["confirmation"] = 0;
                for (var i = 0; i < 7; i++) fields["param" + (i + 1)] = i < values.Length ? values[i] : 0f;
                if (command == 179)
                {
                    fields.Remove("confirmation"); fields.Remove("param5"); fields.Remove("param6"); fields.Remove("param7");
                    fields["frame"] = 0; fields["current"] = 0; fields["autocontinue"] = 0;
                    fields["x"] = (int)Math.Round(request.Plan.HomeLat * 1e7); fields["y"] = (int)Math.Round(request.Plan.HomeLon * 1e7);
                    fields["z"] = (float)request.Plan.HomeElevationM;
                    await session.SendAsync(75, fields, ct);
                }
                else await session.SendAsync(76, fields, ct);
                var ack = await Wait(m => m.Id == 77 && m.Number("command") == command && m.Number("result") != 5);
                if (ack.Number("result") != 0) throw new InvalidOperationException($"Command {command} rejected ({ack.Number("result")}).");
            }
            step = "Heartbeat";
            var heartbeat = await Wait(m => m.Id == 0 && m.Number("autopilot") == 3);
            sys = heartbeat.SystemId; comp = heartbeat.ComponentId;
            var vehicleType = (int)heartbeat.Number("type");
            if (profile.IsQuadPlane ? vehicleType != 1 && vehicleType is not (19 or 20 or 21 or 22 or 23 or 24 or 25) : vehicleType is not (2 or 3 or 4 or 13 or 14 or 15 or 29))
                throw new InvalidOperationException("Simulator heartbeat does not match " + profile.Name + ". Select the correct executable and parameters.");
            step = "Enable telemetry";
            foreach (var id in new[] { 1, 24, 33, 193, 42, 245 }) await Command(511, id, 500000);
            step = "GPS and position readiness";
            bool gps = false, estimate = false; var readyEnd = DateTime.UtcNow + TimeSpan.FromSeconds(90);
            while (!gps || !estimate)
            {
                var m = await Wait(m => m.Id is 24 or 193, readyEnd - DateTime.UtcNow);
                if (m.Id == 24) gps = m.Number("fix_type") >= 3;
                if (m.Id == 193) estimate = ((int)m.Number("flags") & 49) == 49;
            }
            step = "Set home"; await Command(179, 0, 0, 0, 0, (float)request.Plan.HomeLat, (float)request.Plan.HomeLon, (float)request.Plan.HomeElevationM);

            step = "Mission upload";
            var home = new FlightPlanItem { Seq = 0, Command = 16, Lat = request.Plan.HomeLat, Lon = request.Plan.HomeLon, AltM = request.Plan.HomeElevationM };
            var items = new[] { home }.Concat(WaypointsFile.MissionItems(request.Plan)).ToArray();
            var count = Target(); count["count"] = items.Length; await session.SendAsync(44, count, ct);
            var sent = new HashSet<int>(); var uploadEnd = DateTime.UtcNow + request.StepTimeout;
            while (true)
            {
                // ArduPilot also sends the legacy MISSION_REQUEST; it accepts the INT response.
                var m = await Wait(m => m.Id is 40 or 51 or 47, uploadEnd - DateTime.UtcNow);
                if (m.Id == 47)
                {
                    if (m.Number("type") != 0 || sent.Count != items.Length) throw new InvalidOperationException($"Mission upload rejected or incomplete: ACK type {m.Number("type")}, sent {sent.Count}/{items.Length} items.");
                    break;
                }
                var seq = (int)m.Number("seq");
                if (seq < 0 || seq >= items.Length) throw new InvalidDataException("SITL requested an invalid waypoint.");
                var item = items[seq]; var fields = Target(); fields["seq"] = seq; fields["command"] = item.Command;
                fields["frame"] = item.Command is 178 or 3000 ? 2 : seq == 0 ? 0 : 3; fields["current"] = seq == 0 ? 1 : 0; fields["autocontinue"] = 1;
                fields["param1"] = item.Command == 178 ? request.Plan.IsQuadPlane ? 0f : 1f : (float)item.TransitionState; fields["param2"] = item.Command == 178 ? (float)request.Plan.SpeedMps : item.Command == 16 ? (float)item.AcceptanceRadiusM : 0f; fields["param3"] = item.Command == 178 ? -1f : 0f; fields["param4"] = 0f;
                fields["x"] = (int)Math.Round(item.Lat * 1e7); fields["y"] = (int)Math.Round(item.Lon * 1e7); fields["z"] = (float)item.AltM;
                await session.SendAsync(73, fields, ct); sent.Add(seq);
            }
            step = "Mission readback";
            await session.SendAsync(43, Target(), ct);
            if ((await Wait(m => m.Id == 44)).Number("count") != items.Length) throw new InvalidDataException("Mission readback count differs.");
            foreach (var item in items)
            {
                var fields = Target(); fields["seq"] = item.Seq; await session.SendAsync(51, fields, ct);
                var m = await Wait(m => m.Id == 73 && m.Number("seq") == item.Seq);
                // RTL has no coordinates in ArduCopter's canonical mission storage; home was
                // separately set with COMMAND_INT and verified by the sequence-0 readback.
                if (m.Number("command") != item.Command || (item.Command == 3000 && m.Number("param1") != item.TransitionState) || (item.Command == 178 && (m.Number("param1") != (request.Plan.IsQuadPlane ? 0 : 1) || Math.Abs(m.Number("param2") - request.Plan.SpeedMps) > .001 || m.Number("param3") != -1)) || (item.Command is not (20 or 178 or 3000) && (m.Number("frame") != (item.Seq == 0 ? 0 : 3) ||
                    Math.Abs(m.Number("x") / 1e7 - item.Lat) > 1e-7 || Math.Abs(m.Number("y") / 1e7 - item.Lon) > 1e-7 ||
                    Math.Abs(m.Number("z") - item.AltM) > 0.01)))
                    throw new InvalidDataException($"Readback differs at waypoint {item.Seq}: " + System.Text.Json.JsonSerializer.Serialize(m.Fields));
            }
            var complete = Target(); complete["type"] = 0; await session.SendAsync(47, complete, ct);
            // Copter does not store waypoint param2. Its global WPNAV_RADIUS is set and verified instead.
            step = "Set acceptance radius";
            var radius = request.Plan.Items.Where(i => i.Command == 16).Select(i => i.AcceptanceRadiusM).DefaultIfEmpty(3).Min();
            async Task SetParameter(double value, string currentName, string legacyName, double legacyScale = 1)
            {
            var parameter = Target(); parameter.Remove("mission_type");
            string radiusName = currentName; double radiusScale = 1;
            parameter["param_id"] = radiusName.PadRight(16, '\0').ToCharArray(); parameter["param_index"] = -1;
            await session.SendAsync(21, parameter, ct);
            try { await Wait(m => m.Id == 22 && ParamName(m) == radiusName, TimeSpan.FromSeconds(2)); }
            catch (TimeoutException)
            {
                radiusName = legacyName; radiusScale = legacyScale;
                parameter["param_id"] = radiusName.PadRight(16, '\0').ToCharArray();
                await session.SendAsync(21, parameter, ct);
                await Wait(m => m.Id == 22 && ParamName(m) == radiusName);
            }
            parameter.Remove("param_index"); parameter["param_type"] = 9; parameter["param_value"] = (float)(value * radiusScale);
            await session.SendAsync(23, parameter, ct);
            var radiusReply = await Wait(m => m.Id == 22 && ParamName(m) == radiusName);
            if (Math.Abs(radiusReply.Number("param_value") - value * radiusScale) > .001 * radiusScale) throw new InvalidDataException("SITL did not accept " + radiusName);
            }
            if (profile.IsQuadPlane)
            {
                // Parameters must come from a matching, tuned ArduPlane model; do not enable VTOL on a Copter by accident.
                async Task<double> ReadParameter(string name)
                {
                    var fields = Target(); fields.Remove("mission_type"); fields["param_id"] = name.PadRight(16, '\0').ToCharArray(); fields["param_index"] = -1;
                    await session.SendAsync(21, fields, ct);
                    return (await Wait(m => m.Id == 22 && ParamName(m) == name)).Number("param_value");
                }
                step = "Verify QuadPlane parameters";
                if (await ReadParameter("Q_ENABLE") != 1) throw new InvalidOperationException("The selected ArduPlane parameter file must enable Q_ENABLE=1.");
                var tailsitter = await ReadParameter("Q_TAILSIT_ENABLE");
                var expectedTailsitter = request.Plan.VehicleProfile == FlightVehicleProfile.ArduPlaneTailsitter ? 2 : 0;
                if (tailsitter != expectedTailsitter)
                    throw new InvalidOperationException($"The selected simulator model requires Q_TAILSIT_ENABLE={expectedTailsitter}. Choose a matching parameter file.");
                await SetParameter(Math.Max(.05, radius), "WP_RADIUS", "WP_RADIUS");
                await SetParameter(0, "Q_GUIDED_MODE", "Q_GUIDED_MODE");
                var minimumSpeed = await ReadParameter("AIRSPEED_MIN");
                var maximumSpeed = await ReadParameter("AIRSPEED_MAX");
                if (request.Plan.SpeedMps < minimumSpeed || request.Plan.SpeedMps > maximumSpeed)
                    throw new InvalidOperationException($"Cruise airspeed must be within the selected model's {minimumSpeed:G}..{maximumSpeed:G} m/s range.");
                await SetParameter(request.Plan.SpeedMps, "AIRSPEED_CRUISE", "TRIM_ARSPD_CM", 100);
                warnings.Add("ArduPlane uses a global waypoint radius. Normal waypoints use fixed-wing flight; VTOL takeoff/landing and optional transition items control the VTOL phases.");
            }
            else
            {
            await SetParameter(Math.Max(.05, radius), "WP_RADIUS_M", "WPNAV_RADIUS", 100);
            warnings.Add($"ArduCopter uses a global waypoint radius: {Math.Max(.05, radius):G} m (the smallest planned waypoint radius), rather than independent radii per item.");
            if (request.Plan.Items[^1].Command == 20)
            {
                step = "Configure return home";
                await SetParameter(request.Plan.CruiseAltM, "RTL_ALT_M", "RTL_ALT", 100);
                await SetParameter(0, "RTL_ALT_FINAL_M", "RTL_ALT_FINAL", 100);
                await SetParameter(0, "RTL_CLIMB_MIN_M", "RTL_CLIMB_MIN", 100);
                await SetParameter(0, "RTL_ALT_TYPE", "RTL_ALT_TYPE");
                warnings.Add("SITL return home uses the greater of cruise altitude and its current altitude, then lands. RTL height, final height, minimum climb and home-relative datum were set and read back.");
            }
            }
            step = profile.IsQuadPlane ? "QLOITER mode" : "Guided mode"; await Command(176, 1, profile.ArmMode);
            if (profile.IsQuadPlane)
            {
                step = "Pre-arm checks";
                // GPS/EKF availability precedes completion of ArduPlane's sensor and RC checks.
                const int preArm = 1 << 28;
                await Wait(m => m.Id == 1 && ((int)m.Number("onboard_control_sensors_health") & preArm) != 0, TimeSpan.FromSeconds(90));
            }
            step = "Arm"; await Command(400, 1);
            await Wait(m => m.Id == 0 && ((int)m.Number("base_mode") & 128) != 0);
            if (!profile.IsQuadPlane)
            {
            step = "Configure speed"; await Command(178, 1, (float)request.Plan.SpeedMps, -1);
            step = "Takeoff"; await Command(22, 0, 0, 0, 0, 0, 0, (float)request.Plan.Items[0].AltM);
            step = "Airborne"; await Wait(m => m.Id == 245 && m.Number("landed_state") == 2, TimeSpan.FromSeconds(90));
            }
            // ArduPlane performs NAV_VTOL_TAKEOFF as the first AUTO mission item; Copter takes off in GUIDED.
            trackMission = true; step = "AUTO mode"; await Command(176, 1, profile.AutoMode);
            step = "Mission completion";
            var reached = observedReached; var flightEnd = DateTime.UtcNow + request.FlightTimeout;
            bool landed = false, disarmed = false, terminalActive = false; double activeSeq = -1, landedState = -1;
            var navigation = items.Where(i => i.Seq > 0 && i.Command is not (178 or 3000)).Select(i => i.Seq).ToHashSet();
            var vtolStates = new HashSet<int>(); bool airborne = !profile.IsQuadPlane; bool takeoffPositionObserved = false;
            while (!navigation.IsSubsetOf(reached) || !landed || !disarmed)
            {
                var m = await Wait(m => m.Id is 46 or 0 or 245 or 42 or 33, flightEnd - DateTime.UtcNow);
                if (m.Id == 46 && m.Number("seq") >= 1 && m.Number("seq") < items.Length) reached.Add((int)m.Number("seq"));
                if (m.Id == 33 && !reached.Contains(1))
                {
                    // ArduPilot may coalesce NAV takeoff and adjacent DO notifications into one reached message.
                    // Require actual position/height evidence; mission-current progression alone is insufficient.
                    var takeoff=request.Plan.Items[0];const double metresPerDegree=111195.08;
                    var horizontal=Math.Sqrt(Math.Pow((m.Number("lat")/1e7-takeoff.Lat)*metresPerDegree,2)+Math.Pow((m.Number("lon")/1e7-takeoff.Lon)*metresPerDegree*Math.Cos(request.Plan.HomeLat*Math.PI/180),2));
                    var altitude=m.Number("relative_alt")/1000;
                    if(horizontal<=3 && altitude>2 && Math.Abs(altitude-takeoff.AltM)<=Math.Min(3,request.Plan.MaxAltitudeErrorM))
                    {reached.Add(1);takeoffPositionObserved=true;warnings.Add("Takeoff endpoint verified by position and height telemetry; rapid mission action notifications may coalesce the takeoff reached message.");}
                }
                if (m.Id == 245) { if (profile.IsQuadPlane) vtolStates.Add((int)m.Number("vtol_state")); airborne |= m.Number("landed_state") == 2; landed = airborne && m.Number("landed_state") == 1; if (landedState != m.Number("landed_state")) { landedState = m.Number("landed_state"); _progress?.Invoke("Landed state " + landedState); } }
                if (m.Id == 0) disarmed = ((int)m.Number("base_mode") & 128) == 0;
                if (m.Id == 42) { if (m.Number("seq") == items.Length - 1) terminalActive = true; if (activeSeq != m.Number("seq")) { activeSeq = m.Number("seq"); _progress?.Invoke("Active mission item " + activeSeq); } }
                // Copter may not emit MISSION_ITEM_REACHED for its terminal LAND/RTL command.
                // Require that command to have been active, every preceding item reached, then landing and disarm.
                if (terminalActive && landed && disarmed && navigation.Where(seq => seq != items.Length - 1).All(reached.Contains) && !reached.Contains(items.Length - 1))
                {
                    reached.Add(items.Length - 1);
                    warnings.Add("Terminal LAND/RTL completion verified by active final mission item, landed state and disarm; ArduPilot did not emit a terminal MISSION_ITEM_REACHED message.");
                }
            }
            if (profile.IsQuadPlane && request.Plan.Items.Any(i => i.Command == 16 || i.TransitionState == 4) && !vtolStates.Contains(4))
                throw new InvalidDataException("QuadPlane completed navigation without fixed-wing transition telemetry.");
            if (profile.IsQuadPlane && !vtolStates.Contains(3)) throw new InvalidDataException("No multirotor VTOL state was observed.");
            File.WriteAllText(Path.Combine(request.OutputDirectory, "mission-completion.json"), System.Text.Json.JsonSerializer.Serialize(new { VehicleProfile = request.Plan.VehicleProfile.ToString(), Model = profile.Model, Reached = reached.Order().ToArray(), VtolStates = vtolStates.Order().ToArray(), terminalActive, airborne, landed, disarmed, takeoffPositionObserved }));
            step = "Fresh flight log";
            // Keep the owned simulator alive until its Dataflash output stabilizes, then archive it.
            warnings.Add("Simulator parameter settings are not written to real aircraft. Review the exported parameter manifest in Mission Planner before flight.");
            var log = Directory.GetFiles(request.OutputDirectory, "*.bin", SearchOption.AllDirectories)
                .Where(p => Path.GetDirectoryName(p) == Path.Combine(request.OutputDirectory,"logs"))
                // NTFS timestamps can lag wall time slightly. An unchanged pre-run file is
                // always excluded, including files whose timestamps lie within the tolerance.
                .Where(p => File.GetLastWriteTimeUtc(p) >= started.AddSeconds(-2) && new FileInfo(p).Length > 0 &&
                    (!previousLogs.TryGetValue(p, out var old) || old != (File.GetLastWriteTimeUtc(p), new FileInfo(p).Length)))
                .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
            if (log is null) throw new IOException("No fresh nonempty Dataflash .bin log was produced.");
            await FlightLogFinalizer.WaitForStableAsync(log, process, TimeSpan.FromSeconds(Math.Max(3,request.StepTimeout.TotalSeconds)), ct);
            var archive = Path.Combine(request.OutputDirectory, "flight.bin");
            File.Copy(log, archive, true); outputs.Add(archive);
        }
        catch (Exception ex) { failure = step + ": " + ex.Message; }
        finally
        {
            try { process?.Dispose(); } catch (Exception ex) { failure = (failure ?? "") + " Stop simulator: " + ex.Message; }
            fileLease?.Dispose();
            Lease.Release();
        }
        return new ToolRun { StageId = "sitl-flight", ToolId = "ardupilot-sitl", ResolvedVia = request.ExecutablePath,
            StartedUtc = started, Duration = DateTime.UtcNow - started, Status = failure is null ? warnings.Count > 0 ? ToolRunStatus.SucceededWithWarnings : ToolRunStatus.Succeeded : ToolRunStatus.Failed,
            FailureMessage = failure, Outputs = outputs, Inputs = [request.ParameterPath], Warnings = warnings,
            LogPath = Path.Combine(request.OutputDirectory, "sitl-console.log") };
    }
    private static string ParamName(MavMessage message)
    {
        if (!message.Fields.TryGetValue("param_id", out var value)) return "";
        return (value switch { byte[] bytes => System.Text.Encoding.ASCII.GetString(bytes), char[] chars => new string(chars), _ => value.ToString() ?? "" }).TrimEnd('\0');
    }
}
