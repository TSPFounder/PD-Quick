using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Windows.Threading;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.ViewModels;

public sealed class ProjectHierarchyNode
{
    public string Label { get; }
    public ObservableCollection<ProjectHierarchyNode> Children { get; } = new();
    public bool IsExpanded { get; set; }
    public int TabIndex { get; }
    public string Kind { get; }
    public string? Id { get; }
    public string? OwnerId { get; }
    public ProjectHierarchyNode(string label, bool expanded = false, int tabIndex = 0, string kind = "tab", string? id = null, string? ownerId = null)
    { Label = label; IsExpanded = expanded; TabIndex = tabIndex; Kind = kind; Id = id; OwnerId = ownerId; }
    public ProjectHierarchyNode Add(string label, bool expanded = false, int? tabIndex = null, string kind = "tab", string? id = null, string? ownerId = null)
    { var n = new ProjectHierarchyNode(label, expanded, tabIndex ?? TabIndex, kind, id, ownerId); Children.Add(n); return n; }
}

public sealed partial class WorldDetailViewModel
{
    public ObservableCollection<ProjectHierarchyNode> ProjectHierarchy { get; } = new();
    private bool _hierarchyQueued;

    private void InitializeProjectHierarchy()
    {
        foreach (INotifyCollectionChanged collection in new INotifyCollectionChanged[] { Tiles, ProjectMissions, MissionRequirements, SystemRequirements, ProjectSystems, Designs, Analyses, Simulations, SysMlProjects, ProjectWbs })
            collection.CollectionChanged += (_, _) => QueueProjectHierarchyRefresh();
        RefreshProjectHierarchy();
    }

    internal void QueueProjectHierarchyRefresh()
    {
        if (_hierarchyQueued) return;
        _hierarchyQueued = true;
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
        {
            _hierarchyQueued = false;
            RefreshProjectHierarchy();
        }));
    }

    private void RefreshProjectHierarchy()
    {
        var root = new ProjectHierarchyNode(World.Name, true);
        var apps = root.Add("Apps");
        foreach (var tile in Tiles) apps.Add(tile.Title, kind: "app", id: tile.StageId, ownerId: tile.ToolId);
        var missions = root.Add("Missions", tabIndex: 1);
        foreach (var mission in ProjectMissions)
        {
            var m = missions.Add(mission.MissionName, kind: "mission", id: mission.MissionID);
            foreach (var item in mission.Elements) m.Add(item.Name ?? "Unnamed mission element", kind: "mission-element", id: item.MissionElementID, ownerId: mission.MissionID);
        }
        var requirements = root.Add("Requirements", tabIndex: 2);
        foreach (var mission in ProjectMissions)
        {
            var m = requirements.Add(mission.MissionName, kind: "requirement-mission", id: mission.MissionID);
            try
            {
                var rows = _requirementsStore.Load(World.WorldId, mission.MissionID);
                var mr = m.Add("Mission requirements", kind: "requirement-mission", id: mission.MissionID);
                foreach (var item in rows.MissionRequirements) mr.Add(item.Title ?? "Untitled requirement", kind: "mission-requirement", id: item.ID, ownerId: mission.MissionID);
                var sr = m.Add("System requirements", kind: "requirement-mission", id: mission.MissionID);
                foreach (var item in rows.SystemRequirements) sr.Add(item.Title ?? "Untitled requirement", kind: "system-requirement", id: RequirementsStore.GetRecordId(item), ownerId: mission.MissionID);
            }
            catch (Exception ex) { m.Add("Unable to load: " + ex.Message); }
        }
        var systems = root.Add("Systems", tabIndex: 3);
        var all = _allProjectSystems;
        var ids = all.Where(s => !string.IsNullOrEmpty(s.ID)).ToDictionary(s => s.ID!, StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        void AddSystem(ProjectHierarchyNode parent, SE_System system, HashSet<string> ancestors)
        {
            if (system.ID is not { } id || !ancestors.Add(id)) return;
            seen.Add(id);
            var n = parent.Add(system.Name ?? "Unnamed system", kind: "system", id: id);
            foreach (var child in system.Subsystems.Where(s => s.ID is not null && ids.ContainsKey(s.ID))) AddSystem(n, child, new HashSet<string>(ancestors, StringComparer.Ordinal));
            foreach (var component in system.Components) n.Add(component.Name ?? "Unnamed component", kind: "system-component", id: component.ID, ownerId: id);
        }
        foreach (var system in all.Where(s => s.ParentSystem?.ID is not { } id || !ids.ContainsKey(id))) AddSystem(systems, system, new HashSet<string>(StringComparer.Ordinal));
        foreach (var system in all.Where(s => s.ID is not null && !seen.Contains(s.ID))) AddSystem(systems, system, new HashSet<string>(StringComparer.Ordinal));
        var designs = root.Add("Designs", tabIndex: 4);
        var designNodes = Designs.ToDictionary(d => d.Id, d => new ProjectHierarchyNode(d.Model.Name ?? "Unnamed design", tabIndex: 4, kind: "design", id: d.Id), StringComparer.Ordinal);
        var parents = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            var assemblies = new FusionCadObjectStore().LoadForProject(World.WorldId, "Assembly");
            var linked = assemblies.Where(a => a.DesignId is not null && designNodes.ContainsKey(a.DesignId)).ToList();
            var byAssembly = linked.ToDictionary(a => a.Id, StringComparer.Ordinal);
            foreach (var entry in linked)
            {
                if (entry.Model is not CAD.CAD_Assembly assembly) continue;
                var node = designNodes[entry.DesignId!];
                foreach (var component in assembly.MyComponents ?? []) node.Add(component.Name ?? "Unnamed component", kind: "design", id: entry.DesignId);
                var parentRef = assembly.MyParentAssembly;
                if (parentRef is null) continue;
                FusionCadObject? parent = null;
                if (parentRef.AssemblyId is { } id) byAssembly.TryGetValue(id, out parent);
                if (parent is null && !string.IsNullOrWhiteSpace(parentRef.Name))
                {
                    var matches = linked.Where(a => string.Equals(a.Name, parentRef.Name, StringComparison.OrdinalIgnoreCase)).ToList();
                    if (matches.Count == 1) parent = matches[0];
                }
                if (parent?.DesignId is { } parentId && parentId != entry.DesignId) parents[entry.DesignId!] = parentId;
            }
        }
        catch (Exception ex) { designs.Add("Unable to load assembly relationships: " + ex.Message); }
        foreach (var design in Designs)
        {
            var path = new HashSet<string>(StringComparer.Ordinal) { design.Id };
            var cursor = design.Id;
            while (parents.TryGetValue(cursor, out var next) && path.Add(next)) cursor = next;
            if (parents.TryGetValue(design.Id, out var parent) && path.Contains(parent) && !parents.ContainsKey(cursor))
                designNodes[parent].Children.Add(designNodes[design.Id]);
            else designs.Children.Add(designNodes[design.Id]);
        }
        var analysis = root.Add("Analysis", tabIndex: 5);
        foreach (var item in Analyses) analysis.Add(item.Name, kind: "analysis", id: item.Id);
        var simulations = root.Add("Simulations", tabIndex: 6);
        foreach (var item in Simulations) simulations.Add(item.Name, kind: "simulation", id: item.Id);
        var sysml = root.Add("SysML", tabIndex: 7);
        var sysmlNodes = SysMlProjects.ToDictionary(item => item.Id, item => sysml.Add(item.Name, kind: "sysml", id: item.Id), StringComparer.Ordinal);
        try
        {
            using var db = new Microsoft.Data.Sqlite.SqliteConnection(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder { DataSource = _wbsStore.DatabasePath, Mode = Microsoft.Data.Sqlite.SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
            db.Open();
            using var exists = db.CreateCommand();
            exists.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='OOSEMCreatedDiagrams'";
            if (Convert.ToInt64(exists.ExecuteScalar()) > 0)
            {
                using var cmd = db.CreateCommand();
                cmd.CommandText = "SELECT UModelProjectId,Title FROM OOSEMCreatedDiagrams WHERE ProjectId=$project ORDER BY Title COLLATE NOCASE";
                cmd.Parameters.AddWithValue("$project", World.WorldId);
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    var owner = reader.IsDBNull(0) ? "" : reader.GetString(0);
                    (sysmlNodes.TryGetValue(owner, out var target) ? target : sysml).Add(reader.GetString(1), kind: "sysml-diagram", id: owner);
                }
            }
        }
        catch (Exception ex) { sysml.Add("Unable to load diagrams: " + ex.Message); }
        var wbs = root.Add("WBS", tabIndex: 8);
        foreach (var item in ProjectWbs)
        {
            var node = wbs.Add(item.Name, kind: "wbs", id: item.Id);
            try
            {
                var elements = new WbsElementStore(_wbsStore.DatabasePath).Load(item.ProjectId, item.Id);
                var byCode = new Dictionary<string, ProjectHierarchyNode>(StringComparer.OrdinalIgnoreCase);
                foreach (var element in elements)
                {
                    var label = element.Code + " " + element.Name;
                    var dot = element.Code.LastIndexOf('.');
                    var parent = dot > 0 ? element.Code[..dot] : "";
                    if (parent == "1" && !byCode.ContainsKey(parent) && byCode.ContainsKey("1.0")) parent = "1.0";
                    var target = byCode.TryGetValue(parent, out var p) ? p : node;
                    byCode[element.Code] = target.Add(label, kind: "wbs-element", id: element.Id, ownerId: item.Id);
                }
            }
            catch (Exception ex) { node.Add("Unable to load: " + ex.Message); }
        }
        var make = root.Add("Make", tabIndex: 9);
        var facility = make.Add("Manufacturing Facility", kind: "facility");
        try
        {
            foreach (var tool in new ManufacturingToolStore().Load(World.WorldId)) facility.Add(tool.Name, kind: "facility");
        }
        catch (Exception ex) { facility.Add("Unable to load: " + ex.Message); }
        if (ProjectHierarchy.FirstOrDefault() is { } oldRoot) PreserveExpansion(oldRoot, root);
        ProjectHierarchy.Clear();
        ProjectHierarchy.Add(root);
    }

    private static void PreserveExpansion(ProjectHierarchyNode oldNode, ProjectHierarchyNode newNode)
    {
        newNode.IsExpanded = oldNode.IsExpanded;
        foreach (var node in newNode.Children)
            if (oldNode.Children.FirstOrDefault(old => old.Label == node.Label) is { } previous)
                PreserveExpansion(previous, node);
    }

    public void OpenProjectHierarchyNode(ProjectHierarchyNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        SelectedTabIndex = node.TabIndex;
        try
        {
            switch (node.Kind)
            {
                case "app":
                    var tile = Tiles.FirstOrDefault(x => x.StageId == node.Id && x.ToolId == node.OwnerId);
                    if (tile is not null) OpenWorkspace(tile);
                    break;
                case "mission":
                case "mission-element":
                    var missionId = node.Kind == "mission" ? node.Id : node.OwnerId;
                    SelectedMission = ProjectMissions.FirstOrDefault(m => m.MissionID == missionId);
                    if (SelectedMission is { } mission)
                    {
                        if (node.Kind == "mission-element") mission.CurrentElement = mission.Elements.FirstOrDefault(e => e.MissionElementID == node.Id);
                        ShowMissionPopup(mission, node.Kind == "mission-element" ? node.Id : null);
                    }
                    break;
                case "requirement-mission":
                    SelectedMission = ProjectMissions.FirstOrDefault(m => m.MissionID == node.Id);
                    break;
                case "mission-requirement":
                case "system-requirement":
                    var kind = node.Kind == "mission-requirement" ? RequirementKind.MissionRequirement : RequirementKind.SystemRequirement;
                    if (node.OwnerId is not null && node.Id is not null && ShowRequirement(node.OwnerId, kind, node.Id))
                        ShowRequirementPopup(kind, node.Id, node.Label);
                    break;
                case "system":
                case "system-component":
                    SelectedSystemWbsLevel = "All";
                    SelectedProjectSystem = ProjectSystems.FirstOrDefault(s => s.ID == (node.Kind == "system" ? node.Id : node.OwnerId));
                    if (SelectedProjectSystem is not null)
                        ShowProjectSystemPopup(false, SelectedProjectSystem.ID, node.Kind == "system-component" ? node.Id : null);
                    break;
                case "design":
                    SelectedDesign = Designs.FirstOrDefault(d => d.Id == node.Id);
                    if (SelectedDesign is not null) EditFusionProject();
                    break;
                case "analysis":
                    SelectedAnalysis = Analyses.FirstOrDefault(a => a.Id == node.Id);
                    if (SelectedAnalysis is not null) EditAnalysis();
                    break;
                case "simulation":
                    SelectedSimulation = Simulations.FirstOrDefault(s => s.Id == node.Id);
                    if (SelectedSimulation is not null) EditSimulation();
                    break;
                case "sysml":
                case "sysml-diagram":
                    SelectedSysMlProject = SysMlProjects.FirstOrDefault(s => s.Id == node.Id) ?? SelectedSysMlProject;
                    break;
                case "wbs":
                case "wbs-element":
                    var wbsId = node.Kind == "wbs" ? node.Id : node.OwnerId;
                    SelectedWbs = ProjectWbs.FirstOrDefault(w => w.Id == wbsId);
                    if (SelectedWbs is { } record)
                    {
                        var wbs = _wbsStore.Open(World.WorldId, record.Id, WbsManager);
                        var popup = new PDQStudio.Views.WbsWindow(_wbsStore, World.WorldId, WbsManager, record.Name, wbs)
                            { Owner = System.Windows.Application.Current?.MainWindow };
                        if (node.Kind == "wbs-element" && node.Id is not null) popup.SelectElement(node.Id);
                        popup.ShowDialog();
                        QueueProjectHierarchyRefresh();
                    }
                    break;
                case "facility":
                    new PDQStudio.Views.UnrealFacilityWindow(World.WorldId, World.Name)
                        { Owner = System.Windows.Application.Current?.MainWindow }.ShowDialog();
                    QueueProjectHierarchyRefresh();
                    break;
            }
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show("Could not open " + node.Label + ": " + ex.Message, "Project hierarchy", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
        }
    }
}
