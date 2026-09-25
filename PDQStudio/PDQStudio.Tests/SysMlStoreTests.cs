using PDQStudio.Services;
namespace PDQStudio.Tests;
public sealed class SysMlStoreTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "SysMl-" + Guid.NewGuid().ToString("N"));
    private string Db => Path.Combine(folder, "app.db");
    private static void SaveTestProject(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "<test-project/>");
    }
    [Fact]
    public void SavedProjectRoundTripsAndIsScopedToItsParent()
    {
        var store = new SysMlStore(Db);
        var saved = store.Create("a", "  O'Brien SysML  ", "Requirements", SaveTestProject);
        Assert.Equal(saved, Assert.Single(new SysMlStore(Db).Load("a")));
        Assert.Equal("O'Brien SysML", saved.Name);
        Assert.True(File.Exists(saved.UModelProjectPath));
        Assert.Equal(".ump", Path.GetExtension(saved.UModelProjectPath));
        Assert.Empty(store.Load("b"));
    }
    [Fact]
    public void DuplicateNamesHaveIndependentFilesAndIds()
    {
        var store = new SysMlStore(Db);
        var first = store.Create("a", "../Model", null, SaveTestProject);
        var second = store.Create("a", "../Model", null, SaveTestProject);
        Assert.NotEqual(first.Id, second.Id);
        Assert.NotEqual(first.UModelProjectPath, second.UModelProjectPath);
        Assert.StartsWith(Path.Combine(folder, "UModelProjects"), first.UModelProjectPath);
        Assert.Equal("", first.Description);
        Assert.Equal(2, store.Load("a").Count);
    }
    [Fact]
    public void NativeFailureDoesNotLeaveARecord()
    {
        var store = new SysMlStore(Db);
        Assert.Throws<InvalidOperationException>(() => store.Create("a", "Failed", "", _ => throw new IOException("Save failed")));
        Assert.Empty(store.Load("a"));
    }
    [Fact]
    public void MissingOrEmptyNativeFileDoesNotLeaveARecord()
    {
        var store = new SysMlStore(Db);
        Assert.Throws<InvalidOperationException>(() => store.Create("a", "Missing", "", _ => {}));
        Assert.Throws<InvalidOperationException>(() => store.Create("a", "Empty", "", path => {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "");
        }));
        Assert.Empty(store.Load("a"));
    }
    [Fact]
    public void InvalidInputNeverCallsNativeCreator()
    {
        var store = new SysMlStore(Db);
        bool called = false;
        Assert.Throws<ArgumentException>(() => store.Create(" ", "Model", "", _ => called = true));
        Assert.Throws<ArgumentException>(() => store.Create("a", " ", "", _ => called = true));
        Assert.False(called);
        Assert.Empty(store.Load("a"));
    }
    public void Dispose()
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
    }
}
