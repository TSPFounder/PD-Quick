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
    private readonly RequirementsStore _requirementsStore = new();
    public ObservableCollection<MissionRequirement> MissionRequirements { get; } = new();
    public ObservableCollection<SystemRequirement> SystemRequirements { get; } = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EditMissionRequirementCommand))]
    [NotifyCanExecuteChangedFor(nameof(RemoveMissionRequirementCommand))]
    private MissionRequirement? _selectedMissionRequirement;
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EditSystemRequirementCommand))]
    [NotifyCanExecuteChangedFor(nameof(RemoveSystemRequirementCommand))]
    private SystemRequirement? _selectedSystemRequirement;
    [ObservableProperty] private string _requirementsStatus = "Select a mission to manage its requirements.";

    partial void OnSelectedMissionChanged(Mission? value)
    {
        CreateDocumentsCommand.NotifyCanExecuteChanged();
        CreateMissionRequirementCommand.NotifyCanExecuteChanged();
        CreateSystemRequirementCommand.NotifyCanExecuteChanged();
        RefreshRequirements();
    }

    partial void OnSelectedMissionRequirementChanged(MissionRequirement? value)
    {
        if (SelectedMission is { } mission) mission.CurrentMissionRequirement = value;
    }

    [RelayCommand]
    public void RefreshRequirements()
    {
        var missionId = SelectedMissionRequirement?.ID;
        var systemId = SelectedSystemRequirement is { } selected ? RequirementsStore.GetRecordId(selected) : null;
        SelectedMissionRequirement = null;
        SelectedSystemRequirement = null;
        MissionRequirements.Clear();
        SystemRequirements.Clear();
        if (SelectedMission is not { } mission)
        {
            RequirementsStatus = "Select a mission to manage its requirements.";
            return;
        }
        try
        {
            var rows = _requirementsStore.Load(World.WorldId, mission.MissionID);
            mission.MissionRequirements.Clear();
            foreach (var requirement in rows.MissionRequirements)
            {
                MissionRequirements.Add(requirement);
                mission.MissionRequirements.Add(requirement);
            }
            foreach (var requirement in rows.SystemRequirements) SystemRequirements.Add(requirement);
            SelectedMissionRequirement = MissionRequirements.FirstOrDefault(r => r.ID == missionId);
            SelectedSystemRequirement = SystemRequirements.FirstOrDefault(r => RequirementsStore.GetRecordId(r) == systemId);
            RequirementsStatus = $"{MissionRequirements.Count} mission requirements and {SystemRequirements.Count} system requirements for {mission.MissionName}.";
        }
        catch (Exception ex) { RequirementsStatus = "Could not load requirements: " + ex.Message; }
    }

    [RelayCommand(CanExecute = nameof(HasSelectedMission))]
    private void CreateDocuments()
    {
        if (SelectedMission is not { } mission) return;
        new RequirementsDocumentsWindow(_requirementsStore, World.WorldId, World.Name, mission)
            { Owner = Application.Current?.MainWindow }.ShowDialog();
    }
    private bool HasMissionRequirement() => SelectedMission is not null && SelectedMissionRequirement is not null;
    private bool HasSystemRequirement() => SelectedMission is not null && SelectedSystemRequirement is not null;

    [RelayCommand(CanExecute = nameof(HasSelectedMission))]
    private void CreateMissionRequirement() => ShowRequirementPopup(RequirementKind.MissionRequirement);
    [RelayCommand(CanExecute = nameof(HasSelectedMission))]
    private void CreateSystemRequirement() => ShowRequirementPopup(RequirementKind.SystemRequirement);
    [RelayCommand(CanExecute = nameof(HasMissionRequirement))]
    private void EditMissionRequirement()
    {
        if (SelectedMissionRequirement is { } requirement)
            ShowRequirementPopup(RequirementKind.MissionRequirement, requirement.ID, requirement.Title);
    }
    [RelayCommand(CanExecute = nameof(HasSystemRequirement))]
    private void EditSystemRequirement()
    {
        if (SelectedSystemRequirement is { } requirement)
            ShowRequirementPopup(RequirementKind.SystemRequirement, RequirementsStore.GetRecordId(requirement), requirement.Title);
    }

    private void ShowRequirementPopup(RequirementKind kind, string? id = null, string? title = null)
    {
        if (SelectedMission is not { } mission) return;
        var popup = new RequirementWindow(_requirementsStore, World.WorldId, mission, kind, id, title)
            { Owner = Application.Current?.MainWindow };
        if (popup.ShowDialog() != true) return;
        RefreshRequirements();
        if (kind == RequirementKind.MissionRequirement)
            SelectedMissionRequirement = MissionRequirements.FirstOrDefault(r => r.ID == popup.SavedRequirementId);
        else SelectedSystemRequirement = SystemRequirements.FirstOrDefault(r => RequirementsStore.GetRecordId(r) == popup.SavedRequirementId);
    }

    [RelayCommand(CanExecute = nameof(HasMissionRequirement))]
    private void RemoveMissionRequirement() =>
        RemoveRequirement(RequirementKind.MissionRequirement, SelectedMissionRequirement?.ID, SelectedMissionRequirement?.Title);
    [RelayCommand(CanExecute = nameof(HasSystemRequirement))]
    private void RemoveSystemRequirement() =>
        RemoveRequirement(RequirementKind.SystemRequirement, SelectedSystemRequirement is { } selected ? RequirementsStore.GetRecordId(selected) : null, SelectedSystemRequirement?.Title);

    private void RemoveRequirement(RequirementKind kind, string? id, string? title)
    {
        if (SelectedMission is not { } mission || id is null) return;
        if (MessageBox.Show($"Remove '{title}' from {mission.MissionName}?", "Remove Requirement",
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        try
        {
            var removed = _requirementsStore.Remove(World.WorldId, mission.MissionID, kind, id);
            RefreshRequirements();
            RequirementsStatus = removed ? "Requirement removed." : "The requirement was already removed.";
        }
        catch (Exception ex) { RequirementsStatus = "Could not remove requirement: " + ex.Message; }
    }
}
