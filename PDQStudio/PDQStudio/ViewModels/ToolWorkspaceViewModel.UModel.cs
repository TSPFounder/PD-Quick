using System.IO;
using CommunityToolkit.Mvvm.Input;
using PDQStudio.Services;

namespace PDQStudio.ViewModels;

public sealed partial class ToolWorkspaceViewModel
{
    public System.Collections.ObjectModel.ObservableCollection<DWM.Shared.Tooling.WorldTreeNode> UModelContents { get; } = new();
    private readonly SysMlStore _workspaceSysMlStore;
    private readonly Action<string>? _openUModelProject;
    private bool CanEditUModelProject() => IsUModel && !IsBusy &&
        SelectedNode?.Path is { } path &&
        Path.GetExtension(path).Equals(".ump", StringComparison.OrdinalIgnoreCase) && File.Exists(path);

    private void EditSelectedUModelProject()
    {
        var path = SelectedNode!.Path!;
        try
        {
            if (_openUModelProject is not null) _openUModelProject(path);
            else
            {
                using var editor = new SysML.SysmlDiagramCreator(visible: true, leaveOpen: true);
                editor.OpenProject(path);
            }
            StatusMessage = $"Opened {Path.GetFileName(path)} in UModel.";
        }
        catch (Exception ex) { StatusMessage = "Could not open UModel project: " + ex.Message; }
    }
    private readonly string? _umodelParentProjectId;
    public event Action? UModelProjectAdded;

    private readonly string? _umodelParentProjectName;
    private readonly Action<string>? _createUModelProject;
    private string? _createdUModelProjectPath;

    private bool CanCreateUModelProject() => IsUModel && !IsBusy &&
        !string.IsNullOrWhiteSpace(_umodelParentProjectId) &&
        !string.IsNullOrWhiteSpace(_umodelParentProjectName);

    [RelayCommand(CanExecute = nameof(CanCreateUModelProject))]
    private void CreateUModelProject()
    {
        if (!CanCreateUModelProject()) return;
        IsBusy = true;
        try
        {
            void CreateNative(string path)
            {
                if (_createUModelProject is not null) { _createUModelProject(path); return; }
                using var creator = new SysML.SysmlDiagramCreator(visible: true, leaveOpen: true);
                creator.CreateProject(path);
            }
            var popup = new PDQStudio.Views.NewUModelProjectWindow(_workspaceSysMlStore,
                _umodelParentProjectId!, _umodelParentProjectName!, CreateNative);
            popup.Owner = System.Windows.Application.Current?.Windows.OfType<System.Windows.Window>()
                .FirstOrDefault(w => ReferenceEquals(w.DataContext, this));
            if (popup.ShowDialog() != true || popup.CreatedProject is not { } project) return;
            _createdUModelProjectPath = project.UModelProjectPath;
            RefreshTree();
            SelectedNode = UModelContents.FirstOrDefault(n =>
                string.Equals(n.Path, project.UModelProjectPath, StringComparison.OrdinalIgnoreCase));
            UModelProjectAdded?.Invoke();
            StatusMessage = $"Created {project.Name}. Saved to {project.UModelProjectPath}.";
        }
        catch (Exception ex) { StatusMessage = "Could not create UModel project: " + ex.Message; }
        finally { IsBusy = false; }
    }
    private void AddSavedUModelProjectsToContents()
    {
        if (!IsUModel || string.IsNullOrWhiteSpace(_umodelParentProjectId)) return;
        try
        {
            var paths = new HashSet<string>(Tree.SelectMany(n => n.Descendants())
                .Where(n => n.Path is not null).Select(n => n.Path!), StringComparer.OrdinalIgnoreCase);
            foreach (var project in _workspaceSysMlStore.Load(_umodelParentProjectId))
                if (paths.Add(project.UModelProjectPath))
                    Tree.Add(new DWM.Shared.Tooling.WorldTreeNode {
                        Label = project.Name, Path = project.UModelProjectPath,
                        Kind = DWM.Shared.Tooling.WorldTreeNodeKind.Artifact,
                        Exists = File.Exists(project.UModelProjectPath),
                        Detail = project.UModelProjectPath,
                        ToolId = Model.ToolId, StageId = Model.StageId
                    });
        }
        catch (Exception ex) { StatusMessage = "Could not load saved UModel projects: " + ex.Message; }
    }
    private bool CanAddUModelToProject() =>
        IsUModel && !IsBusy && !string.IsNullOrWhiteSpace(_umodelParentProjectId) &&
        SelectedNode?.Path is { Length: > 0 } path &&
        Path.GetExtension(path).Equals(".ump", StringComparison.OrdinalIgnoreCase) && File.Exists(path);

    [RelayCommand(CanExecute = nameof(CanAddUModelToProject))]
    private void AddUModelToProject()
    {
        if (!CanAddUModelToProject())
        {
            StatusMessage = "Select an existing UModel .ump file in Contents to add to the current project.";
            return;
        }
        try
        {
            var project = _workspaceSysMlStore.RegisterExisting(_umodelParentProjectId!, SelectedNode!.Path!);
            StatusMessage = $"{project.Name} is saved to this PD Quick project's SysML tab.";
            UModelProjectAdded?.Invoke();
        }
        catch (Exception ex) { StatusMessage = "Could not add UModel project: " + ex.Message; }
    }
}
