using Microsoft.Data.Sqlite;
using PDQStudio.Services;

namespace PDQStudio.Tests;

public sealed class NativeDocumentLinksTests
{
    [Fact]
    public void NativeLinksSurviveRenameAndRefreshLocatorWithoutDuplicatingLiveLink()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(root.FullName, "Original.txt");
            File.WriteAllText(path, "Example");
            var store = new ProjectDocumentsStore(Path.Combine(root.FullName, "test.db"));
            store.Add("project", "Documents", [path]);
            var target = new NativeDocumentTarget("Fusion Design or Drawing", "hub/project",
                "design", "Design", "https://example.autodesk.com/one", "version-1");
            store.AddNativeArtifact("project", path, target, "", "", "");
            store.AddNativeArtifact("project", path, target, "", "", target.Revision);
            var before = ReadIdentity(store);
            Assert.NotNull(before);

            var updated = store.Rename("project", Assert.Single(store.ListProject("project")), "Renamed");
            store.AddNativeArtifact("project", updated, target with { Locator = "https://example.autodesk.com/two" }, "", "", "");
            var links = store.ListArtifacts("project", updated);
            Assert.Equal(2, links.Count);
            Assert.Equal("https://example.autodesk.com/two", Assert.Single(links, a => a.Revision == "").SourcePath);
            Assert.Equal(target.Locator, Assert.Single(links, a => a.Revision == target.Revision).SourcePath);
            Assert.Equal(before, ReadIdentity(store));
            Assert.Empty(store.ListArtifacts("other-project", updated));

            store.RemoveFromProject("project", updated);
            Assert.Empty(store.ListArtifacts("project", updated));
            Assert.Null(ReadIdentity(store));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    private static string? ReadIdentity(ProjectDocumentsStore store)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = store.DatabasePath,
            Pooling = false
        }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT DocumentId FROM ProjectNativeDocumentLinks LIMIT 1;";
        return command.ExecuteScalar() as string;
    }
}
