using DWM.Shared.Configuration;
using Microsoft.Data.Sqlite;
using System.Text.Json;

namespace PDQStudio.Tests;
public sealed class ConfigurationStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "config-tests-" + Guid.NewGuid());
    private readonly ConfigurationStore _store;
    public ConfigurationStoreTests() { Directory.CreateDirectory(_root); _store = new(Path.Combine(_root, "app.db")); }
    public void Dispose() { SqliteConnection.ClearAllPools(); Directory.Delete(_root, true); }
    private ConfigurationDocument Ready()
    {
        File.WriteAllText(Path.Combine(_root, "model.slx"), "model-v1");
        var d = _store.Load("project-a"); d.Workspace = _root;
        d.Models.Add(new() { Name = "Flight", Path = "model.slx", ToolVersion = "MATLAB R2025b" });
        d = _store.Save(d, "test"); _store.RecordRevisions(d); return d;
    }
    [Fact] public void RejectsStaleProposalsWithoutOverwriting()
    {
        var first = _store.Load("p"); var stale = _store.Load("p");
        first = _store.Save(first, "agent-a");
        Assert.Throws<InvalidOperationException>(() => _store.Save(stale, "agent-b"));
        Assert.Equal(1, _store.Load("p").Revision);
    }
    [Fact] public void ChangedFilesRequireNewRevision()
    {
        var d = Ready(); Assert.DoesNotContain(_store.Validate(d), i => i.Severity == "Error");
        File.WriteAllText(Path.Combine(_root, "model.slx"), "model-v2");
        Assert.Contains(_store.Validate(d), i => i.Message.Contains("changed model"));
        _store.RecordRevisions(d); Assert.DoesNotContain(_store.Validate(d), i => i.Severity == "Error");
        using var c = new SqliteConnection("Data Source=" + _store.DatabasePath); c.Open(); using var q = c.CreateCommand();
        q.CommandText = "SELECT COUNT(*) FROM CM_ModelRevisions"; Assert.Equal(2L, q.ExecuteScalar());
        _store.RecordRevisions(d); Assert.Equal(2L, q.ExecuteScalar());
    }
    [Fact] public void BaselinePreservesFilesAndConsistentDatabaseAndDetectsTampering()
    {
        var d = Ready(); var b = _store.CreateBaseline(d, "v1", Path.Combine(_root, "baselines"));
        ConfigurationStore.VerifyBaseline(b);
        using (var c = new SqliteConnection("Pooling=False;Data Source=" + Path.Combine(b.Directory, "database.sqlite")))
        { c.Open(); using var q = c.CreateCommand(); q.CommandText = "PRAGMA integrity_check"; Assert.Equal("ok", q.ExecuteScalar()); }
        File.WriteAllText(Path.Combine(_root, "model.slx"), "new working content"); ConfigurationStore.VerifyBaseline(b);
        File.WriteAllText(Path.Combine(b.Directory, "models", d.Models[0].Id, "model.slx"), "tampered");
        Assert.Throws<InvalidDataException>(() => ConfigurationStore.VerifyBaseline(b));
    }
    [Fact] public void MissingFilesPreventBaselinePublication()
    {
        var d = Ready(); File.Delete(Path.Combine(_root, "model.slx"));
        Assert.Contains(_store.Validate(d), i => i.Severity == "Error");
        Assert.ThrowsAny<Exception>(() => _store.CreateBaseline(d, "broken", Path.Combine(_root, "baselines")));
        Assert.Empty(_store.Baselines(d.ProjectId));
    }
    [Fact] public void RequiredRunsMustMatchCurrentInputsAndReports()
    {
        var d = Ready(); d.RequiredChecks.Add("hover"); d = _store.Save(d, "test");
        Assert.Contains(_store.Validate(d), i => i.Model == "hover" && i.Severity == "Error");
        var token = _store.InputFingerprint(d); var report = Path.Combine(_root, "hover.txt"); File.WriteAllText(report, "passed");
        _store.RecordRun(d, "hover", "R2025b", true, report, token);
        Assert.DoesNotContain(_store.Validate(d), i => i.Severity == "Error");
        var b = _store.CreateBaseline(d, "tested", Path.Combine(_root, "baselines"));
        var manifest = JsonSerializer.Deserialize<BaselineManifest>(File.ReadAllText(Path.Combine(b.Directory, "manifest.json")))!;
        Assert.Single(manifest.Runs); Assert.True(File.Exists(Path.Combine(b.Directory, manifest.Runs[0].ReportPath)));
        File.WriteAllText(report, "edited"); Assert.Contains(_store.Validate(d), i => i.Message.Contains("report"));
        File.WriteAllText(Path.Combine(_root, "model.slx"), "v2");
        Assert.Throws<InvalidOperationException>(() => _store.RecordRun(d, "hover", "R2025b", true, report, token));
    }
    [Fact] public void ParameterAndExternalVersionErrorsAreReported()
    {
        var d = Ready(); d.Models[0].ExternalProjectId = "fusion-project";
        d.Parameters.Add(new() { Name = "mass", Value = "2", Unit = "kg", CoordinateSystem = "body" });
        d.Models[0].ParameterValues["mass"] = "3|kg|body"; d = _store.Save(d, "test"); _store.RecordRevisions(d);
        Assert.Contains(_store.Validate(d), i => i.Message.Contains("mismatch"));
        Assert.Contains(_store.Validate(d), i => i.Message.Contains("document ID"));
    }
    [Fact] public void DiscoveryIsProjectScopedAndDetectsReferenceDrift()
    {
        var d = Ready();
        using var c = new SqliteConnection("Data Source=" + _store.DatabasePath); c.Open(); using var q = c.CreateCommand();
        q.CommandText = "CREATE TABLE FEMAP(Id TEXT,ProjectId TEXT,Name TEXT,Path TEXT); INSERT INTO FEMAP VALUES('a','project-a','Deck','deck.dat'),('b','project-b','Other','other.dat');"; q.ExecuteNonQuery();
        Assert.Contains(_store.Validate(d), i => i.Message.Contains("not registered"));
        _store.Discover(d); _store.Discover(d); Assert.Equal(2, d.Models.Count); Assert.DoesNotContain(d.Models, m => m.Name == "Other");
        d = _store.Save(d, "test");
        q.CommandText = "UPDATE FEMAP SET Path='renamed.dat' WHERE Id='a'"; q.ExecuteNonQuery();
        Assert.Contains(_store.Validate(d), i => i.Message.Contains("differs"));
    }
    [Fact] public void FolderCaptureOmitsGeneratedCachesAndRejectsNestedOutput()
    {
        var folder = Path.Combine(_root, "ue"); Directory.CreateDirectory(Path.Combine(folder, "Intermediate"));
        File.WriteAllText(Path.Combine(folder, "drone.uproject"), "{}"); File.WriteAllText(Path.Combine(folder, "Intermediate", "temp"), "cache");
        var d = _store.Load("ue"); d.Models.Add(new() { Name = "UE", Path = folder, ToolVersion = "UE5.8" }); d = _store.Save(d, "test"); _store.RecordRevisions(d);
        Assert.Single(ConfigurationStore.Scan(d, d.Models[0]));
        Assert.Throws<IOException>(() => _store.CreateBaseline(d, "v1", Path.Combine(folder, "baselines")));
    }
    [Fact] public void FutureSchemasAreRejected()
    { Assert.Throws<InvalidDataException>(() => ConfigurationJson.Parse("{\"SchemaVersion\":99}")); }

    [Fact] public void ConcurrentProposalsHaveOneWinner()
    {
        var original = Ready(); var successes = 0; var conflicts = 0;
        Parallel.For(0, 4, i =>
        {
            var proposed = ConfigurationJson.Parse(ConfigurationJson.Serialize(original));
            try { _store.Save(proposed, "agent-" + i); Interlocked.Increment(ref successes); }
            catch (InvalidOperationException) { Interlocked.Increment(ref conflicts); }
        });
        Assert.Equal(1, successes); Assert.Equal(3, conflicts);
    }
    [Fact] public void BackupIncludesCommittedWalData()
    {
        var d = Ready();
        using var writer = new SqliteConnection("Pooling=False;Data Source=" + _store.DatabasePath); writer.Open();
        using var cmd = writer.CreateCommand();
        cmd.CommandText = "PRAGMA journal_mode=WAL; CREATE TABLE Requirements(Id TEXT,ProjectId TEXT,Name TEXT); INSERT INTO Requirements VALUES('r1','project-a','Hover');"; cmd.ExecuteNonQuery();
        var b = _store.CreateBaseline(d, "wal", Path.Combine(_root, "baselines"));
        ConfigurationStore.VerifyBaseline(b);
        using var snapshot = new SqliteConnection("Pooling=False;Data Source=" + Path.Combine(b.Directory, "database.sqlite")); snapshot.Open();
        using var read = snapshot.CreateCommand(); read.CommandText = "SELECT Name FROM Requirements WHERE Id='r1'";
        Assert.Equal("Hover", read.ExecuteScalar());
    }
    [Fact] public void ChangedDatabaseRecordsInvalidateRunEvidence()
    {
        var d = Ready(); var token = _store.InputFingerprint(d);
        using var c = new SqliteConnection("Data Source=" + _store.DatabasePath); c.Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "CREATE TABLE Missions(MissionID TEXT,ProjectId TEXT,MissionName TEXT); INSERT INTO Missions VALUES('m1','project-a','Hover');"; cmd.ExecuteNonQuery();
        Assert.NotEqual(token, _store.InputFingerprint(d));
    }
    [Fact] public void CorruptedManifestFailsVerification()
    {
        var d = Ready(); var b = _store.CreateBaseline(d, "v1", Path.Combine(_root, "baselines"));
        File.AppendAllText(Path.Combine(b.Directory, "manifest.json"), " ");
        Assert.Throws<InvalidDataException>(() => ConfigurationStore.VerifyBaseline(b));
    }
}
