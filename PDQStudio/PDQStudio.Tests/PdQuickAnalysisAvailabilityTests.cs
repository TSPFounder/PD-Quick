using Microsoft.Data.Sqlite;
using PDQStudio.Services;

namespace PDQStudio.Tests;

public sealed class PdQuickAnalysisAvailabilityTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "PdQuickAnalysis-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void OnlyGeneralAnalysisTypesAreAvailable()
    {
        Assert.Equal(new[] { "Simulink", "Mystran", "FEMAP" }, Enum.GetNames<AnalysisModelType>());
    }

    [Fact]
    public void ExistingRocketSimRowsRemainIntactAndDoNotPreventLoadingSupportedAnalyses()
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "legacy.db");
        const string settings = "{\"SPP\":{\"InputDeckPath\":\"original.dat\"}}";
        using (var db = new SqliteConnection($"Data Source={path};Pooling=False"))
        {
            db.Open();
            using var sql = db.CreateCommand();
            sql.CommandText = """
                CREATE TABLE Analyses(Id TEXT PRIMARY KEY, ProjectId TEXT NOT NULL, Name TEXT NOT NULL,
                    Description TEXT NOT NULL, ModelType TEXT NOT NULL, SettingsJson TEXT NOT NULL DEFAULT '{}');
                INSERT INTO Analyses VALUES('spp','a','SPP model','','SPP',$settings);
                INSERT INTO Analyses VALUES('md','a','Datcom model','','MissileDatcom','{}');
                """;
            sql.Parameters.AddWithValue("$settings", settings);
            sql.ExecuteNonQuery();
        }
        var store = new AnalysesStore(path);
        var supported = store.Create("a", "Supported", "", AnalysisModelType.Simulink);
        Assert.Equal(supported, Assert.Single(store.Load("a")));
        store.Update(supported with { Description = "Updated" });
        using var verify = new SqliteConnection($"Data Source={path};Pooling=False");
        verify.Open();
        using var check = verify.CreateCommand();
        check.CommandText = "SELECT SettingsJson FROM Analyses WHERE Id='spp'";
        Assert.Equal(settings, (string?)check.ExecuteScalar());
        check.CommandText = "SELECT COUNT(*) FROM Analyses";
        Assert.Equal(3L, (long)check.ExecuteScalar()!);
    }

    public void Dispose() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
}
