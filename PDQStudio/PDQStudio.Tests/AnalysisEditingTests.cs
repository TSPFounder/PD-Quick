using Microsoft.Data.Sqlite;
using PDQStudio.Services;

namespace PDQStudio.Tests;

public sealed class AnalysisEditingTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "AnalysisEdit-" + Guid.NewGuid().ToString("N"));
    private string Db => Path.Combine(folder, "app.db");

    [Theory]
    [InlineData(AnalysisModelType.Simulink)]
    [InlineData(AnalysisModelType.Mystran)]
    [InlineData(AnalysisModelType.FEMAP)]
    public void EditedSettingsSurviveReopeningWithoutCreatingAnotherAnalysis(AnalysisModelType type)
    {
        var store = new AnalysesStore(Db);
        var model = store.Create("a", "Original", "", type);
        var settings = new AnalysisSettings
        {
            Simulink = new() { ModelPath = @"F:\models\flight.slx", StartTime = 2, StopTime = 150, Solver = "ode15s", RelativeTolerance = 0.0001 },
            Mystran = new() { InputDeckPath = @"F:\models\spar.bdf", OutputDirectory = @"F:\results", TimeoutSeconds = 1200 },
            FEMAP = new() { ModelPath = @"F:\models\spar.modfem", AnalysisSetId = 7, OutputDirectory = @"F:\results" }
        };
        var saved = store.Update(model with { Name = "  Updated  ", Description = "O'Brien's revised analysis", Settings = settings });
        Assert.Equal(model.Id, saved.Id);
        Assert.Equal("Updated", saved.Name);
        Assert.Equal(saved, Assert.Single(new AnalysesStore(Db).Load("a")));
        Assert.Equal(settings, saved.Settings);
    }

    [Fact]
    public void MigratesExistingTableAndPreservesOldRows()
    {
        Directory.CreateDirectory(folder);
        using (var connection = new SqliteConnection($"Data Source={Db};Pooling=False"))
        {
            connection.Open();
            using var sql = connection.CreateCommand();
            sql.CommandText = """
                CREATE TABLE Analyses(Id TEXT PRIMARY KEY,ProjectId TEXT NOT NULL,Name TEXT NOT NULL,
                    Description TEXT NOT NULL,ModelType TEXT NOT NULL);
                INSERT INTO Analyses VALUES('old','a','Old model','Keep me','Simulink');
                """;
            sql.ExecuteNonQuery();
        }
        var store = new AnalysesStore(Db);
        var model = Assert.Single(store.Load("a"));
        Assert.Equal("Keep me", model.Description);
        Assert.Equal(new AnalysisSettings(), model.Settings);
        store.Update(model with { Settings = model.Settings with { Simulink = new() { StopTime = 50 } } });
        Assert.Equal(50, Assert.Single(store.Load("a")).Settings.Simulink.StopTime);
    }

    [Fact]
    public void UpdateCannotChangeAnotherProjectsAnalysisOrRecreateDeletedRow()
    {
        var store = new AnalysesStore(Db);
        var model = store.Create("a", "Original", "", AnalysisModelType.Mystran);
        Assert.Throws<InvalidOperationException>(() => store.Update(model with { ProjectId = "b", Name = "Wrong" }));
        Assert.Equal(model, Assert.Single(store.Load("a")));
        Assert.Empty(store.Load("b"));
        store.Remove("a", model.Id);
        Assert.Throws<InvalidOperationException>(() => store.Update(model));
        Assert.Empty(store.Load("a"));
    }

    [Fact]
    public void InvalidEditsDoNotChangeSavedData()
    {
        var store = new AnalysesStore(Db);
        var model = store.Create("a", "Original", "", AnalysisModelType.Simulink);
        Assert.Throws<ArgumentException>(() => store.Update(model with { Name = " " }));
        Assert.Throws<ArgumentException>(() => store.Update(model with { ModelType = (AnalysisModelType)999 }));
        Assert.Throws<ArgumentException>(() => store.Update(model with { Settings = new() { Simulink = new() { StartTime = 20, StopTime = 10 } } }));
        Assert.Throws<ArgumentException>(() => store.Update(model with { Settings = new() { Simulink = new() { RelativeTolerance = double.NaN } } }));
        Assert.Throws<ArgumentException>(() => store.Update(model with { ModelType = AnalysisModelType.Mystran, Settings = new() { Mystran = new() { TimeoutSeconds = 0 } } }));
        Assert.Throws<ArgumentException>(() => store.Update(model with { ModelType = AnalysisModelType.FEMAP, Settings = new() { FEMAP = new() { AnalysisSetId = 0 } } }));
        Assert.Equal(model, Assert.Single(store.Load("a")));
    }

    [Fact]
    public void ChangingTypePreservesOtherTypesSettings()
    {
        var store = new AnalysesStore(Db);
        var model = store.Create("a", "Original", "", AnalysisModelType.Simulink);
        model = store.Update(model with { Settings = new() { Simulink = new() { StopTime = 30 } } });
        var saved = store.Update(model with { ModelType = AnalysisModelType.FEMAP,
            Settings = model.Settings with { FEMAP = new() { AnalysisSetId = 8 } } });
        var loaded = Assert.Single(new AnalysesStore(Db).Load("a"));
        Assert.Equal(AnalysisModelType.FEMAP, loaded.ModelType);
        Assert.Equal(30, loaded.Settings.Simulink.StopTime);
        Assert.Equal(8, loaded.Settings.FEMAP.AnalysisSetId);
        Assert.Equal(saved.Id, loaded.Id);
    }

    public void Dispose() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
}
