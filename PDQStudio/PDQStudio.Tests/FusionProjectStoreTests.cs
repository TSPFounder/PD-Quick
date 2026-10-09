using PDQStudio.Services;
using CAD;
using SE_Library;

namespace PDQStudio.Tests;

public sealed class FusionProjectStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "PDQuickFusionTests", Guid.NewGuid().ToString("N"));
    private string DatabasePath => Path.Combine(_folder, "PDQuick.db");

    [Fact]
    public void ContentsCanLoadProjectsFromEveryParent()
    {
        var store = new FusionProjectStore(DatabasePath);
        store.Save(new("parent-a", "fusion-a", "Wing", "", "Hank", "now"));
        store.Save(new("parent-b", "fusion-b", "Avionics", "", "Hank", "now"));
        var all = new FusionProjectStore(DatabasePath).Load();
        Assert.Equal(new[] { "Avionics", "Wing" }, all.Select(p => p.Name));
    }
    [Fact]
    public void SavedProjectSurvivesReopenAndIsScopedToParent()
    {
        var store = new FusionProjectStore(DatabasePath);
        var project = new SavedFusionProject("parent-a", "fusion-id", "Pilot's Δ",
            "Line 1\n'); DROP TABLE FusionProject; --", "Hank", DateTimeOffset.UtcNow.ToString("O"));
        store.Save(project);
        store.Save(project with { ProjectId = "parent-b", FusionId = "other-id" });
        Assert.Equal(project, Assert.Single(new FusionProjectStore(DatabasePath).Load("parent-a")));
        Assert.Empty(store.Load("unrelated"));
    }

    [Fact]
    public void RetryingSaveDoesNotDuplicateProjectOrChangeCreationTime()
    {
        var store = new FusionProjectStore(DatabasePath);
        var project = new SavedFusionProject("parent", "fusion-id", "Wing", "", "Hank", "2026-09-23T12:00:00Z");
        store.Save(project);
        store.Save(project with { Description = "Updated", CreatedUtc = "later" });
        var saved = Assert.Single(store.Load("parent"));
        Assert.Equal("Updated", saved.Description);
        Assert.Equal(project.CreatedUtc, saved.CreatedUtc);
    }

    [Fact]
    public void FusionTableCoexistsWithSystemsInSameDatabase()
    {
        var systems = new SystemsLibraryStore(DatabasePath);
        systems.SaveNew(new SE_System { Name = "Avionics" });
        var fusion = new FusionProjectStore(DatabasePath);
        fusion.Save(new("parent", "fusion-id", "Wing", "", "Hank", DateTimeOffset.UtcNow.ToString("O")));
        Assert.Equal("Avionics", Assert.Single(systems.Load()).Name);
        Assert.Equal("Wing", Assert.Single(fusion.Load("parent")).Name);
    }

    [Fact]
    public void MissingIdentityIsRejected()
    {
        var store = new FusionProjectStore(DatabasePath);
        Assert.Throws<ArgumentException>(() => store.Save(new("parent", "", "Wing", "", "Hank", "")));
        Assert.Empty(store.Load("parent"));
    }

    [Fact]
    public void FusionProjectCanBeLinkedToOneSelectedDesign()
    {
        var design = new DesignsStore(DatabasePath).Create("parent", new CAD_Model
        {
            Name = "Wing", ModelType = CAD_Model.CAD_ModelTypeEnum.Component,
            CAD_AppName = CAD_Model.CAD_AppEnum.Fusion360,
            FileType = CAD_Model.CAD_FileTypeEnum.f3d
        });
        var store = new FusionProjectStore(DatabasePath);
        var project = new SavedFusionProject("parent", "fusion-id", "Wing", "", "Hank", "now");
        store.Save(project);
        store.LinkToDesign("parent", design.Id, project.FusionId);

        Assert.Equal(project, store.LoadForDesign("parent", design.Id));
        Assert.Null(store.LoadForDesign("other-parent", design.Id));
    }

    [Fact]
    public void CurrentFusionProjectIsRememberedPerParentProject()
    {
        var store = new FusionProjectStore(DatabasePath);
        var first = new SavedFusionProject("parent", "first", "First", "", "Hub", "now");
        var current = new SavedFusionProject("parent", "current", "Current", "", "Hub", "now");
        var other = new SavedFusionProject("other", "other-current", "Other", "", "Hub", "now");
        store.Save(first);
        store.Save(current);
        store.Save(other);
        store.SetCurrent(current);
        store.SetCurrent(other);
        Assert.Equal(current, new FusionProjectStore(DatabasePath).LoadCurrent("parent"));
        Assert.Equal(other, store.LoadCurrent("other"));
        Assert.Null(store.LoadCurrent("missing"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }
}
