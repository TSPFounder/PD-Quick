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
    private SE_System? _selectedProjectSystem;
    [ObservableProperty] private string _systemsStatus = "";

    [RelayCommand]
    public void RefreshProjectSystems()
    {
        try
        {
            var selectedId = SelectedProjectSystem?.ID;
            var rows = _projectSystemsStore.Load(World.WorldId.ToString());
            ProjectSystems.Clear();
            foreach (var row in rows) ProjectSystems.Add(row);
            SelectedProjectSystem = rows.FirstOrDefault(s => s.ID == selectedId);
            SystemsStatus = rows.Count == 0 ? "No systems have been added to this project." : $"{rows.Count} systems in this project.";
        }
        catch (Exception ex) { SystemsStatus = "Could not load project systems: " + ex.Message; }
    }
    [RelayCommand]
    private void NewProjectSystem() => ShowProjectSystemPopup(false);
    [RelayCommand]
    private void AddProjectSystemFromDb() => ShowProjectSystemPopup(true);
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
    private void ShowProjectSystemPopup(bool existing, string? editSystemId = null)
    {
        var popup = new ProjectSystemWindow(_projectSystemsStore, World.WorldId.ToString(), existing, editSystemId)
        { Owner = Application.Current?.MainWindow };
        if (popup.ShowDialog() != true) return;
        RefreshProjectSystems();
        SelectedProjectSystem = ProjectSystems.FirstOrDefault(s => s.ID == popup.SavedSystemId);
    }
}
