using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using DWM.Shared.Matlab;

namespace PDQStudio.Services;

/// <summary>Creates a saved blank model with the analysis settings through MATLAB, without running it.</summary>
public sealed class SimulinkAnalysisModelCreator
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private readonly Func<MatlabInstallation, IMatlabSession> sessionFactory;

    public SimulinkAnalysisModelCreator(Func<MatlabInstallation, IMatlabSession>? sessionFactory = null)
    {
        this.sessionFactory = sessionFactory ?? (selected =>
        {
            if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("MATLAB COM requires Windows.");
            selected.Validate();
            return new MatlabComSession(allowLaunch: true, progId: selected.ProgId);
        });
    }

    public static string Destination(SimulinkAnalysisSettings settings, MatlabInstallation installation)
    {
        new AnalysisSettings { Simulink = settings }.Validate(AnalysisModelType.Simulink);
        _ = installation.ProgId;
        var path = settings.ModelPath.Trim();
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
            throw new ArgumentException("Use Browse to choose an absolute model filename and location.");
        if (string.IsNullOrEmpty(Path.GetExtension(path))) path += installation.Release == "R2011a" ? ".mdl" : ".slx";
        var extension = Path.GetExtension(path).ToLowerInvariant();
        if (extension is not (".mdl" or ".slx")) throw new ArgumentException("Choose a .mdl or .slx model filename.");
        if (installation.Release == "R2011a" && extension != ".mdl")
            throw new ArgumentException("MATLAB R2011a supports .mdl models. Choose .mdl or select R2025b in the project MATLAB settings.");
        var modelName = Path.GetFileNameWithoutExtension(path);
        if (modelName.Length > 63 || !Regex.IsMatch(modelName, "^[A-Za-z][A-Za-z0-9_]*$"))
            throw new ArgumentException("The model filename must start with a letter and contain only letters, digits, or underscores (maximum 63 characters).");
        return Path.GetFullPath(path);
    }

    public async Task<string> CreateAsync(SimulinkAnalysisSettings settings, MatlabInstallation installation)
    {
        var target = Destination(settings, installation);
        await Gate.WaitAsync().ConfigureAwait(false);
        try
        {
            return await Task.Run(() => Create(settings, installation, target)).ConfigureAwait(false);
        }
        finally { Gate.Release(); }
    }

    private string Create(SimulinkAnalysisSettings settings, MatlabInstallation installation, string target)
    {
        if (File.Exists(target) || Directory.Exists(target))
            throw new IOException("A file or folder already exists at that location. Choose a new filename; existing models are not overwritten.");
        var directory = Path.GetDirectoryName(target)!;
        Directory.CreateDirectory(directory);
        var stagingDirectory = Path.Combine(directory, ".pdq-create-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stagingDirectory);
        var stagedFile = Path.Combine(stagingDirectory, Path.GetFileName(target));
        try
        {
            using (var session = sessionFactory(installation))
            {
                installation.VerifySession(session);
                session.Execute(MatlabStageService.BuildGuardedCommand(BuildCommand(settings, stagedFile)));
                var error = session.GetCharArray(MatlabStageService.ErrorSentinel);
                if (!string.IsNullOrWhiteSpace(error)) throw new MatlabStageException("MATLAB could not create the Simulink model: " + error);
            }
            if (!File.Exists(stagedFile) || new FileInfo(stagedFile).Length == 0)
                throw new IOException("MATLAB did not produce a nonempty model file. The analysis was not changed.");
            // The private staging directory prevents a stale file from passing as new output.
            // File.Move without overwrite also protects a target created during the MATLAB call.
            File.Move(stagedFile, target);
            return target;
        }
        finally
        {
            if (File.Exists(stagedFile)) File.Delete(stagedFile);
            try { Directory.Delete(stagingDirectory, recursive: false); }
            catch (IOException) { /* Retain any unexpected MATLAB sidecar files. */ }
        }
    }

    public static string BuildCommand(SimulinkAnalysisSettings settings, string stagedFile)
    {
        var handle = "pdqNewModel_" + Guid.NewGuid().ToString("N");
        var error = handle + "Error";
        static string Literal(string value) => MatlabStageService.MatlabLiteral(value);
        static string Number(double value) => Literal(value.ToString("R", CultureInfo.InvariantCulture));
        // Retain the handle so cleanup closes only the model this operation created.
        return $"{handle} = []; try, " +
            $"{handle} = new_system({Literal(Path.GetFileNameWithoutExtension(stagedFile))}); " +
            $"set_param({handle}, 'StartTime', {Number(settings.StartTime)}, 'StopTime', {Number(settings.StopTime)}, " +
            $"'Solver', {Literal(settings.Solver.Trim())}, 'RelTol', {Number(settings.RelativeTolerance)}); " +
            $"save_system({handle}, {Literal(stagedFile)}); close_system({handle}, 0); {handle} = []; " +
            $"catch {error}, if ~isempty({handle}), close_system({handle}, 0); end; " +
            $"clear {handle}; rethrow({error}); end; clear {handle} {error}";
    }
}
