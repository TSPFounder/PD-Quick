using PDQStudio.Services;
namespace PDQStudio.Tests;
public sealed class SysMlStoreTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "SysMl-" + Guid.NewGuid().ToString("N"));
    private string Db => Path.Combine(folder, "app.db");
    private static void SaveTestProject(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "<test-project/>");
    }
    [Fact]
    public void SavedProjectRoundTripsAndIsScopedToItsParent()
    {
        var store = new SysMlStore(Db);
        var saved = store.Create("a", "  O'Brien SysML  ", "Requirements", SaveTestProject);
        Assert.Equal(saved, Assert.Single(new SysMlStore(Db).Load("a")));
        Assert.Equal("O'Brien SysML", saved.Name);
        Assert.True(File.Exists(saved.UModelProjectPath));
        Assert.Equal(".ump", Path.GetExtension(saved.UModelProjectPath));
        Assert.Empty(store.Load("b"));
    }
    [Fact]
    public void DuplicateNamesHaveIndependentFilesAndIds()
    {
        var store = new SysMlStore(Db);
        var first = store.Create("a", "../Model", null, SaveTestProject);
        var second = store.Create("a", "../Model", null, SaveTestProject);
        Assert.NotEqual(first.Id, second.Id);
        Assert.NotEqual(first.UModelProjectPath, second.UModelProjectPath);
        Assert.StartsWith(Path.Combine(folder, "UModelProjects"), first.UModelProjectPath);
        Assert.Equal("", first.Description);
        Assert.Equal(2, store.Load("a").Count);
    }
    [Fact]
    public void NativeFailureDoesNotLeaveARecord()
    {
        var store = new SysMlStore(Db);
        Assert.Throws<InvalidOperationException>(() => store.Create("a", "Failed", "", _ => throw new IOException("Save failed")));
        Assert.Empty(store.Load("a"));
    }
    [Fact]
    public void MissingOrEmptyNativeFileDoesNotLeaveARecord()
    {
        var store = new SysMlStore(Db);
        Assert.Throws<InvalidOperationException>(() => store.Create("a", "Missing", "", _ => {}));
        Assert.Throws<InvalidOperationException>(() => store.Create("a", "Empty", "", path => {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "");
        }));
        Assert.Empty(store.Load("a"));
    }
    [Fact]
    public void InvalidInputNeverCallsNativeCreator()
    {
        var store = new SysMlStore(Db);
        bool called = false;
        Assert.Throws<ArgumentException>(() => store.Create(" ", "Model", "", _ => called = true));
        Assert.Throws<ArgumentException>(() => store.Create("a", " ", "", _ => called = true));
        Assert.False(called);
        Assert.Empty(store.Load("a"));
    }
    [Fact]
    public void ExistingProjectIsLinkedWithoutChangingFileOrDuplicatingRecord()
    {
        var path = Path.Combine(folder, "Shared.ump");
        SaveTestProject(path);
        var original = File.ReadAllText(path);
        var store = new SysMlStore(Db);
        var first = store.RegisterExisting("a", path);
        var again = store.RegisterExisting("a", path.ToUpperInvariant());
        Assert.Equal(first.Id, again.Id);
        Assert.Single(store.Load("a"));
        Assert.Equal(original, File.ReadAllText(path));
        Assert.Empty(store.Load("b"));
        var shared = store.RegisterExisting("b", path);
        Assert.NotEqual(first.Id, shared.Id);
        Assert.Single(store.Load("a"));
        Assert.Single(store.Load("b"));
    }
    [Fact]
    public void AddingCreatedProjectAgainPreservesItsMetadata()
    {
        var store = new SysMlStore(Db);
        var created = store.Create("a", "Chosen name", "Keep description", SaveTestProject);
        Assert.Equal(created, store.RegisterExisting("a", created.UModelProjectPath));
        Assert.Single(store.Load("a"));
    }
    [Fact]
    public void RemoveIsProjectScopedAndRetainsTheUModelFile()
    {
        var store=new SysMlStore(Db);
        var first=store.Create("a","First","",SaveTestProject);
        var second=store.Create("b","Second","",SaveTestProject);
        Assert.True(store.Remove("a",first.Id));
        Assert.False(store.Remove("a",first.Id));
        Assert.True(File.Exists(first.UModelProjectPath));
        Assert.Empty(store.Load("a"));
        Assert.Equal(second,Assert.Single(store.Load("b")));
    }
    [Fact]
    public void MissingAndNonUModelFilesCannotBeAdded()
    {
        var store = new SysMlStore(Db);
        var textFile = Path.Combine(folder, "wrong.txt");
        SaveTestProject(textFile);
        Assert.Throws<ArgumentException>(() => store.RegisterExisting("a", textFile));
        Assert.Throws<FileNotFoundException>(() => store.RegisterExisting("a", Path.Combine(folder, "missing.ump")));
        Assert.Throws<ArgumentException>(() => store.RegisterExisting("", Path.Combine(folder, "model.ump")));
        Assert.Empty(store.Load("a"));
    }
    [Fact]
    public void OldSchemaMigratesAndPreservesExistingProject()
    {
        var path = Path.Combine(folder, "Legacy.ump");
        SaveTestProject(path);
        using (var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={Db};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE SysMl (
                    Id TEXT NOT NULL PRIMARY KEY, ProjectId TEXT NOT NULL,
                    Name TEXT NOT NULL, Description TEXT NOT NULL DEFAULT '',
                    UModelProjectPath TEXT NOT NULL UNIQUE);
                INSERT INTO SysMl VALUES('legacy-id','a','Original','Preserved',$path);
                """;
            command.Parameters.AddWithValue("$path", path);
            command.ExecuteNonQuery();
        }
        var store = new SysMlStore(Db);
        var legacy = Assert.Single(store.Load("a"));
        Assert.Equal("legacy-id", legacy.Id);
        Assert.Equal("Preserved", legacy.Description);
        Assert.Equal(legacy, store.RegisterExisting("a", path));
        store.RegisterExisting("b", path);
        Assert.Single(store.Load("a"));
        Assert.Single(store.Load("b"));
    }
    [Theory]
    [InlineData("PDQ Test", "PDQ Test.ump")]
    [InlineData("NanoLauncher", "NanoLauncher.ump")]
    [InlineData("CON", "_CON.ump")]
    [InlineData("A/B", "A_B.ump")]
    public void ProjectNameProducesASafeNativeFilename(string name, string expected)
    {
        var store = new SysMlStore(Db);
        var project = store.Create("a", name, "", SaveTestProject);
        Assert.Equal(name, project.Name);
        Assert.Equal(expected, Path.GetFileName(project.UModelProjectPath));
    }
    [Fact]
    public void ChosenSavePathIsUsedAndExistingFilesAreProtected()
    {
        var store = new SysMlStore(Db);
        var path = Path.Combine(folder, "User location", "Chosen.ump");
        var project = store.Create("a", "Chosen name", "Description", SaveTestProject, path);
        Assert.Equal(path, project.UModelProjectPath);
        Assert.Equal(project, Assert.Single(store.Load("a")));
        var original = File.ReadAllText(path);
        var called = false;
        Assert.Throws<IOException>(() => store.Create("a", "Overwrite", "", _ => called = true, path));
        Assert.False(called);
        Assert.Equal(original, File.ReadAllText(path));
        Assert.Single(store.Load("a"));
    }
    [Theory]
    [InlineData("relative.ump")]
    [InlineData("")]
    public void InvalidSavePathNeverCallsNativeCreation(string path)
    {
        var store = new SysMlStore(Db);
        bool called = false;
        Assert.Throws<ArgumentException>(() => store.Create("a", "Name", "", _ => called = true, path));
        Assert.False(called);
        Assert.Empty(store.Load("a"));
    }
    public void Dispose()
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
    }

    [Fact]
    public void ProjectListIncludesLegacyWorkspaceAndDatabaseProjectsWithoutDuplicates()
    {
        var store = new SysMlStore(Db);
        var workspace = Path.Combine(folder, "Worlds", "a", "SysML", "SystemModel.ump");
        SaveTestProject(workspace);
        var saved = store.Create("a", "Saved project", "", SaveTestProject);
        store.Create("b", "Other project", "", SaveTestProject);
        var rows = store.LoadForProject("a", workspace);
        Assert.Equal(2, rows.Count);
        Assert.Contains(rows, r => r.Id == saved.Id);
        Assert.Contains(rows, r => r.UModelProjectPath == workspace);
        Assert.All(rows, r => Assert.Equal("a", r.ProjectId));
        Assert.Equal(rows.Select(r => r.Id), store.LoadForProject("a", workspace).Select(r => r.Id));
    }

    [Fact]
    public void MissingProjectsStayVisibleAndMissingWorkspaceDoesNotCreateARow()
    {
        var store = new SysMlStore(Db);
        var saved = store.Create("a", "Missing", "", SaveTestProject);
        File.Delete(saved.UModelProjectPath);
        var row = Assert.Single(store.LoadForProject("a", Path.Combine(folder, "absent.ump")));
        Assert.Equal(saved.Id, row.Id);
        Assert.Equal("Project file is missing.", row.FileStatus);
    }
}
