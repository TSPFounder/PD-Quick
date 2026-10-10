# UAV waypoint missions in PD Quick

Open a project, select a mission on **Missions**, and click **Flight plan**. Each mission owns one plan. Create a separate mission for an alternative route.

## Plan and export

1. Enter home latitude/longitude in WGS84 decimal degrees, home elevation in metres AMSL, cruise altitude **above home**, and speed in m/s. Use a decimal point.
2. Add a takeoff (22) at home, navigation waypoints (16), then a land (21) or return-home (20). Move up/down changes order. The home row is generated automatically as sequence 0. Land/return may have zero altitude. Return-home coordinates must equal home.
3. Save the plan. PD Quick validates coordinates, commands, ordering and finite numeric values. Saving replaces the plan and its items in one database transaction, then writes `flight-plan.json`.
4. **Export .waypoints** writes QGC WPL 110 without needing MATLAB. In Mission Planner use Flight Plan → Load WP File. Import accepts the supported home-relative multirotor command subset and rejects unsupported coordinate frames or command parameters rather than silently discarding them. Speed/terrain settings are not represented by this file format.

## MATLAB checks

Select **Use MATLAB R2025b**, or select that release on the MATLAB App card. The session release is verified. R2011a cannot run these stages. The MATLAB toolbox check reports installation and license tests for UAV Toolbox and Mapping Toolbox.

**Preview trajectory** uses UAV Toolbox's `uavMission`, `multirotorMissionParser`, and `query`. It writes an ordered reference-trajectory CSV, duration summary and PNG. This is a kinematic reference trajectory; it is not a flight-dynamics simulation. R2025b ignores the imported RTL command, so the preview explicitly expands RTL into an optional climb, transit home and landing, with a saved warning. The exported/MAVLink mission retains the RTL command.

**Check terrain** defaults on. Choose a single-band geographic GeoTIFF DEM in metres, whose elevation datum matches the home elevation. Projected rasters and missing/out-of-coverage samples fail explicitly. Clearance is sampled along horizontal route legs at no more than 5 m spacing. Vertical takeoff/landing are excluded from the cruise-clearance threshold. The report includes route length, minimum clearance and home-to-waypoint line of sight; the PNG uses MATLAB geoplot. DEM checks do not certify buildings, wires or obstacles between samples.

Turning the check off, omitting the DEM, or lacking installed/licensed Mapping Toolbox creates a visible, saved skip warning. A completed check below the numeric clearance threshold fails and stops automatic flight. An optional stage may be skipped; an attempted failure is never ignored.

## Simulator and real-flight handoff

Configure a Windows **ArduCopter SITL executable**, its runtime DLLs, and the vehicle `.parm` file in the flight-plan window. These paths are saved per project. An official Mission Planner SITL download may use the `.elf` extension despite containing a Windows executable; use the file chooser's All files option. Configure MissionPlanner.exe separately. PD Quick does not redistribute the simulator or install Mission Planner.

**Fly in simulator** saves/exports the plan, checks terrain, previews its trajectory, and starts an owned local simulator. It reserves TCP 5760 and refuses to attach if that port is occupied. It waits for GPS/EKF, establishes home, uploads and reads back every mission item, sets and reads back the global Copter waypoint radius, arms in GUIDED, takes off, switches to AUTO, and waits for route completion, landing and disarm. Every wait is bounded; cancellation/failure stops the owned process and releases its single-instance lease.

ArduCopter uses a global waypoint radius rather than retaining each waypoint's param2. PD Quick applies the smallest requested waypoint radius and reports that fact. It supports both legacy and INT mission requests, and current `WP_RADIUS_M` / older `WPNAV_RADIUS` parameter names. For RTL, the simulator's return altitude is set to cruise altitude (or current altitude if higher), with zero final altitude/minimum climb and a home-relative datum; these settings are read back. Some Copter builds omit the terminal LAND/RTL reached-message: in that case PD Quick additionally requires that the final command was active, all earlier items were reached, and the vehicle reported landed and disarmed. This alternative completion evidence is recorded as a warning.

Success additionally requires a fresh, nonempty Dataflash `.bin` under the run's `logs` directory. EEPROM `.bin` files are not accepted as flight evidence. A clean process exit is never sufficient.

**Open Mission Planner** launches the configured executable and reports the exported waypoint file to load. Aircraft setup, calibration and actual flights remain manual. PD Quick never opens a serial connection or commands a remote/real aircraft. **Import flight log** preserves a copy of a downloaded `.bin`, compares it with the current saved plan, and records evidence as **Flown**. Automatic SITL comparison is marked **Simulated**.

## Results and traceability

Results, warnings, CSVs, PNGs and saved plan/run snapshots are kept in timestamped run folders. **Run history** loads previous results. Comparison uses valid timestamped GPS messages, GPS altitude minus home elevation, and distance to the nearest three-dimensional local route segment, including vertical takeoff/landing and RTL climb. It supports routes within one degree of home outside polar positions. The reported duration includes GPS ground time; it does not establish that a route was flown in the required sequence. SITL's sequence completion is checked separately through MAVLink.

Set maximum cross-track and altitude error numerically. C# compares metrics against these limits; plots never determine pass/fail. Select relevant mission requirements in the list (Ctrl-click) before running/importing a comparison. The resulting `FlightVerification : SE_Test` holds the plan snapshot, thresholds, summary, log path, kind, and selected requirement references. `PassedNumericChecks` applies to these route metrics; linking a requirement does not automatically mark every requirement verified.

## Persistence and implementation

The application's existing SQLite database now contains `FlightPlan` (MissionID primary key), `FlightPlanItem` (MissionID + Seq), `FlightMissionRun`, `FlightVerification`, and `FlightVerificationRequirement`. Foreign keys cascade on mission deletion. Dedicated plan tables are authoritative when loading a Mission; nested mission property snapshots do not overwrite them.

Files live beside that database under `UavMissions/<hashed MissionID>/`, with per-project tool settings under `UavTools/`. MATLAB release settings use the existing MatlabSelectionStore. MATLAB `.m` functions are copied into the application's `tools/uav` output folder during build.

Domain classes are under `SystemsEngineeringLibrary/SystemsEngineeringLibrary/OOSEM`. The 46 uncompiled root copies were retired. The two non-identical copies were reviewed: SE_System differences were comments; RequirementsDocument's root-only Word automation was excluded/unusable and was not ported over the authoritative exporter.

MAVLink framing and checksums use [MavLinkSharp](https://github.com/teklot/MavlinkSharp) 1.14.0 (MIT), with the ArduPilot dialect. Simulator lifecycle needs start/stop ownership, so `ISitlProcessRunner` extends the process boundary instead of using the existing synchronous solver runner that waits for process exit.

Official simulator binaries: [ArduPilot Mission Planner SITL downloads](https://firmware.ardupilot.org/Tools/MissionPlanner/sitl/). MATLAB API references: [uavMission](https://www.mathworks.com/help/uav/ref/uavmission.html) and [multirotorFlightTrajectory](https://www.mathworks.com/help/uav/ref/multirotorflighttrajectory.html).

## Tests

`UavMissionTests` checks invariant/golden waypoint output, round trips, invalid data, plan replacement/deletion, optional terrain skips, old-release refusal, missing outputs and numeric failures. `SitlStageTests` exercises rejected/incomplete uploads, readback mismatch, stalled missions, stale logs, success evidence and cancellation with a fake session.

The opt-in `SitlLiveTests` launches only its owned local simulator. Set `PDQ_SITL_EXECUTABLE` and `PDQ_SITL_PARAMETERS`, then run `dotnet test PDQStudio/PDQStudio.Tests --filter FullyQualifiedName~SitlLiveTests`. It tests land and RTL routes; its output directory is printed for diagnosis. Setting `PDQ_MATLAB_UAV_CODE` to the repository's `PDQStudio/tools/uav` directory also enables comparison of the resulting real SITL logs through the C# COM stage. `UavMatlabLiveTests` uses the same variable for terrain/trajectory integration tests with a synthetic DEM. For direct MATLAB smoke checks, add `tools/uav` to the MATLAB path and run `smokeUavMission(outputDirectory)`; `testUavFunctions` checks vertical-phase and RTL comparison geometry.

Validation on 2026-10-10 included a complete WPF application build, isolated-database editor construction/render/save, actual licensed R2025b terrain and trajectory runs, and automatic land/RTL flights using an official Windows SITL download that reported ArduCopter V4.7.2-beta1. A land-flight log comparison reported maximum horizontal route error 0.438 m and altitude error 0.110 m. These are smoke-test results, not an aircraft qualification.
