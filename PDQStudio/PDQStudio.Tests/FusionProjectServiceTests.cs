using System.Text;
using System.Text.Json;
using CAD.Scripting;
using DWM.Shared.Tooling.Cad;

namespace PDQStudio.Tests;

public sealed class FusionProjectServiceTests
{
    private sealed class Runner : ICADScriptRunner
    {
        public ScriptLanguage Language => ScriptLanguage.Python;
        public GeneratedPackage? Package;
        public ScriptResult Reply = new() { Success = true, Output = """{"id":"project-1","name":"Wing","hub":"Engineering"}""" };
        public Exception? Failure;
        public Task<ScriptResult> ExecuteAsync(GeneratedPackage package, CancellationToken ct = default)
        {
            Package = package;
            if (Failure is not null) throw Failure;
            return Task.FromResult(Reply);
        }
    }

    [Fact]
    public async Task UserTextIsEncodedAndDescriptionSurvivesQuotesNewlinesAndUnicode()
    {
        var runner = new Runner();
        var name = "  O'Brien \"Wing\"  ";
        var description = "Δ design\n'); raise Exception('injection')";
        var result = await new FusionProjectService(runner).CreateAsync(name, description);
        Assert.Equal("project-1", result.Id);
        Assert.Equal("Engineering", result.Hub);
        var source = runner.Package!.EntrySource;
        var encoded = source.Split("b64decode('")[1].Split("'")[0];
        using var payload = JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(encoded)));
        Assert.Equal(name.Trim(), payload.RootElement.GetProperty("name").GetString());
        Assert.Equal(description, payload.RootElement.GetProperty("description").GetString());
        Assert.DoesNotContain(description, source);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \r\n")]
    public async Task BlankNameNeverContactsFusion(string name)
    {
        var runner = new Runner();
        await Assert.ThrowsAsync<ArgumentException>(() => new FusionProjectService(runner).CreateAsync(name, ""));
        Assert.Null(runner.Package);
    }

    [Fact]
    public async Task FusionFailureIsNotReportedAsSuccess()
    {
        var runner = new Runner { Reply = new() { Success = false, Error = "Permission denied" } };
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => new FusionProjectService(runner).CreateAsync("Wing", ""));
        Assert.Contains("Permission denied", ex.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("""{"id":"","name":"Wing","hub":"Engineering"}""")]
    public async Task MissingReceiptReportsUncertainOutcome(string output)
    {
        var runner = new Runner { Reply = new() { Success = true, Output = output } };
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => new FusionProjectService(runner).CreateAsync("Wing", ""));
        Assert.Contains("may have been created", ex.Message);
    }

    [Fact]
    public async Task UnavailableBridgeExplainsHowToConnect()
    {
        var runner = new Runner { Failure = new HttpRequestException("refused") };
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => new FusionProjectService(runner).CreateAsync("Wing", ""));
        Assert.Contains("enable the DWM Fusion add-in", ex.Message);
    }

    [Fact]
    public async Task TimeoutDoesNotAutomaticallyRetryCreation()
    {
        var runner = new Runner { Failure = new TaskCanceledException() };
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => new FusionProjectService(runner).CreateAsync("Wing", ""));
        Assert.Contains("may have been created", ex.Message);
    }
}
