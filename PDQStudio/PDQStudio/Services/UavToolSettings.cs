using System.Text.Json;
using System.IO;
using DWM.Shared.Tooling;

namespace PDQStudio.Services;
public sealed class UavToolSettings
{
    public string SitlExecutable { get; set; } = "";
    public string MissionPlannerExecutable { get; set; } = "";
    public string ParameterFile { get; set; } = "";
    public static UavToolSettings Load(string path)
    {
        if (File.Exists(path)) return JsonSerializer.Deserialize<UavToolSettings>(File.ReadAllText(path)) ?? new();
        var registry = new ToolRegistry();
        string Probe(string id) => registry.Require(id).ExecutableCandidates.FirstOrDefault(File.Exists) ?? "";
        return new() { SitlExecutable = Probe(ToolRegistry.ArduPilotSitl), MissionPlannerExecutable = Probe(ToolRegistry.MissionPlanner) };
    }
    public void Save(string path) { Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllText(path, JsonSerializer.Serialize(this)); }
}
