using Microsoft.Data.Sqlite;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Tests;

public sealed class SystemsLibraryStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "PDQuickSystemsTests", Guid.NewGuid().ToString("N"));
    private string DatabasePath => Path.Combine(_folder, "PDQuick.db");

    [Theory]
    [InlineData(SE_System.SystemTypeEnum.SoS)]
    [InlineData(SE_System.SystemTypeEnum.SoI)]
    [InlineData(SE_System.SystemTypeEnum.Subsystem)]
    [InlineData(SE_System.SystemTypeEnum.ConfigurationItem)]
    [InlineData(SE_System.SystemTypeEnum.Other)]
    public void SystemSurvivesReopeningDatabase(SE_System.SystemTypeEnum type)
    {
        var store = new SystemsLibraryStore(DatabasePath);
        var system = new SE_System { Name = "  Pilot's Δ system  ", Description = "Line 1\n'); DROP TABLE SE_System; --", SystemType = type };
        store.SaveNew(system);
        var saved = Assert.Single(new SystemsLibraryStore(DatabasePath).Load());
        Assert.IsType<SE_System>(saved);
        Assert.False(string.IsNullOrWhiteSpace(saved.ID));
        Assert.Equal(system.ID, saved.ID);
        Assert.Equal("Pilot's Δ system", saved.Name);
        Assert.Equal(system.Description, saved.Description);
        Assert.Equal(type, saved.SystemType);
    }

    [Fact]
    public void InvalidInputDoesNotWriteARow()
    {
        var store = new SystemsLibraryStore(DatabasePath);
        Assert.Throws<ArgumentException>(() => store.SaveNew(new SE_System { Name = "  " }));
        Assert.Throws<ArgumentException>(() => store.SaveNew(new SE_System { Name = "Invalid", SystemType = (SE_System.SystemTypeEnum)999 }));
        Assert.Empty(store.Load());
    }

    [Fact]
    public void ReusedIdDoesNotOverwriteExistingSystem()
    {
        var store = new SystemsLibraryStore(DatabasePath);
        store.SaveNew(new SE_System { ID = "same", Name = "Original" });
        Assert.Throws<SqliteException>(() => store.SaveNew(new SE_System { ID = "same", Name = "Replacement" }));
        Assert.Equal("Original", Assert.Single(store.Load()).Name);
    }

    [Fact]
    public void InitializationPreservesOtherTablesAndExistingSystems()
    {
        var store = new SystemsLibraryStore(DatabasePath);
        Assert.Empty(store.Load());
        using (var connection = new SqliteConnection($"Data Source={DatabasePath};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "CREATE TABLE ExistingData(Value TEXT); INSERT INTO ExistingData VALUES ('keep');";
            command.ExecuteNonQuery();
        }
        store.SaveNew(new SE_System { Name = "Avionics" });
        Assert.Single(new SystemsLibraryStore(DatabasePath).Load());
        using var verify = new SqliteConnection($"Data Source={DatabasePath};Pooling=False");
        verify.Open();
        using var read = verify.CreateCommand();
        read.CommandText = "SELECT Value FROM ExistingData;";
        Assert.Equal("keep", read.ExecuteScalar());
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }
}
