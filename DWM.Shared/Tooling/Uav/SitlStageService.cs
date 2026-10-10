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
        if (!File.Exists(request.ExecutablePath)) throw new FileNotFoundException("Configure the ArduCopter SITL executable.", request.ExecutablePath);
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
                ["-w", "--model", "+", "--home", $"{N(request.Plan.HomeLat)},{N(request.Plan.HomeLon)},{N(request.Plan.HomeElevationM)},0",
                 "--speedup", "5", "--defaults", Path.GetFullPath(request.ParameterPath), "--serial0", "tcp:5760"], request.OutputDirectory);
            await using var session = await _connect(process, ct);
            byte sys = 0, comp = 0; string? lastStep = null;
            async Task<MavMessage> Wait(Func<MavMessage, bool> predicate, TimeSpan? timeout = null)
            {
                var end = DateTime.UtcNow + (timeout ?? request.StepTimeout);
                if (lastStep != step) { _progress?.Invoke(step); lastStep = step; }
                while (DateTime.UtcNow < end)
                {
                    ct.ThrowIfCancellationRequested();
                    var m = await session.ReceiveAsync(end - DateTime.UtcNow, ct);
                    if (m.Id == 46) _progress?.Invoke("Reached mission item " + m.Number("seq"));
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
            step = "Enable telemetry";
            foreach (var id in new[] { 24, 193, 42, 245 }) await Command(511, id, 500000);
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
            var items = new[] { home }.Concat(request.Plan.Items).ToArray();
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
                fields["frame"] = seq == 0 ? 0 : 3; fields["current"] = seq == 0 ? 1 : 0; fields["autocontinue"] = 1;
                fields["param1"] = 0f; fields["param2"] = (float)item.AcceptanceRadiusM; fields["param3"] = 0f; fields["param4"] = 0f;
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
                if (m.Number("command") != item.Command || (item.Command != 20 && (m.Number("frame") != (item.Seq == 0 ? 0 : 3) ||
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
            step = "Guided mode"; await Command(176, 1, 4);
            step = "Arm"; await Command(400, 1);
            await Wait(m => m.Id == 0 && ((int)m.Number("base_mode") & 128) != 0);
            step = "Configure speed"; await Command(178, 1, (float)request.Plan.SpeedMps, -1);
            step = "Takeoff"; await Command(22, 0, 0, 0, 0, 0, 0, (float)request.Plan.Items[0].AltM);
            step = "Airborne"; await Wait(m => m.Id == 245 && m.Number("landed_state") == 2, TimeSpan.FromSeconds(90));
            step = "AUTO mode"; await Command(176, 1, 3);
            step = "Mission completion";
            var reached = new HashSet<int>(); var flightEnd = DateTime.UtcNow + request.FlightTimeout;
            bool landed = false, disarmed = false, terminalActive = false; double activeSeq = -1, landedState = -1;
            while (reached.Count != request.Plan.Items.Count || !landed || !disarmed)
            {
                var m = await Wait(m => m.Id is 46 or 0 or 245 or 42, flightEnd - DateTime.UtcNow);
                if (m.Id == 46 && m.Number("seq") >= 1 && m.Number("seq") < items.Length) reached.Add((int)m.Number("seq"));
                if (m.Id == 245) { landed = m.Number("landed_state") == 1; if (landedState != m.Number("landed_state")) { landedState = m.Number("landed_state"); _progress?.Invoke("Landed state " + landedState); } }
                if (m.Id == 0) disarmed = ((int)m.Number("base_mode") & 128) == 0;
                if (m.Id == 42) { if (m.Number("seq") == items.Length - 1) terminalActive = true; if (activeSeq != m.Number("seq")) { activeSeq = m.Number("seq"); _progress?.Invoke("Active mission item " + activeSeq); } }
                // Copter may not emit MISSION_ITEM_REACHED for its terminal LAND/RTL command.
                // Require that command to have been active, every preceding item reached, then landing and disarm.
                if (terminalActive && landed && disarmed && reached.Count == request.Plan.Items.Count - 1 && !reached.Contains(items.Length - 1))
                {
                    reached.Add(items.Length - 1);
                    warnings.Add("Terminal LAND/RTL completion verified by active final mission item, landed state and disarm; ArduCopter did not emit a terminal MISSION_ITEM_REACHED message.");
                }
            }
            File.WriteAllText(Path.Combine(request.OutputDirectory, "mission-completion.json"), System.Text.Json.JsonSerializer.Serialize(new { Reached = reached.Order().ToArray(), terminalActive, landed, disarmed }));
            step = "Fresh flight log";
            // Dataflash closes when disarmed. Copy before terminating SITL to preserve its flushed evidence.
            var log = Directory.GetFiles(request.OutputDirectory, "*.bin", SearchOption.AllDirectories)
                .Where(p => Path.GetDirectoryName(p) == Path.Combine(request.OutputDirectory,"logs"))
                // NTFS timestamps can lag wall time slightly. An unchanged pre-run file is
                // always excluded, including files whose timestamps lie within the tolerance.
                .Where(p => File.GetLastWriteTimeUtc(p) >= started.AddSeconds(-2) && new FileInfo(p).Length > 0 &&
                    (!previousLogs.TryGetValue(p, out var old) || old != (File.GetLastWriteTimeUtc(p), new FileInfo(p).Length)))
                .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
            if (log is null) throw new IOException("No fresh nonempty Dataflash .bin log was produced.");
            outputs.Add(log);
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
