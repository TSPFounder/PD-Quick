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
    private void ShowProjectSystemPopup(bool existing, string? editSystemId = null)
    {
        var popup = new ProjectSystemWindow(_projectSystemsStore, World.WorldId.ToString(), existing, editSystemId)
        { Owner = Application.Current?.MainWindow };
        if (popup.ShowDialog() != true) return;
        RefreshProjectSystems();
        SelectedProjectSystem = ProjectSystems.FirstOrDefault(s => s.ID == popup.SavedSystemId);
    }
}