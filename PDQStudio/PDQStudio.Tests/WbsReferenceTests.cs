using Microsoft.Data.Sqlite;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Tests;

public sealed class WbsReferenceTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "wbs-reference-" + Guid.NewGuid());
    [Fact]
    public void ReferencesAreVisibleAcrossProjectsButCannotBeChanged()
    {
        var store = new WbsStore(Path.Combine(_directory, "test.db"));
        var manager = new WBS_Manager();
        var reference = store.Create(WbsStore.ReferenceProjectId, "Appendix A", "881C", 0, manager);
        store.Create("private", "Project WBS", "1", 3, manager);
        Assert.True(Assert.Single(store.Load("another")).IsReference);
        Assert.Equal(2, store.Load("private").Count);
        Assert.Equal("Appendix A", store.Open("another", reference.Id, manager).Name);
        Assert.False(store.Remove(WbsStore.ReferenceProjectId, reference, manager));
        Assert.False(store.Remove("another", reference, manager));
        var elements = new WbsElementStore(store.DatabasePath);
        Assert.Empty(elements.Load(WbsStore.ReferenceProjectId, reference.Id));
        var element = new WBS_Element { WbsId = reference.Id, Code = "1.1", Name = "Preserve source" };
        Assert.Throws<InvalidOperationException>(() => elements.Save(WbsStore.ReferenceProjectId, element, true));
        Assert.Throws<InvalidOperationException>(() => elements.Remove(WbsStore.ReferenceProjectId, element));
        Assert.Throws<InvalidOperationException>(() => elements.Save("another", element, true));
    }
    [Fact]
    public void ImportedCodesRemainIntactAndSortByHierarchy()
    {
        var store = new WbsStore(Path.Combine(_directory, "test.db"));
        var reference = store.Create(WbsStore.ReferenceProjectId, "Appendix A", "881C", 0, new WBS_Manager());
        var elements = new WbsElementStore(store.DatabasePath);
        elements.Load(WbsStore.ReferenceProjectId, reference.Id); // Initialize the table.
        using (var db = new SqliteConnection($"Data Source={store.DatabasePath};Pooling=False"))
        {
            db.Open();
            foreach (var code in new[] { "1.10", "1.2", "1.0", "1.2.1" })
            {
                using var cmd = db.CreateCommand();
                var id = Guid.NewGuid().ToString();
                cmd.CommandText = "INSERT INTO WBS_Element VALUES($id,$wbs,$name,'source',$code,11,$path)";
                cmd.Parameters.AddWithValue("$id", id); cmd.Parameters.AddWithValue("$wbs", reference.Id);
                cmd.Parameters.AddWithValue("$name", code); cmd.Parameters.AddWithValue("$code", code);
                cmd.Parameters.AddWithValue("$path", elements.JsonPath(id)); cmd.ExecuteNonQuery();
            }
        }
        Assert.Equal(new[] { "1.0", "1.2", "1.2.1", "1.10" }, elements.Load(WbsStore.ReferenceProjectId, reference.Id).Select(x => x.Code));
    }
    public void Dispose() { if (Directory.Exists(_directory)) Directory.Delete(_directory, true); }
}
