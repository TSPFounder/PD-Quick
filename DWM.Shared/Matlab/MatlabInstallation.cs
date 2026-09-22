using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace DWM.Shared.Matlab;

public sealed record MatlabInstallation(string Release, string ExecutablePath)
{
    public static IReadOnlyList<string> Releases { get; } = new[] { "R2011a", "R2025b" };
    public string ProgId => Release switch
    {
        "R2011a" => "Matlab.Application.7.12",
        "R2025b" => "Matlab.Application.25.2",
        _ => throw new ArgumentException("Unsupported MATLAB release: " + Release)
    };
    public static MatlabInstallation ForRelease(string release)
    {
        var result = new MatlabInstallation(release, $@"C:\Program Files\MATLAB\{release}\bin\matlab.exe");
        _ = result.ProgId;
        return result;
    }
    public void Validate()
    {
        _ = ProgId;
        if (!Path.IsPathFullyQualified(ExecutablePath) || !File.Exists(ExecutablePath))
            throw new FileNotFoundException($"MATLAB {Release} executable was not found. Set its full path.", ExecutablePath);
    }
    public void VerifySession(IMatlabSession session)
    {
        session.Execute("pdq_release_check = ''; pdq_release_check = version('-release');");
        var actual = session.GetCharArray("pdq_release_check").Trim().TrimStart('R');
        if (actual != Release.TrimStart('R'))
            throw new MatlabStageException($"Selected {Release}, but MATLAB reported {actual}. Check the installation's COM registration.");
    }
}

/// <summary>User-local settings keyed by world ID. No license keys are stored.</summary>
public sealed class MatlabSelectionStore
{
    private readonly string _directory;
    public MatlabSelectionStore(string? directory = null) => _directory = directory ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PD Quick", "Matlab");
    private string FileFor(string projectId) => Path.Combine(_directory,
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(projectId))) + ".json");
    public MatlabInstallation Load(string projectId)
    {
        var path = FileFor(projectId);
        if (!File.Exists(path)) return MatlabInstallation.ForRelease("R2011a");
        var selected = JsonSerializer.Deserialize<MatlabInstallation>(File.ReadAllText(path))
            ?? throw new InvalidDataException("The MATLAB settings file is empty.");
        _ = selected.ProgId;
        return selected;
    }
    public void Save(string projectId, MatlabInstallation selected)
    {
        selected.Validate();
        Directory.CreateDirectory(_directory);
        var path = FileFor(projectId);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(selected));
        File.Move(temporary, path, true);
    }
}