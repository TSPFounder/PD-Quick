using System.IO.Compression;
using System.Text.Json;
using DWM.Shared.Visualization;
using Microsoft.Data.Sqlite;
using PDQStudio.Models;
using PDQStudio.Services;

public sealed class VisualizationPackageTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "viz-" + Guid.NewGuid());
    public VisualizationPackageTests() => Directory.CreateDirectory(folder);
    public void Dispose() => Directory.Delete(folder, true);
    private string PathTo(string name) => Path.Combine(folder, name);
    private static VisualizationSnapshot Snapshot(params VisualizationAsset[] assets) => new(new("p", "Vehicle", "Project snapshot", "2.1", "Test app"),
        [new("body", "Vehicle body", "Design", "3.0", new Dictionary<string, object?> { ["Mass"] = JsonSerializer.SerializeToElement(12.5) }) { Parameters = [new("length", 4.2, "m")] }], [], assets, [new("analysis", "Performance", "Simulink", "")]);
    private static object? Scalar(string file, string sql)
    {
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString()); db.Open();
        using var command = db.CreateCommand(); command.CommandText = sql; return command.ExecuteScalar();
    }

    [Fact]
    public void GeneralPackagePreservesIdentityUnitsProvenanceAndPortableFiles()
    {
        var model = PathTo("vehicle.step"); File.WriteAllText(model, "model bytes");
        var csv = PathTo("run.csv"); File.WriteAllText(csv, "Time[s],Thrust[N],Temperature[K]\n0,100,300\n1,110,305\n");
        var destination = PathTo("project.dwmviz.zip");
        var result = new VisualizationPackageExporter().Export(destination, Snapshot(new VisualizationAsset("body", model, "Visual model")), [new(csv, "body", "analysis", "run-17")]);
        Assert.Equal(1, result.Blocks); Assert.Equal(1, result.ResultSources);
        using var zip = ZipFile.OpenRead(destination);
        Assert.Contains(zip.Entries, e => e.FullName == "README.md");
        Assert.All(zip.Entries, e => { Assert.False(e.FullName.StartsWith('/')); Assert.DoesNotContain("../", e.FullName); });
        zip.GetEntry("world.db")!.ExtractToFile(PathTo("read.db"));
        Assert.Equal("p", Scalar(PathTo("read.db"), "SELECT WorldId FROM WorldInfo"));
        Assert.Equal("2.1", Scalar(PathTo("read.db"), "SELECT ProjectVersion FROM WorldInfo"));
        Assert.Equal("run-17", Scalar(PathTo("read.db"), "SELECT AnalysisVersion FROM ResultSources"));
        Assert.Equal("N", Scalar(PathTo("read.db"), "SELECT Unit FROM ResultChannels WHERE Channel='Thrust'"));
        Assert.Equal(12.5, Scalar(PathTo("read.db"), "SELECT Value FROM Parameters WHERE Name='Mass'"));
        Assert.Equal("m", Scalar(PathTo("read.db"), "SELECT Unit FROM Parameters WHERE Name='parameter:length'"));
        Assert.Equal(4L, Scalar(PathTo("read.db"), "SELECT count(*) FROM ResultSamples"));
        Assert.Equal(0L, Scalar(PathTo("read.db"), "SELECT count(*) FROM SimSamples"));
        var assetPath = (string)Scalar(PathTo("read.db"), "SELECT AssetPath FROM AssetBindings")!;
        Assert.StartsWith("assets/", assetPath); Assert.NotNull(zip.GetEntry(assetPath));
        using var reader = new StreamReader(zip.GetEntry(assetPath)!.Open()); Assert.Equal("model bytes", reader.ReadToEnd());
        using var manifest = JsonDocument.Parse(zip.GetEntry("manifest.json")!.Open());
        Assert.Equal("DWM Visualization Package", manifest.RootElement.GetProperty("Format").GetString());
        Assert.Equal(64, manifest.RootElement.GetProperty("Results")[0].GetProperty("Sha256").GetString()!.Length);
    }

    [Fact]
    public void MetadataExportReportsMissingExternalAndEngineReferencesWithoutFakeSamples()
    {
        var model = PathTo("model.step"); File.WriteAllText(model, "existing");
        var destination = PathTo("metadata.zip");
        var result = new VisualizationPackageExporter().Export(destination, Snapshot(new VisualizationAsset("body", model, "model"), new("body", PathTo("missing.obj"), "model"), new("body", "/Game/Vehicles/Body", "visual")), [], false);
        Assert.Contains(result.Warnings, w => w.Contains("Missing")); Assert.Contains(result.Warnings, w => w.Contains("not included"));
        using var zip = ZipFile.OpenRead(destination); zip.GetEntry("world.db")!.ExtractToFile(PathTo("read.db"));
        Assert.Equal(0L, Scalar(PathTo("read.db"), "SELECT count(*) FROM ResultSamples"));
        Assert.Equal(0L, Scalar(PathTo("read.db"), "SELECT count(*) FROM SimSamples"));
        Assert.Equal(1L, Scalar(PathTo("read.db"), "SELECT count(*) FROM AssetBindings WHERE Status='Missing'"));
        Assert.Equal(1L, Scalar(PathTo("read.db"), "SELECT count(*) FROM AssetBindings WHERE Status='External'"));
        Assert.DoesNotContain(zip.Entries, e => e.FullName.StartsWith("assets/"));
    }

    [Theory]
    [InlineData("Time[s],Thrust[N]\n0,1\n0,2\n")]
    [InlineData("Time[s],Thrust[N]\n0,NaN\n")]
    [InlineData("Time[ms],Thrust[N]\n0,1\n")]
    [InlineData("Time[s],Thrust[N]\n0,1,2\n")]
    [InlineData("Time[s],Thrust[N]\n")]
    public void InvalidResultsLeaveExistingDestinationAndSourcesUnchanged(string text)
    {
        var csv = PathTo("run.csv"); File.WriteAllText(csv, text); var destination = PathTo("existing.zip"); File.WriteAllText(destination, "keep existing");
        Assert.ThrowsAny<Exception>(() => new VisualizationPackageExporter().Export(destination, Snapshot(), [new(csv, "body", "analysis", "run")]));
        Assert.Equal("keep existing", File.ReadAllText(destination)); Assert.Equal(text, File.ReadAllText(csv));
        Assert.DoesNotContain(Directory.GetFiles(folder), p => p.EndsWith(".tmp") || p.EndsWith(".db"));
    }

    [Fact]
    public void RotationAdapterRequiresExplicitUnitsAndKeepsAllSourcesSeparate()
    {
        var csv = PathTo("rotation.csv"); File.WriteAllText(csv, "Time[s],Position[rad],Velocity[rad/s]\n0,0,1\n1,1,1\n");
        new VisualizationPackageExporter().Export(PathTo("rotation.zip"), Snapshot(), [new(csv, "body", "analysis", "v1"), new(csv, "body", "analysis", "v2")]);
        using var zip = ZipFile.OpenRead(PathTo("rotation.zip")); zip.GetEntry("world.db")!.ExtractToFile(PathTo("read.db"));
        Assert.Equal(2L, Scalar(PathTo("read.db"), "SELECT count(*) FROM SimSamples"));
        Assert.Equal(2L, Scalar(PathTo("read.db"), "SELECT count(*) FROM ResultSources"));
        Assert.Equal(8L, Scalar(PathTo("read.db"), "SELECT count(*) FROM ResultSamples"));
    }

    [Fact]
    public void SnapshotReadsOnlySelectedProjectAndDoesNotMigrateSourceDatabase()
    {
        var source = PathTo("source.db");
        using (var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = source, Pooling = false }.ToString()))
        {
            db.Open(); using var c = db.CreateCommand(); c.CommandText = """
                CREATE TABLE SE_System(ID TEXT,Name TEXT,Version TEXT,ParametersJson TEXT);
                CREATE TABLE ProjectSystem(ProjectId TEXT,SystemId TEXT);
                CREATE TABLE Designs(Id TEXT,ProjectId TEXT,Name TEXT,Version TEXT,FilePath TEXT,Mass REAL);
                CREATE TABLE Analyses(Id TEXT,ProjectId TEXT,Name TEXT,ModelType TEXT,SettingsJson TEXT);
                INSERT INTO SE_System VALUES('s1','Selected system','1','[{"Name":"length","Value":4.2,"MyUnits":{"SymbolName":"m"}}]'),('s2','Other system','1','[]');
                INSERT INTO ProjectSystem VALUES('p','s1'),('other','s2');
                INSERT INTO Designs VALUES('d1','p','Selected design','2','','12.0'),('d2','other','Other design','1','','99');
                INSERT INTO Analyses VALUES('a1','p','Selected analysis','Simulink','{}'),('a2','other','Other analysis','SPP','{}');
                """; c.ExecuteNonQuery();
        }
        var before = File.ReadAllBytes(source);
        var snapshot = VisualizationProjectSnapshot.Load(new WorldProject { WorldId = "p", Name = "My project", Version = "7" }, "Test", source);
        Assert.Equal(3, snapshot.Blocks.Count); Assert.DoesNotContain(snapshot.Blocks, b => b.Name.StartsWith("Other"));
        Assert.Single(snapshot.Analyses); Assert.Equal("7", snapshot.Project.Version);
        Assert.Equal("m", Assert.Single(snapshot.Blocks.Single(b => b.Id == "system:s1").Parameters).Unit);
        Assert.Equal(before, File.ReadAllBytes(source));
    }

    [Fact]
    public void ResultBindingsAndDestinationCannotEscapeTheSelectedSnapshot()
    {
        var csv = PathTo("input.csv"); File.WriteAllText(csv, "Time[s],x[m]\n0,1\n");
        Assert.Throws<ArgumentException>(() => new VisualizationPackageExporter().Export(PathTo("bad.zip"), Snapshot(), [new(csv, "other-project-block", "analysis", "1")]));
        Assert.Throws<ArgumentException>(() => new VisualizationPackageExporter().Export(csv, Snapshot(), [new(csv, "body", "analysis", "1")]));
        Assert.Equal("Time[s],x[m]\n0,1\n", File.ReadAllText(csv));
    }
}
