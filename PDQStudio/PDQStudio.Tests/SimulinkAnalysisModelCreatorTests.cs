using System.Text.RegularExpressions;
using DWM.Shared.Matlab;
using PDQStudio.Services;

namespace PDQStudio.Tests;

public sealed class SimulinkAnalysisModelCreatorTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "SimulinkCreate-" + Guid.NewGuid().ToString("N"), "Henry's Models");
    private string Target => Path.Combine(folder, "flight.mdl");

    [Fact]
    public async Task CreatesModelWithSettingsAtSelectedPathAndDisposesSession()
    {
        var fake = new Session();
        var creator = new SimulinkAnalysisModelCreator(_ => fake);
        var settings = new SimulinkAnalysisSettings { ModelPath = Target, StartTime = 2.5, StopTime = 300, Solver = "ode15s", RelativeTolerance = .0001 };
        var path = await creator.CreateAsync(settings, MatlabInstallation.ForRelease("R2011a"));
        Assert.Equal(Target, path);
        Assert.Equal("model output", File.ReadAllText(path));
        Assert.Contains("Henry''s Models", fake.Command);
        Assert.Contains("'StartTime', '2.5'", fake.Command);
        Assert.Contains("'StopTime', '300'", fake.Command);
        Assert.Contains("'Solver', 'ode15s'", fake.Command);
        Assert.Contains("'RelTol', '0.0001'", fake.Command);
        Assert.Contains("close_system", fake.Command);
        Assert.DoesNotContain("cd(", fake.Command);
        Assert.True(fake.Disposed);
        Assert.Empty(Directory.GetDirectories(folder, ".pdq-create-*"));
    }

    [Fact]
    public async Task ExistingModelIsNeverOverwrittenOrSentToMatlab()
    {
        Directory.CreateDirectory(folder); File.WriteAllText(Target, "keep original");
        var creator = new SimulinkAnalysisModelCreator(_ => throw new Exception("Must not connect"));
        await Assert.ThrowsAsync<IOException>(() => creator.CreateAsync(new() { ModelPath = Target }, MatlabInstallation.ForRelease("R2011a")));
        Assert.Equal("keep original", File.ReadAllText(Target));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MatlabErrorOrMissingOutputDoesNotPublishAFile(bool matlabError)
    {
        var fake = new Session { Error = matlabError ? "Simulink license unavailable" : "", WriteOutput = false };
        var creator = new SimulinkAnalysisModelCreator(_ => fake);
        var error = await Record.ExceptionAsync(() => creator.CreateAsync(new() { ModelPath = Target }, MatlabInstallation.ForRelease("R2011a")));
        Assert.NotNull(error);
        Assert.Contains(matlabError ? "license unavailable" : "did not produce", error.Message);
        Assert.False(File.Exists(Target));
        Assert.True(fake.Disposed);
    }

    [Fact]
    public async Task WrongMatlabReleaseIsRejectedBeforeCreatingAModel()
    {
        var fake = new Session { Release = "2025b" };
        var creator = new SimulinkAnalysisModelCreator(_ => fake);
        await Assert.ThrowsAsync<MatlabStageException>(() => creator.CreateAsync(new() { ModelPath = Target }, MatlabInstallation.ForRelease("R2011a")));
        Assert.Equal("", fake.Command);
        Assert.False(File.Exists(Target));
        Assert.True(fake.Disposed);
    }

    [Fact]
    public void DestinationUsesReleaseAppropriateFormatAndRejectsInvalidNames()
    {
        var oldRelease = MatlabInstallation.ForRelease("R2011a");
        var modern = MatlabInstallation.ForRelease("R2025b");
        var noExtension = Path.Combine(folder, "flight");
        Assert.Equal(noExtension + ".mdl", SimulinkAnalysisModelCreator.Destination(new() { ModelPath = noExtension }, oldRelease));
        Assert.Equal(noExtension + ".slx", SimulinkAnalysisModelCreator.Destination(new() { ModelPath = noExtension }, modern));
        Assert.Throws<ArgumentException>(() => SimulinkAnalysisModelCreator.Destination(new() { ModelPath = noExtension + ".slx" }, oldRelease));
        Assert.Throws<ArgumentException>(() => SimulinkAnalysisModelCreator.Destination(new() { ModelPath = Path.Combine(folder, "bad name.mdl") }, modern));
        Assert.Throws<ArgumentException>(() => SimulinkAnalysisModelCreator.Destination(new() { ModelPath = "relative.mdl" }, modern));
        Assert.Throws<ArgumentException>(() => SimulinkAnalysisModelCreator.Destination(new() { ModelPath = Target, StopTime = -1 }, oldRelease));
    }

    private sealed class Session : IMatlabSession
    {
        public string Release { get; init; } = "2011a";
        public string Error { get; init; } = "";
        public bool WriteOutput { get; init; } = true;
        public bool Disposed { get; private set; }
        public string Command { get; private set; } = "";
        public bool IsAttachedToExistingInstance => true;
        public string Execute(string command)
        {
            if (!command.Contains("new_system(")) return "";
            Command = command;
            if (WriteOutput)
            {
                var match = Regex.Match(command, @"save_system\([^,]+, '((?:''|[^'])*)'\)");
                Assert.True(match.Success, command);
                File.WriteAllText(match.Groups[1].Value.Replace("''", "'"), "model output");
            }
            return "";
        }
        public string GetCharArray(string variableName) => variableName == "pdq_release_check" ? Release : Error;
        public void Dispose() => Disposed = true;
    }
    public void Dispose() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
}

public sealed class SimulinkModelCreationLiveTests
{
    [SimulinkCreationLiveFact]
    [Trait("Category", "LiveMatlab")]
    public async Task InstalledMatlabCreatesAndReopensModelWithAnalysisSettings()
    {
        var release = Environment.GetEnvironmentVariable("PDQ_LIVE_SIMULINK_RELEASE")!;
        var selected = MatlabInstallation.ForRelease(release);
        selected.Validate();
        using var session = new MatlabComSession(allowLaunch: true, progId: selected.ProgId);
        var folder = Path.Combine(Path.GetTempPath(), "pdq-model-create-live-" + Guid.NewGuid().ToString("N"));
        var name = "pdqCreateSmoke_" + Guid.NewGuid().ToString("N");
        var extension = release == "R2011a" ? ".mdl" : ".slx";
        var settings = new SimulinkAnalysisSettings { ModelPath = Path.Combine(folder, name + extension),
            StartTime = 2.5, StopTime = 25, Solver = "ode45", RelativeTolerance = .0001 };
        try
        {
            var creator = new SimulinkAnalysisModelCreator(_ => new BorrowedSession(session));
            var file = await creator.CreateAsync(settings, selected);
            Assert.True(new FileInfo(file).Length > 0);
            var model = MatlabStageService.MatlabLiteral(name);
            session.Execute(MatlabStageService.BuildGuardedCommand(
                $"load_system({MatlabStageService.MatlabLiteral(file)}); " +
                $"pdq_smoke_start = get_param({model}, 'StartTime'); pdq_smoke_stop = get_param({model}, 'StopTime'); " +
                $"pdq_smoke_solver = get_param({model}, 'Solver'); pdq_smoke_tol = get_param({model}, 'RelTol'); close_system({model}, 0)"));
            Assert.Equal("", session.GetCharArray(MatlabStageService.ErrorSentinel));
            Assert.Equal("2.5", session.GetCharArray("pdq_smoke_start"));
            Assert.Equal("25", session.GetCharArray("pdq_smoke_stop"));
            Assert.Equal("ode45", session.GetCharArray("pdq_smoke_solver"));
            Assert.Equal("0.0001", session.GetCharArray("pdq_smoke_tol"));
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    private sealed class BorrowedSession(IMatlabSession session) : IMatlabSession
    {
        public bool IsAttachedToExistingInstance => session.IsAttachedToExistingInstance;
        public string Execute(string command) => session.Execute(command);
        public string GetCharArray(string variableName) => session.GetCharArray(variableName);
        public void Dispose() { }
    }
}

public sealed class SimulinkCreationLiveFactAttribute : FactAttribute
{
    public SimulinkCreationLiveFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PDQ_LIVE_SIMULINK_RELEASE")))
            Skip = "Set PDQ_LIVE_SIMULINK_RELEASE to R2011a or R2025b to exercise installed MATLAB.";
    }
}
