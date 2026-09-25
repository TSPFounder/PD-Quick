using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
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
    private SysMlProject? _selectedSysMlProject;

    [RelayCommand]
    public void RefreshSysMlProjects()
    {
        try
        {
            var id = SelectedSysMlProject?.Id;
            var projects = _sysMlStore.Load(World.WorldId);
            SysMlProjects.Clear();
            foreach (var project in projects) SysMlProjects.Add(project);
            SelectedSysMlProject = projects.FirstOrDefault(p => p.Id == id);
            SysMlStatus = projects.Count == 0 ? "No UModel projects have been created for this project."
                : $"{projects.Count} UModel projects in this project.";
        }
        catch (Exception ex) { SysMlStatus = "Could not load UModel projects: " + ex.Message; }
    }

    [RelayCommand]
    private async Task CreateSysMlProjectAsync()
    {
        var name = string.IsNullOrWhiteSpace(SysMlName) ? $"{World.Name} - SysML" : SysMlName.Trim();
        var description = SysMlDescription;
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
    }

    private bool CanOpenSysMlProject() => SelectedSysMlProject is not null;

    [RelayCommand(CanExecute = nameof(CanOpenSysMlProject))]
    private void OpenSysMlProject()
    {
        var project = SelectedSysMlProject;
        if (project is null) return;
        try
        {
            if (!File.Exists(project.UModelProjectPath))
                throw new FileNotFoundException("The UModel project file was not found.", project.UModelProjectPath);
            Process.Start(new ProcessStartInfo(project.UModelProjectPath) { UseShellExecute = true });
            SysMlStatus = $"Opening {project.Name}.";
        }
        catch (Exception ex) { SysMlStatus = "Could not open UModel project: " + ex.Message; }
    }
}
