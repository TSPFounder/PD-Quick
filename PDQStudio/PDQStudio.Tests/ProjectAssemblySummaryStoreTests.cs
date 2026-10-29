using Microsoft.Data.Sqlite;
using PDQStudio.Services;

namespace PDQStudio.Tests;

public sealed class ProjectAssemblySummaryStoreTests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), "project-assembly-summary-" + Guid.NewGuid().ToString("N"));
    public ProjectAssemblySummaryStoreTests() => Directory.CreateDirectory(dir);

    [Fact]
    public void ReadsOnlyLinkedDesignSummariesAndBothComponentFormats()
    {
        var file = Path.Combine(dir, "test.db");
        using (var db = new SqliteConnection("Data Source=" + file + ";Pooling=False"))
        {
            db.Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE Designs(Id TEXT, ProjectId TEXT);
                CREATE TABLE CAD_Assembly(RecordId TEXT, ProjectId TEXT, DesignId TEXT, DisplayName TEXT, DataJson TEXT);
                INSERT INTO Designs VALUES ('d1','p'),('d2','p'),('foreign','other');
                INSERT INTO CAD_Assembly VALUES
                  ('a1','p','d1','Parent','{"MyComponents":{"$values":[{"Name":"Rib"}]}}'),
                  ('a2','p','d2','Child','{"MyParentAssembly":{"AssemblyId":"a1","Name":"Parent"},"MyComponents":[{"Name":"Spar"}]}'),
                  ('unused','p',NULL,'Unlinked','not json'),
                  ('other','other','foreign','Other','not json');
                """;
            cmd.ExecuteNonQuery();
        }
        var result = new ProjectAssemblySummaryStore(file).Load("p");
        Assert.Equal(2, result.Count);
        var parent = Assert.Single(result, r => r.Id == "a1");
        var child = Assert.Single(result, r => r.Id == "a2");
        Assert.Equal("a1", child.ParentId);
        Assert.Equal("Parent", child.ParentName);
        Assert.Equal(new[] { "Rib" }, parent.ComponentNames);
        Assert.Equal(new[] { "Spar" }, child.ComponentNames);
    }

    [Fact]
    public void MissingAssemblyTableReturnsEmpty()
    {
        var file = Path.Combine(dir, "empty.db");
        using (var db = new SqliteConnection("Data Source=" + file + ";Pooling=False")) db.Open();
        Assert.Empty(new ProjectAssemblySummaryStore(file).Load("p"));
    }

    public void Dispose() => Directory.Delete(dir, true);
}
