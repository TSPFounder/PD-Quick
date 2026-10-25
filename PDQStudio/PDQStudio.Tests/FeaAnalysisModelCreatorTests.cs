using FEMAP_Library;
using PDQStudio.Services;

namespace PDQStudio.Tests;

public sealed class FeaAnalysisModelCreatorTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "FeaCreate-" + Guid.NewGuid().ToString("N"));
    private AnalysisModel Model(AnalysisModelType type, string filename) => new("id", "project", "Wing analysis", "", type)
    {
        Settings = new()
        {
            Mystran = new() { InputDeckPath = Path.Combine(folder, filename), TimeoutSeconds = 900 },
            FEMAP = new() { ModelPath = Path.Combine(folder, filename), AnalysisSetId = 7 }
        }
    };

    [Fact]
    public async Task CreatesMystranStarterAtSelectedPathWithoutConnectingToFemap()
    {
        var model = Model(AnalysisModelType.Mystran, "wing.bdf");
        var creator = new FeaAnalysisModelCreator(() => throw new Exception("Must not connect"));
        var path = await creator.CreateMystranAsync(model);
        Assert.Equal(model.Settings.Mystran.InputDeckPath, path);
        var deck = File.ReadAllText(path);
        Assert.Contains("EMPTY TEMPLATE", deck);
        Assert.Contains("SOL 101\r\nCEND", deck);
        Assert.Contains("TITLE = Wing analysis", deck);
        Assert.Contains("BEGIN BULK", deck);
        Assert.EndsWith("ENDDATA\r\n", deck);
        Assert.Empty(Directory.GetDirectories(folder, ".pdq-create-*"));
    }

    [Fact]
    public void TitleCannotInjectSolverCards()
    {
        var model = Model(AnalysisModelType.Mystran, "wing.bdf") with { Name = "Wing\r\nSOL 999\n$\tunsafe" };
        var deck = FeaAnalysisModelCreator.BuildMystranDeck(model);
        Assert.DoesNotContain("\nSOL 999", deck);
        Assert.Contains("TITLE = Wing  SOL 999   unsafe", deck);
    }

    [Fact]
    public async Task FemapSavesNativeFileWithSelectedAnalysisSetOnOneStaThread()
    {
        var fake = new Session();
        var creator = new FeaAnalysisModelCreator(() => fake);
        var model = Model(AnalysisModelType.FEMAP, "wing.modfem");
        var path = await creator.CreateFemapAsync(model);
        Assert.Equal(model.Settings.FEMAP.ModelPath, path);
        Assert.Equal("native model", File.ReadAllText(path));
        Assert.Equal("Wing analysis", fake.Name);
        Assert.Equal(7, fake.AnalysisSetId);
        Assert.True(fake.Disposed);
        Assert.Equal(fake.CreateThread, fake.SaveThread);
        if (OperatingSystem.IsWindows()) Assert.Equal(ApartmentState.STA, fake.Apartment);
    }

    [Theory]
    [InlineData(AnalysisModelType.Mystran)]
    [InlineData(AnalysisModelType.FEMAP)]
    public async Task ExistingFileCannotBeOverwritten(AnalysisModelType type)
    {
        Directory.CreateDirectory(folder);
        var model = Model(type, type == AnalysisModelType.Mystran ? "wing.bdf" : "wing.modfem");
        var path = type == AnalysisModelType.Mystran ? model.Settings.Mystran.InputDeckPath : model.Settings.FEMAP.ModelPath;
        File.WriteAllText(path, "keep original");
        var creator = new FeaAnalysisModelCreator(() => throw new Exception("Must not connect"));
        await Assert.ThrowsAsync<IOException>(() => type == AnalysisModelType.Mystran ? creator.CreateMystranAsync(model) : creator.CreateFemapAsync(model));
        Assert.Equal("keep original", File.ReadAllText(path));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FemapFailureOrMissingOutputDoesNotPublishAFile(bool apiFailure)
    {
        var fake = new Session { Fail = apiFailure, WriteOutput = false };
        var model = Model(AnalysisModelType.FEMAP, "wing.modfem");
        var exception = await Record.ExceptionAsync(() => new FeaAnalysisModelCreator(() => fake).CreateFemapAsync(model));
        Assert.NotNull(exception);
        Assert.Contains(apiFailure ? "FEMAP refused" : "No nonempty", exception.Message);
        Assert.False(File.Exists(model.Settings.FEMAP.ModelPath));
        Assert.True(fake.Disposed);
    }

    [Fact]
    public async Task TargetCreatedDuringSaveIsNotOverwritten()
    {
        var model = Model(AnalysisModelType.FEMAP, "wing.modfem");
        var fake = new Session { BeforeWrite = () => File.WriteAllText(model.Settings.FEMAP.ModelPath, "another writer") };
        await Assert.ThrowsAsync<IOException>(() => new FeaAnalysisModelCreator(() => fake).CreateFemapAsync(model));
        Assert.Equal("another writer", File.ReadAllText(model.Settings.FEMAP.ModelPath));
    }

    [Fact]
    public void DestinationsHaveAppropriateExtensionsAndRejectInvalidInput()
    {
        var stem = Path.Combine(folder, "wing");
        Assert.Equal(stem + ".bdf", FeaAnalysisModelCreator.Destination(stem, AnalysisModelType.Mystran));
        Assert.Equal(stem + ".modfem", FeaAnalysisModelCreator.Destination(stem, AnalysisModelType.FEMAP));
        Assert.Throws<ArgumentException>(() => FeaAnalysisModelCreator.Destination("wing.bdf", AnalysisModelType.Mystran));
        Assert.Throws<ArgumentException>(() => FeaAnalysisModelCreator.Destination(stem + ".txt", AnalysisModelType.Mystran));
        Assert.Throws<ArgumentException>(() => FeaAnalysisModelCreator.Destination(stem + ".bdf", AnalysisModelType.FEMAP));
    }

    private sealed class Session : IFemapModelCreationSession
    {
        public bool WriteOutput { get; init; } = true;
        public bool Fail { get; init; }
        public Action? BeforeWrite { get; init; }
        public string? Name { get; private set; }
        public int AnalysisSetId { get; private set; }
        public bool Disposed { get; private set; }
        public int CreateThread { get; private set; }
        public int SaveThread { get; private set; }
        public ApartmentState Apartment { get; private set; }
        public void CreateNewModel(string name, int analysisSetId)
        {
            CreateThread = Environment.CurrentManagedThreadId; Apartment = Thread.CurrentThread.GetApartmentState();
            if (Fail) throw new InvalidOperationException("FEMAP refused the API call.");
            Name = name; AnalysisSetId = analysisSetId;
        }
        public void SaveAs(string path)
        {
            SaveThread = Environment.CurrentManagedThreadId; BeforeWrite?.Invoke();
            if (WriteOutput) File.WriteAllText(path, "native model");
        }
        public void Dispose() => Disposed = true;
    }
    public void Dispose() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
}

public sealed class FemapModelCreationLiveTests
{
    [FemapCreationLiveFact]
    [Trait("Category", "LiveFemap")]
    public async Task InstalledFemapCreatesAndReopensNativeModelWithSelectedAnalysisSet()
    {
        var folder = Path.Combine(Path.GetTempPath(), "pdq-femap-create-live-" + Guid.NewGuid().ToString("N"));
        var target = Path.Combine(folder, "blank.modfem");
        var analysis = new AnalysisModel("test", "test", "FEMAP creation smoke", "", AnalysisModelType.FEMAP)
            { Settings = new() { FEMAP = new() { ModelPath = target, AnalysisSetId = 7 } } };
        try
        {
            var result = await new FeaAnalysisModelCreator().CreateFemapAsync(analysis);
            Assert.True(new FileInfo(result).Length > 0);
            // Use a private session for readback; this opt-in test expects no user FEMAP session.
            await Task.Run(() =>
            {
                using var session = FEMAP_Connection.Launch(visible: false);
                session.OpenModel(result);
                var model = session.Import(includeResults: false);
                Assert.Empty(model.MyNodes);
                Assert.Empty(model.MyElements);
                Assert.Contains(model.MyAnalysisSets, set => set.FEMAP_ID == 7 && set.Name == analysis.Name);
            });
            Console.WriteLine("Created and reopened a native FEMAP model; verified empty mesh and analysis-set ID 7.");
        }
        finally
        {
            // FEMAP's native save/open can briefly retain a directory handle after its process exits.
            // Preserve the actual creation/readback result if only temporary-file cleanup is delayed.
            try { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
            catch (IOException ex) { Console.WriteLine("Temporary FEMAP test folder retained: " + ex.Message); }
        }
    }
}

public sealed class FemapCreationLiveFactAttribute : FactAttribute
{
    public FemapCreationLiveFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("PDQ_LIVE_FEMAP_CREATE") != "1")
            Skip = "Set PDQ_LIVE_FEMAP_CREATE=1 with FEMAP installed and closed to run native-file readback.";
    }
}
