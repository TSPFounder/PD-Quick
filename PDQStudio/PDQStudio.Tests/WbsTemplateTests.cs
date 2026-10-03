using Microsoft.Data.Sqlite;
using Newtonsoft.Json.Linq;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Tests;
public sealed class WbsTemplateTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "wbs-template-" + Guid.NewGuid());
    private WbsStore Store => new(Path.Combine(_dir, "test.db"));
    private WbsRecord Seed(string rootCode, string childCode)
    {
        var reference = Store.Create(WbsStore.ReferenceProjectId, "Standard", "881C", 0, new WBS_Manager());
        new WbsElementStore(Store.DatabasePath).Load(WbsStore.ReferenceProjectId, reference.Id);
        using var db = new SqliteConnection($"Data Source={Store.DatabasePath};Pooling=False"); db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "ALTER TABLE WBS_Element ADD COLUMN ParentId TEXT; ALTER TABLE WBS_Element ADD COLUMN ParentCode TEXT;";
        cmd.ExecuteNonQuery();
        var parent = Guid.NewGuid().ToString();
        foreach (var code in new[] { rootCode, childCode })
        {
            cmd.Parameters.Clear();
            cmd.CommandText = "INSERT INTO WBS_Element VALUES($id,$wbs,$name,'source description',$code,11,$path,$parent,$parentCode)";
            var id = code == rootCode ? parent : Guid.NewGuid().ToString();
            cmd.Parameters.AddWithValue("$id", id); cmd.Parameters.AddWithValue("$wbs", reference.Id);
            cmd.Parameters.AddWithValue("$name", "Element " + code); cmd.Parameters.AddWithValue("$code", code);
            cmd.Parameters.AddWithValue("$path", Path.Combine(_dir, id + ".json"));
            cmd.Parameters.AddWithValue("$parent", code == rootCode ? DBNull.Value : parent);
            cmd.Parameters.AddWithValue("$parentCode", code == rootCode ? DBNull.Value : rootCode);
            cmd.ExecuteNonQuery();
        }
        return reference;
    }
    [Theory]
    [InlineData("1.0", "1.1")]
    [InlineData("L.3", "L.3.1")]
    public void CopiesEditableElementsWithNewIdentitiesAndParentLinks(string rootCode, string childCode)
    {
        var reference = Seed(rootCode, childCode);
        var manager = new WBS_Manager();
        var copy = Store.Create("project", "My WBS", "2.0", 4, manager, reference.Id);
        var elements = new WbsElementStore(Store.DatabasePath);
        var original = elements.Load(WbsStore.ReferenceProjectId, reference.Id);
        var cloned = elements.Load("project", copy.Id);
        Assert.Equal(2, cloned.Count);
        Assert.All(cloned, e => Assert.DoesNotContain(e.Id, original.Select(x => x.Id)));
        Assert.Equal("My WBS", Store.Open("project", copy.Id, manager).Name);
        Assert.Equal(4, manager.CurrentWBS!.ControlAccountLevel);
        var snapshot = JObject.Parse(File.ReadAllText(copy.JsonPath));
        Assert.Equal(reference.Id, (string?)snapshot["TemplateWbsId"]);
        Assert.Equal(2, ((JArray)snapshot["WbsElements"]!).Count);
        var child = cloned.Single(x => x.Code == childCode);
        var childJson = JObject.Parse(File.ReadAllText(elements.JsonPath(child.Id)));
        Assert.Equal(cloned.Single(x => x.Code == rootCode).Id, (string?)childJson["ParentId"]);
        foreach (var e in cloned) { e.Name = "Edited"; elements.Save("project", e, false); }
        Assert.All(elements.Load("project", copy.Id), e => Assert.Equal("Edited", e.Name));
        Assert.All(elements.Load(WbsStore.ReferenceProjectId, reference.Id), e => Assert.StartsWith("Element", e.Name));
    }
    [Fact]
    public void FileFailureRollsBackWholeCopy()
    {
        var reference = Seed("1.0", "1.1");
        File.WriteAllText(Path.Combine(_dir, "WBS", "Elements"), "block directory creation");
        var manager = new WBS_Manager();
        Assert.ThrowsAny<IOException>(() => Store.Create("p", "Fail", "1", 3, manager, reference.Id));
        Assert.All(Store.Load("p"), r => Assert.True(r.IsReference));
        Assert.Empty(manager.MyWBSes);
        Assert.Single(Directory.GetFiles(Path.Combine(_dir, "WBS"), "*.json"));
        using var db = new SqliteConnection($"Data Source={Store.DatabasePath};Pooling=False"); db.Open();
        using var cmd = db.CreateCommand(); cmd.CommandText = "SELECT COUNT(*) FROM WBS_Element";
        Assert.Equal(2L, cmd.ExecuteScalar());
    }
    [Fact]
    public void RejectsProjectWbsAsStandardTemplate()
    {
        var manager = new WBS_Manager();
        var personal = Store.Create("p", "Private", "1", 3, manager);
        Assert.Throws<InvalidOperationException>(() => Store.Create("p", "Invalid", "1", 3, manager, personal.Id));
        Assert.Single(Store.Load("p"));
    }
    public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }
}
