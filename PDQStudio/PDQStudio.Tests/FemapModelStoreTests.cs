using Microsoft.Data.Sqlite;
using PDQStudio.Services;

namespace PDQStudio.Tests;

public sealed class FemapModelStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "FemapStore-" + Guid.NewGuid());
    private string Db => Path.Combine(_folder, "app.db");
    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    [Fact]
    public void SaveMakesOneModelCurrentWithoutMixingProjects()
    {
        var store = new FemapModelStore(Db);
        var first = store.SaveAsCurrent("a", "First", Path.Combine(_folder, "first.modfem"));
        var second = store.SaveAsCurrent("a", "Second", Path.Combine(_folder, "second.modfem"));
        store.SaveAsCurrent("b", "Other", Path.Combine(_folder, "other.modfem"));
        Assert.Equal(second.Path, store.LoadCurrent("a")!.Path);
        Assert.Equal("Other", store.LoadCurrent("b")!.Name);
        using var connection = new SqliteConnection($"Data Source={Db};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM FEMAP WHERE ProjectId='a' AND IsCurrent=1";
        Assert.Equal(1L, command.ExecuteScalar());
        Assert.NotEqual(first.Path, store.LoadCurrent("a")!.Path);
    }

    [Fact]
    public void SamePathUpdatesNameAndRemainsSingleRow()
    {
        var path = Path.Combine(_folder, "model.modfem");
        var store = new FemapModelStore(Db);
        store.SaveAsCurrent("p", "Old", path);
        store.SaveAsCurrent("p", "New", path);
        Assert.Equal("New", store.LoadCurrent("p")!.Name);
        using var connection = new SqliteConnection($"Data Source={Db};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand(); command.CommandText = "SELECT COUNT(*) FROM FEMAP";
        Assert.Equal(1L, command.ExecuteScalar());
    }

    [Fact]
    public void InvalidValuesAreRejected()
    {
        var store = new FemapModelStore(Db);
        Assert.Throws<ArgumentException>(() => store.SaveAsCurrent("p", " ", @"C:\model.modfem"));
        Assert.Throws<ArgumentException>(() => store.SaveAsCurrent("p", "Model", "relative.modfem"));
        Assert.Throws<ArgumentException>(() => store.LoadCurrent(" "));
    }
}
