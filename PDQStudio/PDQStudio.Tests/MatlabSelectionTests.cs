using DWM.Shared.Matlab;
namespace PDQStudio.Tests;
public sealed class MatlabSelectionTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "pdq-matlab-" + Guid.NewGuid());
    [Fact] public void ExistingProjectsDefaultTo2011a()
    {
        var selection = new MatlabSelectionStore(root).Load("old-project");
        Assert.Equal("R2011a", selection.Release);
        Assert.Equal("Matlab.Application.7.12", selection.ProgId);
    }
    [Fact] public void ReleasesUseSeparateComRegistrations()
    {
        Assert.Equal("Matlab.Application.25.2", MatlabInstallation.ForRelease("R2025b").ProgId);
        Assert.Throws<ArgumentException>(() => MatlabInstallation.ForRelease("R2099a"));
    }
    [Fact] public void SelectionPersistsWithoutChangingOtherProjects()
    {
        Directory.CreateDirectory(root);
        var executable = Path.Combine(root, "matlab.exe");
        File.WriteAllText(executable, "test fixture");
        var store = new MatlabSelectionStore(root);
        store.Save("new-project", new MatlabInstallation("R2025b", executable));
        Assert.Equal("R2025b", new MatlabSelectionStore(root).Load("new-project").Release);
        Assert.Equal(executable, store.Load("new-project").ExecutablePath);
        Assert.Equal("R2011a", store.Load("old-project").Release);
    }
    [Fact] public void MissingExecutableIsRejectedInsteadOfFallingBack()
    {
        Assert.Throws<FileNotFoundException>(() => new MatlabSelectionStore(root).Save("x",
            new MatlabInstallation("R2025b", Path.Combine(root, "missing.exe"))));
    }
    public void Dispose() { if (Directory.Exists(root)) Directory.Delete(root, true); }
}