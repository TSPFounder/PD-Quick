using System.Text.Json;
using System.IO;
using DWM.Shared.Tooling;
using SE_Library;

namespace PDQStudio.Services;
public sealed class UavToolSettings
{
    public FlightVehicleProfile PreferredProfile { get; set; }
    public string ArduPlaneExecutable { get; set; } = "";
    public string QuadPlaneParameterFile { get; set; } = "";
    public string TailsitterParameterFile { get; set; } = "";
    public string ExecutableFor(FlightVehicleProfile profile) => profile == FlightVehicleProfile.ArduCopter ? SitlExecutable : ArduPlaneExecutable;
    public string ParametersFor(FlightVehicleProfile profile) => profile switch
    {
        FlightVehicleProfile.ArduCopter => ParameterFile,
        FlightVehicleProfile.ArduPlaneQuadPlane => QuadPlaneParameterFile,
        _ => TailsitterParameterFile
    };
    public void SetProfileTools(FlightVehicleProfile profile, string executable, string parameters)
    {
        if (profile == FlightVehicleProfile.ArduCopter) { SitlExecutable = executable; ParameterFile = parameters; }
        else { ArduPlaneExecutable = executable; if (profile == FlightVehicleProfile.ArduPlaneQuadPlane) QuadPlaneParameterFile = parameters; else TailsitterParameterFile = parameters; }
    }
    public string SitlExecutable { get; set; } = "";
    public string MissionPlannerExecutable { get; set; } = "";
    public string ParameterFile { get; set; } = "";
    public static UavToolSettings Load(string path)
    {
        if (File.Exists(path)) return JsonSerializer.Deserialize<UavToolSettings>(File.ReadAllText(path)) ?? new();
        var registry = new ToolRegistry();
        string Probe(string id) => registry.Require(id).ExecutableCandidates.FirstOrDefault(File.Exists) ?? "";
        return new() { SitlExecutable = Probe(ToolRegistry.ArduPilotSitl), MissionPlannerExecutable = Probe(ToolRegistry.MissionPlanner),
            ArduPlaneExecutable = new[] { @"C:\Program Files (x86)\Mission Planner\sitl\ArduPlane.exe", @"C:\Program Files (x86)\Mission Planner\sitl\ArduPlane.elf" }.FirstOrDefault(File.Exists) ?? "" };
    }
    public void Save(string path) { Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllText(path, JsonSerializer.Serialize(this)); }
}
