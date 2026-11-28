using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PDQStudio.Services;
using PDQStudio.Views;
using SE_Library;
namespace PDQStudio.ViewModels;
public sealed partial class WorldDetailViewModel
{
    private readonly SystemsLibraryStore _projectSystemsStore = new();
    public ObservableCollection<SE_System> ProjectSystems { get; } = new();
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EditSelectedSystemCommand))]
    [NotifyCanExecuteChangedFor(nameof(RemoveProjectSystemCommand))]
    [NotifyCanExecuteChangedFor(nameof(NewSystemItemCommand))]
    [NotifyCanExecuteChangedFor(nameof(AddSystemItemFromDbCommand))]
    [NotifyCanExecuteChangedFor(nameof(SystemItemLibrariesCommand))]
    [NotifyCanExecuteChangedFor(nameof(RefreshSystemItemsCommand))]
    private SE_System? _selectedProjectSystem;
    [ObservableProperty] private string _systemsStatus = "";
    private IReadOnlyList<SE_System> _allProjectSystems = [];
    [ObservableProperty] private IReadOnlyList<string> _systemWbsLevels = new[] { "All", "None" };
    [ObservableProperty] private string _selectedSystemWbsLevel = "All";

    partial void OnSelectedSystemWbsLevelChanged(string value) => ApplySystemWbsFilter(SelectedProjectSystem?.ID);

    private bool MatchesSystemWbsLevel(SE_System system) => SelectedSystemWbsLevel switch
    {
        null or "All" => true,
        "None" => SystemWbsLevel.GetLevel(system) <= 0,
        var level => SystemWbsLevel.GetLevel(system) > 0 && SystemWbsLevel.GetLevel(system).ToString(System.Globalization.CultureInfo.InvariantCulture) == level
    };

    private void ApplySystemWbsFilter(string? selectedId)
    {
        ProjectSystems.Clear();
        foreach (var system in _allProjectSystems.Where(MatchesSystemWbsLevel)) ProjectSystems.Add(system);
        SelectedProjectSystem = ProjectSystems.FirstOrDefault(system => system.ID == selectedId);
        SystemsStatus = _allProjectSystems.Count == 0 ? "No systems have been added to this project."
            : SelectedSystemWbsLevel is null or "All" ? $"{ProjectSystems.Count} systems in this project."
            : $"{ProjectSystems.Count} of {_allProjectSystems.Count} systems shown (WBS Level: {SelectedSystemWbsLevel}).";
    }


    [RelayCommand]
    public void RefreshProjectSystems()
    {
        try
        {
            var selectedId = SelectedProjectSystem?.ID;
            var rows = _projectSystemsStore.LoadProjectSummaries(World.WorldId.ToString());
            var selectedLevel = SelectedSystemWbsLevel ?? "All";
            _allProjectSystems = rows;
            SystemWbsLevels = SystemWbsLevel.Options(rows, selectedLevel);
            SelectedSystemWbsLevel = selectedLevel;
            ApplySystemWbsFilter(selectedId);
        }
        catch (Exception ex) { SystemsStatus = "Could not load project systems: " + ex.Message; }
    }
    [RelayCommand]
    private void NewProjectSystem() => ShowProjectSystemPopup(false);
    [RelayCommand]
    private void AddProjectSystemFromDb() => ShowProjectSystemPopup(true);
    [RelayCommand]
    private void SystemLibraries()
    {
        try
        {
            var popup = new LibraryItemPickerWindow(_projectSystemsStore, World.WorldId.ToString())
            { Owner = Application.Current?.MainWindow };
            if (popup.ShowDialog() != true) return;
            if (popup.SavedAsComponent)
            {
                SystemsStatus = "Component added to the project. Use Subsystems and Components → Add from DB to attach it.";
                return;
            }
            SelectedSystemWbsLevel = "All";
            RefreshProjectSystems();
            SelectedProjectSystem = ProjectSystems.FirstOrDefault(system => system.ID == popup.SavedId);
        }
        catch (Exception ex) { SystemsStatus = "Could not open System Libraries: " + ex.Message; }
    }

    [RelayCommand]
    private void BuildSystemHierarchy()
    {
        try
        {
            var popup = new SystemLibrariesWindow(_projectSystemsStore, World.WorldId.ToString(), id =>
            {
                SelectedSystemWbsLevel = "All";
                RefreshProjectSystems();
                SelectedProjectSystem = ProjectSystems.FirstOrDefault(s => s.ID == id);
            }) { Owner = Application.Current?.MainWindow };
            popup.ShowDialog();
        }
        catch (Exception ex) { SystemsStatus = "Could not open the hierarchy builder: " + ex.Message; }
    }
    private bool CanEditSelectedSystem() => SelectedProjectSystem is not null;
    [RelayCommand(CanExecute = nameof(CanEditSelectedSystem))]
    private void EditSelectedSystem()
    {
        if (SelectedProjectSystem is null) return;
        ShowProjectSystemPopup(false, SelectedProjectSystem.ID);
    }
    private bool CanRemoveProjectSystem() => SelectedProjectSystem is not null;
    [RelayCommand(CanExecute = nameof(CanRemoveProjectSystem))]
    private void RemoveProjectSystem()
    {
        if (SelectedProjectSystem is not { } system) return;
        if (MessageBox.Show($"Remove '{system.Name}' from this project? The system will remain available in the Systems Library.",
            "Remove System", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        try
        {
            if (!_projectSystemsStore.RemoveFromProject(World.WorldId.ToString(), system.ID!))
                throw new InvalidOperationException("The selected system is no longer linked to this project.");
            RefreshProjectSystems();
            SystemsStatus = $"Removed {system.Name} from this project.";
        }
        catch (Exception ex) { SystemsStatus = "Could not remove system: " + ex.Message; }
    }
    private void ShowProjectSystemPopup(bool existing, string? editSystemId = null, string? componentId = null)
    {
        var popup = new ProjectSystemWindow(_projectSystemsStore, World.WorldId.ToString(), existing, editSystemId)
        { Owner = Application.Current?.MainWindow };
        if (componentId is not null) popup.SelectComponent(componentId);
        if (popup.ShowDialog() != true) return;
        RefreshProjectSystems();
        RefreshDesigns();
        SelectedProjectSystem = ProjectSystems.FirstOrDefault(s => s.ID == popup.SavedSystemId);
    }
}
