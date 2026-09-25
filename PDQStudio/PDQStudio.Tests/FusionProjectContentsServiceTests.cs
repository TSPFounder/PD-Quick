using CAD.Scripting;
using DWM.Shared.Tooling.Cad;

namespace PDQStudio.Tests;
public sealed class FusionProjectContentsServiceTests
{
    private sealed class Runner : ICADScriptRunner
    {
        public ScriptLanguage Language => ScriptLanguage.Python;
        public int Calls;
        public GeneratedPackage? Package;
        public ScriptResult Reply = new() { Success = true, Output = "{\"ok\":true}" };
        public Task<ScriptResult> ExecuteAsync(GeneratedPackage package, CancellationToken ct = default)
        { Calls++; Package = package; return Task.FromResult(Reply); }
    }

    [Fact]
    public async Task DrawingRequiresSourceBeforeContactingFusion()
    {
        var runner = new Runner();
        await Assert.ThrowsAsync<ArgumentException>(() => new FusionProjectContentsService(runner).NewAsync("project", "Drawing"));
        Assert.Equal(0, runner.Calls);
    }

    [Fact]
    public async Task UnsupportedTypeIsRejectedWithoutContactingFusion()
    {
        var runner = new Runner();
        await Assert.ThrowsAsync<ArgumentException>(() => new FusionProjectContentsService(runner).NewAsync("project", "Invalid"));
        Assert.Equal(0, runner.Calls);
    }

    [Theory]
    [InlineData("Part")]
    [InlineData("Assembly")]
    [InlineData("Hybrid")]
    [InlineData("Electronics")]
    [InlineData("Drawing")]
    [InlineData("Electronics Library")]
    public async Task SupportedWorkflowRequiresConfirmedDispatch(string type)
    {
        var runner = new Runner();
        await new FusionProjectContentsService(runner).NewAsync("project", type, "source");
        Assert.Equal(1, runner.Calls);
        runner.Reply = new() { Success = true, Output = "{\"ok\":false}" };
        await Assert.ThrowsAsync<InvalidOperationException>(() => new FusionProjectContentsService(runner).NewAsync("project", type, "source"));
    }

    [Fact]
    public async Task ListPreservesFileIdentityTypeAndFolder()
    {
        var runner = new Runner { Reply = new() { Success = true, Output = """
            {"Files":[{"Id":"file-a","Name":"Arm","Type":"Part","Folder":"Project/Subfolder","Extension":"f3d","Note":""},
            {"Id":"file-b","Name":"Arm","Type":"Drawing","Folder":"Project/Drawings","Extension":"f2d","Note":""}]}
            """ } };
        var result = await new FusionProjectContentsService(runner).ListAsync("project");
        Assert.Equal(2, result.Files.Count);
        Assert.Equal("file-b", result.Files[1].Id);
        Assert.Equal("Drawing", result.Files[1].Type);
        Assert.Equal("Project/Drawings", result.Files[1].Folder);
    }

    [Fact]
    public async Task NativeFailureIsShownInsteadOfSuccess()
    {
        var runner = new Runner { Reply = new() { Success = false, Error = "Source unavailable" } };
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => new FusionProjectContentsService(runner).OpenFileAsync("project", "missing"));
        Assert.Equal("Source unavailable", ex.Message);
    }
}
