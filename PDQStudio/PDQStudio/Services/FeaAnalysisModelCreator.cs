using System.IO;
using System.Text;
using FEMAP_Library;

namespace PDQStudio.Services;

/// <summary>The native-model operations required by creation, isolated for tests.</summary>
public interface IFemapModelCreationSession : IDisposable
{
    void CreateNewModel(string name, int analysisSetId);
    void SaveAs(string path);
}

/// <summary>Creates new files only. Creation does not run a solver or supply engineering geometry.</summary>
public sealed class FeaAnalysisModelCreator
{
    private static readonly SemaphoreSlim FemapGate = new(1, 1);
    private readonly Func<IFemapModelCreationSession> sessionFactory;

    public FeaAnalysisModelCreator(Func<IFemapModelCreationSession>? sessionFactory = null) =>
        this.sessionFactory = sessionFactory ?? (() =>
        {
            if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("FEMAP requires Windows COM.");
            return new NativeFemapCreationSession(FEMAP_Connection.AttachOrLaunch(visible: true));
        });

    public static string Destination(string path, AnalysisModelType type)
    {
        path = path.Trim();
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
            throw new ArgumentException("Use Browse to choose an absolute model filename and location.");
        if (type is not (AnalysisModelType.Mystran or AnalysisModelType.FEMAP))
            throw new ArgumentException("Choose Mystran or FEMAP for this model.");
        if (string.IsNullOrEmpty(Path.GetExtension(path))) path += type == AnalysisModelType.Mystran ? ".bdf" : ".modfem";
        var extension = Path.GetExtension(path).ToLowerInvariant();
        if (type == AnalysisModelType.Mystran && extension is not (".bdf" or ".dat" or ".nas"))
            throw new ArgumentException("Choose a .bdf, .dat, or .nas input deck filename.");
        if (type == AnalysisModelType.FEMAP && extension is not (".modfem" or ".mod"))
            throw new ArgumentException("Choose a .modfem or .mod native FEMAP model filename.");
        var name = Path.GetFileNameWithoutExtension(path);
        if (string.IsNullOrWhiteSpace(name) || Path.GetFileName(path).IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ArgumentException("Choose a valid model filename.");
        return Path.GetFullPath(path);
    }

    public Task<string> CreateMystranAsync(AnalysisModel analysis)
    {
        Validate(analysis, AnalysisModelType.Mystran);
        var target = Destination(analysis.Settings.Mystran.InputDeckPath, AnalysisModelType.Mystran);
        return Task.Run(() =>
        {
            return PublishNewFile(target, stagedFile => File.WriteAllText(stagedFile, BuildMystranDeck(analysis), Encoding.ASCII));
        });
    }

    public async Task<string> CreateFemapAsync(AnalysisModel analysis)
    {
        Validate(analysis, AnalysisModelType.FEMAP);
        var target = Destination(analysis.Settings.FEMAP.ModelPath, AnalysisModelType.FEMAP);
        await FemapGate.WaitAsync().ConfigureAwait(false);
        try
        {
            // Construct, use and release the COM session on one STA thread, away from the WPF UI.
            return await OnStaThread(() => PublishNewFile(target, stagedFile =>
            {
                using var session = sessionFactory();
                session.CreateNewModel(analysis.Name.Trim(), analysis.Settings.FEMAP.AnalysisSetId);
                session.SaveAs(stagedFile);
            })).ConfigureAwait(false);
        }
        finally { FemapGate.Release(); }
    }

    private static void Validate(AnalysisModel analysis, AnalysisModelType type)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentException.ThrowIfNullOrWhiteSpace(analysis.Name);
        if (analysis.ModelType != type) throw new ArgumentException($"Select a {type} analysis.");
        analysis.Settings.Validate(type);
    }

    public static string BuildMystranDeck(AnalysisModel analysis)
    {
        Validate(analysis, AnalysisModelType.Mystran);
        // Restrict the title to one ASCII line: user-entered newlines must not become solver cards.
        var title = new string(analysis.Name.Trim().Select(c => c >= ' ' && c <= '~' && c != '$' ? c : ' ').Take(64).ToArray());
        return "$ PD Quick / RocketSim MYSTRAN starter deck\r\n" +
            "$ EMPTY TEMPLATE: add geometry, materials, properties, constraints and loads before solving.\r\n" +
            "SOL 101\r\nCEND\r\nTITLE = " + title + "\r\nECHO = NONE\r\n" +
            "DISPLACEMENT = ALL\r\nSTRESS = ALL\r\nBEGIN BULK\r\n" +
            "$ Add GRID and element cards, materials and properties here.\r\n" +
            "$ Add case-control load and constraint selections above BEGIN BULK.\r\nENDDATA\r\n";
    }

    private static string PublishNewFile(string target, Action<string> write)
    {
        if (File.Exists(target) || Directory.Exists(target))
            throw new IOException("A file or folder already exists at that location. Choose a new filename; existing models are not overwritten.");
        var directory = Path.GetDirectoryName(target)!;
        Directory.CreateDirectory(directory);
        var staging = Path.Combine(directory, ".pdq-create-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        var stagedFile = Path.Combine(staging, Path.GetFileName(target));
        try
        {
            write(stagedFile);
            if (!File.Exists(stagedFile) || new FileInfo(stagedFile).Length == 0)
                throw new IOException("No nonempty model file was produced. The analysis was not changed.");
            File.Move(stagedFile, target); // No overwrite, including when another operation creates the target first.
            return target;
        }
        finally
        {
            if (File.Exists(stagedFile)) File.Delete(stagedFile);
            try { Directory.Delete(staging, recursive: false); }
            catch (IOException) { /* Keep any unexpected tool sidecar files. */ }
        }
    }

    private static Task<T> OnStaThread<T>(Func<T> action)
    {
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { completion.SetResult(action()); }
            catch (Exception ex) { completion.SetException(ex); }
        }) { IsBackground = true, Name = "FEMAP model creation" };
        if (OperatingSystem.IsWindows()) thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private sealed class NativeFemapCreationSession(FEMAP_Connection connection) : IFemapModelCreationSession
    {
        private bool created;
        public void CreateNewModel(string name, int analysisSetId)
        {
            // feFileNew creates a separate model in FEMAP 9+; never clear or reuse the user's current model.
            connection.NewModel();
            created = true;
            var model = new FEMAP_Model(name);
            var set = new FEMAP_AnalysisSet(analysisSetId, name, FEMAP_AnalysisSet.AnalysisTypeEnum.LinearStatic,
                FEMAP_AnalysisSet.AnalysisProgramEnum.MSC_Nastran);
            model.MyAnalysisSets.Add(set);
            model.CurrentAnalysisSet = set;
            var report = connection.Export(model);
            if (!report.IsComplete) throw new InvalidOperationException("FEMAP could not write all starter-model settings: " + report);
        }
        public void SaveAs(string path) => connection.SaveAs(path);
        public void Dispose()
        {
            try { if (created) connection.CloseModel(saveChanges: false); }
            finally { connection.Dispose(); }
        }
    }
}
