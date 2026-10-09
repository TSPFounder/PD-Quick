using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PDQStudio.Services;

namespace PDQStudio.ViewModels;
public sealed partial class WorldDetailViewModel
{
    private readonly SysMlStore _sysMlStore = new();
    public ObservableCollection<SysMlProject> SysMlProjects { get; } = new();
    [ObservableProperty] private string _sysMlName = "";
    [ObservableProperty] private string _sysMlDescription = "";
    [ObservableProperty] private string _sysMlStatus = "";
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenSysMlProjectCommand))]
    [NotifyCanExecuteChangedFor(nameof(RemoveSysMlProjectCommand))]
    private SysMlProject? _selectedSysMlProject;
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenSysMlProjectCommand))]
    [NotifyCanExecuteChangedFor(nameof(CreateSysMlProjectCommand))]
    [NotifyCanExecuteChangedFor(nameof(RemoveSysMlProjectCommand))]
    private bool _isSysMlBusy;

    [RelayCommand]
    public void RefreshSysMlProjects()
    {
        if (IsSysMlBusy) return;
        try
        {
            var id = SelectedSysMlProject?.Id;
            var projects = _sysMlStore.LoadForProject(World.WorldId, UModelProjectPath);
            SysMlProjects.Clear();
            foreach (var project in projects) SysMlProjects.Add(project);
            SelectedSysMlProject = projects.FirstOrDefault(p => p.Id == id) ?? projects.FirstOrDefault();
            SysMlStatus = projects.Count == 0 ? "No UModel projects have been created for this project."
                : $"{projects.Count} UModel projects in this project.";
        }
        catch (Exception ex) { SysMlStatus = "Could not load UModel projects: " + ex.Message; }
    }

    private bool CanCreateSysMlProject() => !IsSysMlBusy;

    [RelayCommand(CanExecute = nameof(CanCreateSysMlProject))]
    private async Task CreateSysMlProjectAsync()
    {
        var name = string.IsNullOrWhiteSpace(SysMlName) ? $"{World.Name} - SysML" : SysMlName.Trim();
        var description = SysMlDescription;
        IsSysMlBusy = true;
        SysMlStatus = "Creating UModel project…";
        // Render status before calling the native API, and retain WPF's STA thread.
        await Dispatcher.Yield(DispatcherPriority.Background);
        try
        {
            using var creator = new SysML.SysmlDiagramCreator(visible: true, leaveOpen: true);
            var project = _sysMlStore.Create(World.WorldId, name, description, creator.CreateProject);
            SysMlProjects.Add(project);
            SelectedSysMlProject = project;
            SysMlName = "";
            SysMlDescription = "";
            SysMlStatus = $"Created {project.Name}.";
        }
        catch (Exception ex) { SysMlStatus = "Could not create UModel project: " + ex.Message; }
        finally { IsSysMlBusy = false; }
    }

    private bool CanOpenSysMlProject() => !IsSysMlBusy && SelectedSysMlProject is not null;

    [RelayCommand(CanExecute = nameof(CanOpenSysMlProject))]
    private async Task OpenSysMlProjectAsync()
    {
        var project = SelectedSysMlProject;
        if (project is null) return;
        IsSysMlBusy = true;
        SysMlStatus = $"Opening {project.Name} in UModel…";
        await Dispatcher.Yield(DispatcherPriority.Background);
        try
        {
            if (!File.Exists(project.UModelProjectPath))
                throw new FileNotFoundException("The UModel project file was not found.", project.UModelProjectPath);
            using var editor = new SysML.SysmlDiagramCreator(visible: true, leaveOpen: true);
            editor.OpenProject(project.UModelProjectPath);
            SysMlStatus = $"Opened {project.Name} in UModel.";
        }
        catch (Exception ex) { SysMlStatus = "Could not open UModel project: " + ex.Message; }
        finally { IsSysMlBusy = false; }
    }

    private bool CanRemoveSysMlProject() => !IsSysMlBusy && SelectedSysMlProject is not null;
    [RelayCommand(CanExecute = nameof(CanRemoveSysMlProject))]
    private void RemoveSysMlProject()
    {
        if (SelectedSysMlProject is not { } project) return;
        if (MessageBox.Show($"Remove '{project.Name}' from this project and the database? Its UModel file will be retained.",
            "Remove SysML Project", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        try
        {
            if (!_sysMlStore.Remove(World.WorldId.ToString(), project.Id))
                throw new InvalidOperationException("The selected SysML project is no longer in this project.");
            RefreshSysMlProjects();
            SysMlStatus = $"Removed {project.Name}. Its UModel file was retained.";
        }
        catch (Exception ex) { SysMlStatus = "Could not remove SysML project: " + ex.Message; }
    }
}
