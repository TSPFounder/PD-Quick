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
    private readonly MissionsStore _missionsStore = new();
    public ObservableCollection<Mission> ProjectMissions { get; } = new();
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EditMissionCommand))]
    [NotifyCanExecuteChangedFor(nameof(FlightPlanCommand))]
    [NotifyCanExecuteChangedFor(nameof(AddMissionElementCommand))]
    [NotifyCanExecuteChangedFor(nameof(RemoveMissionCommand))]
    private Mission? _selectedMission;
    [ObservableProperty] private string _missionsStatus = "";

    [RelayCommand]
    public void RefreshMissions()
    {
        try
        {
            var id = SelectedMission?.MissionID;
            var rows = _missionsStore.Load(World.WorldId);
            ProjectMissions.Clear();
            foreach (var mission in rows) ProjectMissions.Add(mission);
            SelectedMission = rows.FirstOrDefault(m => m.MissionID == id);
            MissionsStatus = rows.Count == 0 ? "No missions have been added to this project."
                : $"{rows.Count} missions in this project.";
        }
        catch (Exception ex) { MissionsStatus = "Could not load missions: " + ex.Message; }
    }

    [RelayCommand]
    private void CreateMission() => ShowMissionPopup(null);

    [RelayCommand(CanExecute = nameof(HasSelectedMission))]
    private void FlightPlan()
    {
        if (SelectedMission is { } mission)
            new FlightPlanWindow(World.WorldId, mission) { Owner = Application.Current?.MainWindow }.ShowDialog();
    }

    private bool HasSelectedMission() => SelectedMission is not null;

    [RelayCommand(CanExecute = nameof(HasSelectedMission))]
    private void EditMission()
    {
        if (SelectedMission is { } mission) ShowMissionPopup(mission);
    }

    [RelayCommand(CanExecute = nameof(HasSelectedMission))]
    private void AddMissionElement()
    {
        var mission = SelectedMission;
        if (mission is null) return;
        var popup = new MissionElementWindow(_missionsStore, World.WorldId, mission)
            { Owner = Application.Current?.MainWindow };
        if (popup.ShowDialog() != true) return;
        var id = mission.MissionID;
        RefreshMissions();
        SelectedMission = ProjectMissions.FirstOrDefault(m => m.MissionID == id);
        if (SelectedMission is { } selected)
            selected.CurrentElement = selected.Elements.FirstOrDefault(e =>
                e.MissionElementID == popup.SavedElement?.MissionElementID);
        RefreshProjectSystems();
        MissionsStatus = $"Added {popup.SavedElement?.Name} to {mission.MissionName}.";
    }
    private void ShowMissionPopup(Mission? mission, string? elementId = null)
    {
        var popup = new MissionWindow(_missionsStore, World.WorldId, mission)
            { Owner = Application.Current?.MainWindow };
        if (elementId is not null) popup.SelectElement(elementId);
        if (popup.ShowDialog() != true) return;
        RefreshMissions();
        SelectedMission = ProjectMissions.FirstOrDefault(m => m.MissionID == popup.SavedMissionId);
    }

    [RelayCommand(CanExecute = nameof(HasSelectedMission))]
    private void RemoveMission()
    {
        var mission = SelectedMission;
        if (mission is null) return;
        if (MessageBox.Show($"Remove '{mission.MissionName}' and its mission elements and requirements from this project?",
            "Remove Mission", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;
        try
        {
            var removed = _missionsStore.Remove(World.WorldId, mission.MissionID);
            RefreshMissions();
            MissionsStatus = removed ? $"Removed {mission.MissionName}." : "This mission was already removed.";
        }
        catch (Exception ex) { MissionsStatus = "Could not remove mission: " + ex.Message; }
    }
}
