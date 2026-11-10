using System.IO;
using Newtonsoft.Json.Linq;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Tools;

/// <summary>What one Seed call left in the database, keyed the way the baseline names things.</summary>
public sealed record UavSeedResult(
    string ProjectId,
    IReadOnlyDictionary<string, string> MissionIds,
    IReadOnlyDictionary<string, string> RequirementIds,
    IReadOnlyDictionary<string, string> SystemIds,
    string WbsId,
    IReadOnlyList<string> Created);

/// <summary>
/// Loads an OOSEM baseline (uav_baseline.json) into a PD Quick project through the application's own
/// stores, so every record, property column and JSON export is written the way the UI would write it.
/// Records are matched by name, so a second run adds only what is missing and never duplicates.
/// It does not edit or delete a record that already exists: change those in PD Quick.
/// </summary>
public static class UavOosemSeeder
{
    public static UavSeedResult Seed(string baselinePath, string databasePath, string projectId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        var baseline = JObject.Parse(File.ReadAllText(baselinePath));
        databasePath = Path.GetFullPath(databasePath);
        Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);
        var created = new List<string>();
        var systemIds = SeedSystems(baseline, databasePath, projectId, created);
        var missionIds = SeedMissions(baseline, databasePath, projectId, created);
        var requirementIds = SeedRequirements(baseline, databasePath, projectId, missionIds, created);
        var stakeholderIds = SeedStakeholders(baseline, databasePath, projectId, missionIds, requirementIds, created);
        SeedUseCases(baseline, databasePath, projectId, missionIds, requirementIds, created);
        var wbsId = SeedWbs(baseline, databasePath, projectId, systemIds, created);
        SeedAnalyses(baseline, databasePath, projectId, created);
        _ = stakeholderIds;
        return new(projectId, missionIds, requirementIds, systemIds, wbsId, created);
    }

    /// <summary>
    /// Writes, per mission that has requirements, the Simulink link catalog and its Excel workbook using
    /// PD Quick's own exporter, plus requirement_ids.tsv mapping each baseline requirement number to the
    /// RequirementID key that the links carry. Returns the files written.
    /// </summary>
    public static IReadOnlyList<string> Export(string baselinePath, string databasePath, string projectId, string outputDirectory)
    {
        var baseline = JObject.Parse(File.ReadAllText(baselinePath));
        var projectName = (string)baseline["meta"]!["project"]!;
        Directory.CreateDirectory(outputDirectory);
        var missions = new MissionsStore(databasePath).Load(projectId);
        var store = new RequirementsStore(databasePath);
        var files = new List<string>();
        var rows = new List<string> { "RequirementNumber\tRequirementID\tKind\tMission\tTitle" };
        foreach (var definition in baseline["missions"]!)
        {
            var key = (string)definition["key"]!;
            var mission = missions.FirstOrDefault(m => m.MissionName == (string)definition["name"]!);
            if (mission is null) throw new InvalidOperationException($"Mission '{definition["name"]}' is not in project {projectId}. Run seed first.");
            var requirements = store.Load(projectId, mission.MissionID);
            if (requirements.MissionRequirements.Count + requirements.SystemRequirements.Count == 0) continue;
            var catalog = Path.Combine(outputDirectory, "uav_" + key.ToLowerInvariant() + RmiRequirementCatalog.Extension);
            var export = RmiRequirementCatalog.ExportForSimulink(catalog, true, projectId, projectName, mission.MissionID, mission.MissionName, requirements);
            files.Add(export.CatalogPath);
            if (export.WorkbookPath is not null) files.Add(export.WorkbookPath);
            foreach (var r in requirements.MissionRequirements)
                rows.Add(string.Join('\t', Number(r.Title!), r.ID, "MissionRequirement", key, r.Title));
            foreach (var r in requirements.SystemRequirements)
                rows.Add(string.Join('\t', r.RequirementNumber, RequirementsStore.GetRecordId(r), "SystemRequirement", key, r.Title));
        }
        var map = Path.Combine(outputDirectory, "requirement_ids.tsv");
        File.WriteAllText(map, string.Join('\n', rows) + "\n");
        files.Add(map);
        return files;
    }

    /// <summary>
    /// Registers every .mdl and .slx file in the given folders with the project, as the MATLAB workspace's
    /// Add to DB does. A file already registered is updated in place, so this can be repeated.
    /// </summary>
    public static IReadOnlyList<string> RegisterModels(string databasePath, string projectId, IEnumerable<string> folders)
    {
        var store = new SimulinkModelStore(databasePath);
        var registered = new List<string>();
        foreach (var folder in folders)
        {
            if (!Directory.Exists(folder)) throw new DirectoryNotFoundException("Folder not found: " + folder);
            foreach (var file in Directory.EnumerateFiles(folder).Order())
            {
                if (Path.GetExtension(file).ToLowerInvariant() is not (".mdl" or ".slx")) continue;
                store.Register(projectId, file);
                registered.Add(Path.GetFullPath(file));
            }
        }
        return registered;
    }

    /// <summary>Baseline number at the front of a stored title, e.g. "MR-T01" from "MR-T01 Actionable awareness".</summary>
    public static string Number(string title) => title.Split(' ', 2)[0];

    private static Dictionary<string, string> SeedSystems(JObject baseline, string database, string project, List<string> created)
    {
        var store = new SystemsLibraryStore(database);
        var ids = store.Load(project).Where(s => s.Name is not null).GroupBy(s => s.Name!).ToDictionary(g => g.Key, g => g.First().ID!);
        void Visit(JToken node, string? parentId)
        {
            var name = (string)node["name"]!;
            if (!ids.TryGetValue(name, out var id))
            {
                var system = new SE_System { Name = name, Description = (string?)node["description"] ?? "",
                    SystemType = Enum.Parse<SE_System.SystemTypeEnum>((string)node["type"]!) };
                if (parentId is null) store.SaveNew(system, project);
                else store.SaveNewSubsystem(project, parentId, system);
                id = system.ID!;
                ids[name] = id;
                created.Add("System: " + name);
            }
            foreach (var child in node["children"] ?? new JArray()) Visit(child, id);
        }
        Visit(baseline["systems"]!, null);
        return ids;
    }

    private static Dictionary<string, string> SeedMissions(JObject baseline, string database, string project, List<string> created)
    {
        var store = new MissionsStore(database);
        var existing = store.Load(project).ToDictionary(m => m.MissionName, m => m.MissionID);
        var ids = new Dictionary<string, string>();
        foreach (var m in baseline["missions"]!)
        {
            var name = (string)m["name"]!;
            if (!existing.TryGetValue(name, out var id))
            {
                var mission = new Mission { MissionName = name, Description = (string)m["description"]!,
                    Narrative = (string)m["narrative"]!, Theme = (string)m["theme"]! };
                store.Create(project, mission);
                id = mission.MissionID;
                created.Add("Mission: " + name);
            }
            ids[(string)m["key"]!] = id;
        }
        return ids;
    }

    private static Dictionary<string, string> SeedRequirements(JObject baseline, string database, string project,
        Dictionary<string, string> missionIds, List<string> created)
    {
        var store = new RequirementsStore(database);
        var ids = new Dictionary<string, string>();
        foreach (var (key, missionId) in missionIds)
        {
            var existing = store.Load(project, missionId);
            foreach (var r in existing.MissionRequirements) ids[Number(r.Title!)] = r.ID!;
            foreach (var r in existing.SystemRequirements) ids[r.RequirementNumber] = RequirementsStore.GetRecordId(r);
            // System requirements first, so each mission requirement can carry its derived ones.
            var systemModels = new Dictionary<string, SystemRequirement>();
            foreach (var s in baseline["system_requirements"]!.Where(s => (string)s["mission"]! == key))
            {
                var number = (string)s["number"]!;
                var model = new SystemRequirement(number, number + " " + (string)s["title"]!, (string)s["text"]!,
                    Enum.Parse<SE_RequirementType>((string)s["type"]!))
                {
                    Verification = Enum.Parse<VerificationMethod>((string)s["verification"]!),
                    Priority = Enum.Parse<RequirementPriority>((string)s["priority"]!)
                };
                foreach (var system in s["allocated_to"]!) model.AllocatedToPhysical.Add(new PhysicalComponent((string)system!));
                systemModels[number] = model;
                if (ids.ContainsKey(number)) continue;
                ids[number] = store.Save(project, missionId, RequirementKind.SystemRequirement, model.Title, null, model);
                created.Add("System requirement: " + number);
            }
            foreach (var m in baseline["mission_requirements"]!.Where(m => (string)m["mission"]! == key))
            {
                var number = (string)m["number"]!;
                if (ids.ContainsKey(number)) continue;
                var title = number + " " + (string)m["title"]!;
                var model = new MissionRequirement(Guid.NewGuid().ToString(), title)
                    { Name = title, MyType = Requirement.RequirementTypeEnum.Mission, Then = (string)m["text"]! };
                model.RequirementId = model.ID;
                foreach (var s in baseline["system_requirements"]!)
                    if (s["derived_from"]!.Any(d => (string)d! == number) && systemModels.TryGetValue((string)s["number"]!, out var derived))
                        model.AddSystemRequirement(derived);
                ids[number] = store.Save(project, missionId, RequirementKind.MissionRequirement, title, null, model);
                created.Add("Mission requirement: " + number);
            }
        }
        return ids;
    }

    private static Dictionary<string, string> SeedStakeholders(JObject baseline, string database, string project,
        Dictionary<string, string> missionIds, Dictionary<string, string> requirementIds, List<string> created)
    {
        var store = new MissionsStore(database);
        var properties = new StakeholderPropertyStore(database);
        var missions = store.Load(project).ToDictionary(m => m.MissionID);
        var ids = store.LoadProjectElements(project, MissionElement.ElementTypeEnum.Stakeholder)
            .GroupBy(e => e.Name!).ToDictionary(g => g.Key, g => g.First().MissionElementID!);
        foreach (var m in baseline["missions"]!)
        {
            var mission = missions[missionIds[(string)m["key"]!]];
            foreach (var key in m["stakeholders"]!)
            {
                var person = baseline["stakeholders"]!.Single(s => (string)s["id"]! == (string)key!);
                var name = (string)person["name"]!;
                if (mission.Elements.Any(e => e.MyType == MissionElement.ElementTypeEnum.Stakeholder && e.Name == name)) continue;
                if (ids.TryGetValue(name, out var elementId)) store.AddExistingElement(project, mission, elementId);
                else
                {
                    var element = new MissionElement { Name = name, MyType = MissionElement.ElementTypeEnum.Stakeholder,
                        Description = $"{person["role"]}. {person["banner"]} Source: {person["source"]}.".Replace(".  ", ". ") };
                    store.AddElement(project, mission, element);
                    ids[name] = element.MissionElementID!;
                    created.Add("Stakeholder: " + name);
                }
            }
        }
        foreach (var n in baseline["needs"]!)
        {
            var person = baseline["stakeholders"]!.Single(s => (string)s["id"]! == (string)n["stakeholder"]!);
            var owner = ids[(string)person["name"]!];
            var needId = (string)n["id"]!;
            if (properties.LoadNeeds(project, owner).Any(x => x.NeedID == needId)) continue;
            var requirement = baseline["mission_requirements"]!.First(m => m["needs"]!.Any(x => (string)x! == needId));
            var number = (string)requirement["number"]!;
            properties.SaveNeed(project, owner, new StakeholderNeedsStatementProperty(
                Guid.NewGuid().ToString(), needId + " " + (string)n["scene"]!, needId,
                $"{n["normalized"]} Initial allocation: {n["allocation"]}. Source wording: {n["source_wording"]}.",
                (string)n["as_a"]!, (string)n["i_need"]!, (string)n["so_that"]!, false, (string)person["role"]!,
                requirementIds[number], number + " " + (string)requirement["title"]!));
            created.Add("Need: " + needId);
        }
        return ids;
    }

    private static void SeedUseCases(JObject baseline, string database, string project,
        Dictionary<string, string> missionIds, Dictionary<string, string> requirementIds, List<string> created)
    {
        var store = new MissionsStore(database);
        var missions = store.Load(project).ToDictionary(m => m.MissionID);
        foreach (var u in baseline["use_cases"]!)
        {
            var mission = missions[missionIds[(string)u["mission"]!]];
            var name = (string)u["id"]! + " " + (string)u["name"]!;
            if (mission.Elements.Any(e => e.MyType == MissionElement.ElementTypeEnum.UseCase && e.Name == name)) continue;
            var need = (string)u["need"]!;
            var associated = baseline["mission_requirements"]!.Where(m => m["needs"]!.Any(x => (string)x! == need))
                .Select(m => $"{requirementIds[(string)m["number"]!]}|{m["number"]} {m["title"]}");
            var details = new Dictionary<string, string>
            {
                ["SysML.Steps"] = string.Join('\n', u["steps"]!.Select(s => (string)s!)),
                ["SysML.Tags"] = string.Join('\n', new[] { "OOSEM", "NEED " + need }),
                ["SysML.Metadata"] = "PrimaryActor=" + (string)u["actor"]! + "\nBaseline=" + (string)baseline["meta"]!["baseline"]!,
                ["SysML.AssociatedRequirements"] = string.Join('\n', associated)
            };
            store.AddElement(project, mission, new MissionElement { Name = name, Description = (string)u["description"]!,
                MyType = MissionElement.ElementTypeEnum.UseCase }, details);
            created.Add("Use case: " + (string)u["id"]!);
        }
    }

    private static string SeedWbs(JObject baseline, string database, string project, Dictionary<string, string> systemIds, List<string> created)
    {
        var definition = baseline["wbs"]!;
        var store = new WbsStore(database);
        var name = (string)definition["name"]!;
        var record = store.Load(project).FirstOrDefault(w => w.Name == name);
        if (record is null)
        {
            record = store.Create(project, name, (string)definition["version"]!, (int)definition["control_account_level"]!,
                new WBS_Manager(), systemId: systemIds[(string)definition["mapped_system"]!]);
            created.Add("WBS: " + name);
        }
        var elements = new WbsElementStore(database);
        var codes = elements.Load(project, record.Id).Select(e => e.Code).ToHashSet();
        foreach (var e in definition["elements"]!)
        {
            var code = (string)e["code"]!;
            if (codes.Contains(code)) continue;
            elements.Save(project, new WBS_Element { WbsId = record.Id, Code = code, Name = (string)e["name"]!,
                Description = (string)e["description"]!, ElementType = Enum.Parse<MissionElement.ElementTypeEnum>((string)e["type"]!) }, true);
            created.Add("WBS element: " + code);
        }
        return record.Id;
    }

    private static void SeedAnalyses(JObject baseline, string database, string project, List<string> created)
    {
        var analyses = new AnalysesStore(database);
        var datcom = new DatcomAnalysisCatalog(new DatcomModelsStore(database));
        var names = analyses.Load(project).Select(a => a.Name).Concat(datcom.Load(project).Select(a => a.Name)).ToHashSet();
        foreach (var a in baseline["analyses"]!)
        {
            var name = (string)a["name"]!;
            if (names.Contains(name)) continue;
            var description = $"{a["id"]}. {a["description"]} Requirements: {string.Join(", ", a["requirements"]!)}.";
            if ((string)a["type"]! == "Datcom") datcom.Create(project, name, description);
            else analyses.Create(project, name, description, Enum.Parse<AnalysisModelType>((string)a["type"]!));
            created.Add("Analysis: " + (string)a["id"]!);
        }
        var simulations = new SimulationsStore(database);
        var simulation = baseline["simulation"]!;
        if (simulations.Load(project).All(s => s.Name != (string)simulation["name"]!))
        {
            simulations.Create(project, (string)simulation["name"]!, (string)simulation["description"]!, null);
            created.Add("Simulation: " + (string)simulation["name"]!);
        }
    }
}
