using System.Text.Json;
namespace DWM.Shared.Configuration;

public sealed class ConfigurationDocument
{
    public int SchemaVersion { get; set; } = 1;
    public string ProjectId { get; set; } = "";
    public int Revision { get; set; }
    public string ProjectJson { get; set; } = "{}";
    public string Workspace { get; set; } = "";
    public string GitRepository { get; set; } = "";
    public List<ConfiguredModel> Models { get; set; } = new();
    public List<ConfigurationParameter> Parameters { get; set; } = new();
    public List<string> RequiredChecks { get; set; } = new();
}
public sealed class ConfiguredModel
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string SourceKey { get; set; } = "";
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "File";
    public string Path { get; set; } = "";
    public string ExternalProjectId { get; set; } = "";
    public string ExternalDocumentId { get; set; } = "";
    public string ExternalVersion { get; set; } = "";
    public string ToolVersion { get; set; } = "";
    public Dictionary<string, string> ParameterValues { get; set; } = new();
}
public sealed class ConfigurationParameter
{
    public string Name { get; set; } = "";
    public string Value { get; set; } = "";
    public string Unit { get; set; } = "";
    public string CoordinateSystem { get; set; } = "";
    public string CanonicalValue => $"{Value}|{Unit}|{CoordinateSystem}";
}
public sealed record ConfigurationIssue(string Severity, string Model, string Message);
public sealed record FileRevision(string ModelId, string RelativePath, string Sha256, long Length);
public sealed record ConfigurationRun(string Id, string CheckName, string ToolVersion, bool Passed,
    string InputFingerprint, string ReportPath, string ReportHash, string CreatedUtc);
public sealed record BaselineEntry(string Id, string Label, string Directory, string ManifestHash, string CreatedUtc);
public sealed class BaselineManifest
{
    public int SchemaVersion { get; set; } = 1;
    public string Id { get; set; } = "";
    public string Label { get; set; } = "";
    public string CreatedUtc { get; set; } = "";
    public string GitCommit { get; set; } = "";
    public string DatabaseScope { get; set; } = "Full application database; includes other projects and shared systems.";
    public ConfigurationDocument Configuration { get; set; } = new();
    public List<FileRevision> Files { get; set; } = new();
    public List<ConfigurationRun> Runs { get; set; } = new();
    public List<ConfigurationIssue> Validation { get; set; } = new();
}
public static class ConfigurationJson
{
    public static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);
    public static ConfigurationDocument Parse(string json)
    {
        var d = JsonSerializer.Deserialize<ConfigurationDocument>(json, Options) ?? throw new InvalidDataException("Configuration required.");
        if (d.SchemaVersion != 1) throw new InvalidDataException("Unsupported configuration schema version.");
        return d;
    }
}
