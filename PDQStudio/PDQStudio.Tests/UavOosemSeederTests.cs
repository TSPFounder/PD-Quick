using PDQStudio.Services;
using PDQStudio.Tools;
using SE_Library;

namespace PDQStudio.Tests;

public sealed class UavOosemSeederTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "uav-oosem-seed-" + Guid.NewGuid());
    private string Database => Path.Combine(directory, "PDQuick.db");
    private static string Baseline => Path.Combine(AppContext.BaseDirectory, "Fixtures", "uav_baseline.json");
    public void Dispose() { if (Directory.Exists(directory)) Directory.Delete(directory, true); }

    [Fact]
    public void SeedWritesTheBaselineThroughTheStores()
    {
        var result = UavOosemSeeder.Seed(Baseline, Database, "project");

        var missions = new MissionsStore(Database).Load("project");
        Assert.Equal(3, missions.Count);
        var farm = missions.Single(m => m.MissionName == "Farm Monitoring Demonstrator");
        Assert.Equal(new[] { "Jen", "Sally", "Tom" }, farm.Elements
            .Where(e => e.MyType == MissionElement.ElementTypeEnum.Stakeholder).Select(e => e.Name).Order());
        Assert.Equal(4, farm.Elements.Count(e => e.MyType == MissionElement.ElementTypeEnum.UseCase));

        var requirements = new RequirementsStore(Database).Load("project", farm.MissionID);
        Assert.Equal(4, requirements.MissionRequirements.Count);
        Assert.Equal(14, requirements.SystemRequirements.Count);
        var crossing = requirements.SystemRequirements.Single(r => r.RequirementNumber == "SR-T01-01");
        Assert.Equal(VerificationMethod.Test, crossing.Verification);
        Assert.Equal(SE_RequirementType.Performance, crossing.Type);
        Assert.Contains("TBD (G2)", crossing.Text);
        Assert.Equal(new[] { "Outdoor UAV", "Operator and Notification Service" }, crossing.AllocatedToPhysical.Select(c => c.Name));
        Assert.Equal(result.RequirementIds["SR-T01-01"], RequirementsStore.GetRecordId(crossing));
        var cattle = requirements.MissionRequirements.Single(r => r.Title!.StartsWith("MR-T01 "));
        Assert.Contains(cattle.AssociatedSystemRequirements, r => r.RequirementNumber == "SR-T01-01");

        var systems = new SystemsLibraryStore(Database);
        var all = systems.Load("project");
        Assert.Equal(18, all.Count);
        var uav = all.Single(s => s.Name == "Outdoor UAV");
        Assert.Equal(SE_System.SystemTypeEnum.SoI, uav.SystemType);
        Assert.Equal(8, systems.LoadSubsystems(uav.ID!).Count);

        var wbs = Assert.Single(new WbsStore(Database).Load("project"));
        Assert.Equal(uav.ID, wbs.SystemId);
        var elements = new WbsElementStore(Database).Load("project", wbs.Id);
        Assert.Equal(23, elements.Count);
        Assert.Equal(3, elements.Single(e => e.Code == "1.1.1").Level);

        var stakeholders = new MissionsStore(Database).LoadProjectElements("project", MissionElement.ElementTypeEnum.Stakeholder);
        Assert.Equal(6, stakeholders.Count);
        var needs = new StakeholderPropertyStore(Database);
        Assert.Equal(16, stakeholders.Sum(s => needs.LoadNeeds("project", s.MissionElementID!).Count));
        var tom = stakeholders.Single(s => s.Name == "Tom");
        var escaped = needs.LoadNeeds("project", tom.MissionElementID!).Single(n => n.NeedID == "T01");
        Assert.Equal(result.RequirementIds["MR-T01"], escaped.AssociatedRequirementID);

        Assert.Equal(3, new AnalysesStore(Database).Load("project").Count);
        Assert.Single(new DatcomAnalysisCatalog(new DatcomModelsStore(Database)).Load("project"));
        Assert.Single(new SimulationsStore(Database).Load("project"));
    }

    [Fact]
    public void SecondSeedAddsNothingAndKeepsTheSameIds()
    {
        var first = UavOosemSeeder.Seed(Baseline, Database, "project");
        var second = UavOosemSeeder.Seed(Baseline, Database, "project");
        Assert.Equal(98, first.Created.Count);
        Assert.Empty(second.Created);
        Assert.Equal(first.RequirementIds.OrderBy(p => p.Key), second.RequirementIds.OrderBy(p => p.Key));
        Assert.Equal(first.SystemIds.OrderBy(p => p.Key), second.SystemIds.OrderBy(p => p.Key));
        Assert.Equal(first.WbsId, second.WbsId);
    }

    [Fact]
    public void SeedLeavesAnotherProjectAlone()
    {
        UavOosemSeeder.Seed(Baseline, Database, "project");
        Assert.Empty(new MissionsStore(Database).Load("other"));
        Assert.Empty(new SystemsLibraryStore(Database).Load("other"));
        Assert.Empty(new WbsStore(Database).Load("other"));
    }

    [Fact]
    public void ExportWritesCatalogWorkbookAndIdMapThatAgree()
    {
        var seeded = UavOosemSeeder.Seed(Baseline, Database, "project");
        var output = Path.Combine(directory, "requirements");
        var files = UavOosemSeeder.Export(Baseline, Database, "project", output);

        var catalog = Path.Combine(output, "uav_farm.pdqreq");
        Assert.Contains(catalog, files);
        Assert.Contains(Path.Combine(output, "uav_farm.xlsx"), files);
        Assert.True(new FileInfo(Path.Combine(output, "uav_farm.xlsx")).Length > 0);
        var catalogIds = File.ReadAllLines(catalog).Where(l => !l.StartsWith('#')).Skip(1).Select(l => l.Split('\t')[0]).ToHashSet();
        Assert.Equal(18, catalogIds.Count);

        var map = File.ReadAllLines(Path.Combine(output, "requirement_ids.tsv")).Skip(1).Select(l => l.Split('\t')).ToArray();
        Assert.Equal(20, map.Length);
        Assert.All(map, row => Assert.Equal(seeded.RequirementIds[row[0]], row[1]));
        Assert.All(map.Where(row => row[3] == "FARM"), row => Assert.Contains(row[1], catalogIds));
    }

    [Fact]
    public void UModelPlansCoverEveryMissionRequirementAndResolveEveryLink()
    {
        var baseline = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Baseline));
        var plans = UavUModelDiagrams.Build(baseline);
        Assert.Equal(6, plans.Count(p => p.Kind == "Requirements"));
        Assert.Single(plans, p => p.Kind == "Block Definition");
        Assert.Equal(3, plans.Count(p => p.Kind == "Use Case"));
        Assert.All(plans, plan =>
        {
            Assert.Contains(SysML.SysmlDiagramCreator.Kinds, k => k.Label == plan.Kind);
            var ids = plan.Template.Nodes.Select(n => n.Id).ToList();
            Assert.Equal(ids.Count, ids.Distinct().Count());
            Assert.All(plan.Template.Links, l => { Assert.Contains(l.Source, ids); Assert.Contains(l.Target, ids); });
            Assert.All(plan.Template.Nodes, n => Assert.InRange(n.X, 0, 6000));
        });
        var cattle = plans.Single(p => p.Title == "MR-T01 requirement trace").Template;
        Assert.Contains(cattle.Links, l => l is { Kind: "DeriveReqt", Source: "SR-T01-01", Target: "MR-T01" });
        Assert.Contains(cattle.Links, l => l is { Kind: "Satisfy", Source: "block:Outdoor UAV", Target: "SR-T01-01" });
        Assert.Contains(cattle.Links, l => l is { Kind: "Verify", Source: "check:TEST-T01-01", Target: "SR-T01-01" });
        var structure = plans.Single(p => p.Kind == "Block Definition").Template;
        Assert.Equal(18, structure.Nodes.Count);
        Assert.Equal(17, structure.Links.Count(l => l.Kind == "Composition"));
    }

    [Fact]
    public void RegisterModelsAddsOnlyModelFilesAndCanBeRepeated()
    {
        var models = Path.Combine(directory, "models");
        Directory.CreateDirectory(models);
        foreach (var name in new[] { "a.mdl", "b.slx", "notes.txt", "result.mat" }) File.WriteAllText(Path.Combine(models, name), "");
        Assert.Equal(2, UavOosemSeeder.RegisterModels(Database, "project", new[] { models }).Count);
        Assert.Equal(2, UavOosemSeeder.RegisterModels(Database, "project", new[] { models }).Count);
        var entries = new SimulinkModelStore(Database).Load("project");
        Assert.Equal(new[] { "a", "b" }, entries.Select(e => e.Name).Order());
        Assert.Empty(new SimulinkModelStore(Database).Load("other"));
        Assert.Throws<DirectoryNotFoundException>(() => UavOosemSeeder.RegisterModels(Database, "project", new[] { Path.Combine(directory, "missing") }));
    }
}
