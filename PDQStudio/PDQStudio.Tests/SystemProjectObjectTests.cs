using CAD;
using Microsoft.Data.Sqlite;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Tests;

public sealed class SystemProjectObjectTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "SystemProjectObjects-" + Guid.NewGuid().ToString("N"));
    private string Db => Path.Combine(folder, "app.db");
    public SystemProjectObjectTests() => Directory.CreateDirectory(folder);
    public void Dispose() { SqliteConnection.ClearAllPools(); Directory.Delete(folder, true); }
    private (SystemsLibraryStore Store, SE_System System) Parent()
    {
        var store = new SystemsLibraryStore(Db);
        var system = new SE_System { Name = "Aircraft" };
        store.SaveNew(system, "p"); return (store, system);
    }

    [Fact]
    public void CadModelSelectionIsProjectScopedAndPersistsBothSides()
    {
        var (store, system) = Parent();
        var designs = new DesignsStore(Db);
        var chosen = designs.Create("p", new CAD_Model { Name = "Airframe", ModelType = CAD_Model.CAD_ModelTypeEnum.Assembly });
        var other = designs.Create("other", new CAD_Model { Name = "Other project" });
        var option = Assert.Single(store.LoadProjectPropertyItems("p", "CAD_Models"));
        Assert.Equal("Airframe", option.Name);
        Assert.Throws<InvalidOperationException>(() => store.AddExistingProjectProperty("p", system, "CAD_Models", "design:" + other.Id));
        store.AddExistingProjectProperty("p", system, "CAD_Models", option.Id);
        Assert.Equal(system.ID, designs.Load("p").Single().Model.MySystem!.ID);
        Assert.Equal("Airframe", Assert.Single(store.Load("p").Single().CAD_Models).Name);
        Assert.Contains("Airframe", File.ReadAllText(store.GetJsonPath(system.ID!)));
        Assert.Throws<InvalidOperationException>(() => store.AddExistingProjectProperty("p", system, "CAD_Models", option.Id));
        using var db = new SqliteConnection("Data Source=" + Db); db.Open();
        using var command = db.CreateCommand(); command.CommandText = "SELECT COUNT(*) FROM SystemObjectMembership";
        Assert.Equal(1L, command.ExecuteScalar());
        Assert.NotEmpty(Directory.GetFiles(Path.Combine(folder,"SystemObjects","Designs"),"*.json"));
    }

    [Fact]
    public void ProjectUsersComeFromMissionUsersAndKeepTheirIdentity()
    {
        var (store, system) = Parent();
        var missions = new MissionsStore(Db);
        var mission = new Mission { MissionName = "Flight" }; missions.Create("p", mission);
        var user = new MissionElement { Name = "Pilot", MyType = MissionElement.ElementTypeEnum.User };
        missions.AddElement("p", mission, user);
        var outsider = new Mission { MissionName = "Other" }; missions.Create("other", outsider);
        missions.AddElement("other", outsider, new MissionElement { Name = "Other user", MyType = MissionElement.ElementTypeEnum.User });
        var option = Assert.Single(store.LoadProjectPropertyItems("p", "MyUsers"));
        store.AddExistingProjectProperty("p", system, "MyUsers", option.Id);
        Assert.Equal(user.MissionElementID, Assert.Single(store.Load("p").Single().MyUsers).ID);
        Assert.Single(store.LoadProjectPropertyItems("p", "MyUsers"));
        using var db = new SqliteConnection("Data Source=" + Db); db.Open();
        using var command = db.CreateCommand(); command.CommandText = "SELECT COUNT(*) FROM Person";
        Assert.Equal(1L, command.ExecuteScalar());
        Assert.NotEmpty(Directory.GetFiles(Path.Combine(folder,"SystemObjects","Person"),"*.json"));
    }

    [Fact]
    public void AssembliesCanBeSelectedForSingletonAndListWithoutRecreatingThem()
    {
        var (store, system) = Parent();
        var objects = new FusionCadObjectStore(Db);
        var project = new SavedFusionProject("p", "f", "Fusion", "Hub", "", "");
        var record = objects.Save(project, "Assembly", new CAD_Assembly { Name = "Airframe" });
        objects.Save(new SavedFusionProject("other", "g", "Other", "Hub", "", ""), "Assembly", new CAD_Assembly { Name = "Unrelated" });
        var option = Assert.Single(store.LoadProjectPropertyItems("p", "MyAssembly"));
        store.AddExistingProjectProperty("p", system, "MyAssembly", option.Id);
        store.AddExistingProjectProperty("p", system, "Subassemblies", option.Id);
        var loaded = store.Load("p").Single();
        Assert.Equal("Airframe", loaded.MyAssembly!.Name);
        Assert.Equal("Airframe", Assert.Single(loaded.Subassemblies).Name);
        Assert.Contains("Airframe", File.ReadAllText(record.JsonPath));
        Assert.Single(objects.LoadForProject("p", "Assembly"));
    }

    [Fact]
    public void ExistingSystemModelsAreMaterializedIntoTheirTable()
    {
        var (store, system) = Parent();
        var source = new SE_System { Name = "Source" };
        source.AddSystemModel(new SE_SystemModel { SystemModelType = SE_SystemModel.ModelTypeEnum.Simulink });
        store.SaveNew(source, "p");
        var option = Assert.Single(store.LoadProjectPropertyItems("p", "SystemModels"));
        store.AddExistingProjectProperty("p", system, "SystemModels", option.Id);
        Assert.Equal(SE_SystemModel.ModelTypeEnum.Simulink, Assert.Single(store.Load("p").Single(x => x.ID == system.ID).SystemModels).SystemModelType);
        Assert.NotEmpty(Directory.GetFiles(Path.Combine(folder,"SystemObjects","SE_SystemModel"),"*.json"));
    }

    [Fact]
    public void JsonWriteFailureRollsBackDatabaseAndWorkingSystem()
    {
        var (store, system) = Parent();
        new DesignsStore(Db).Create("p", new CAD_Model { Name = "Airframe" });
        File.WriteAllText(Path.Combine(folder, "SystemObjects"), "Blocks the export folder");
        var option = Assert.Single(store.LoadProjectPropertyItems("p", "CAD_Models"));
        Assert.ThrowsAny<IOException>(() => store.AddExistingProjectProperty("p", system, "CAD_Models", option.Id));
        Assert.Empty(system.CAD_Models);
        Assert.Empty(store.Load("p").Single().CAD_Models);
        Assert.Null(new DesignsStore(Db).Load("p").Single().Model.MySystem);
    }
}