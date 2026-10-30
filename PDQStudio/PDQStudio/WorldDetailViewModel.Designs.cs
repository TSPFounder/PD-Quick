using System.Collections.ObjectModel;
using System.Windows;
using CAD;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PDQStudio.Services;

namespace PDQStudio.ViewModels;
public sealed partial class WorldDetailViewModel
{
    private readonly DesignsStore _designsStore = new();
    private readonly FusionProjectStore _designFusionProjects = new();
    public ObservableCollection<ProjectDesign> Designs { get; } = new();
    public IReadOnlyList<CAD_Model.CAD_ModelTypeEnum> DesignTypes { get; } = Enum.GetValues<CAD_Model.CAD_ModelTypeEnum>();
    [ObservableProperty] private CAD_Model.CAD_ModelTypeEnum _selectedDesignType = CAD_Model.CAD_ModelTypeEnum.Component;
    [ObservableProperty] private string _designName = "";
    [ObservableProperty] private string _designDescription = "";
    [ObservableProperty] private string _designsStatus = "";
    [ObservableProperty] private ProjectDesign? _selectedDesign;

    partial void OnSelectedDesignChanged(ProjectDesign? value)
    {
        NewFusionProjectCommand.NotifyCanExecuteChanged();
        EditFusionProjectCommand.NotifyCanExecuteChanged();
        AddSelectedDesignToFusionCommand.NotifyCanExecuteChanged();
        RemoveDesignCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    public void RefreshDesigns()
    {
        try
        {
            var id = SelectedDesign?.Id;
            var rows = _designsStore.Load(World.WorldId.ToString());
            Designs.Clear();
            foreach (var row in rows) Designs.Add(row);
            SelectedDesign = rows.FirstOrDefault(d => d.Id == id);
            DesignsStatus = rows.Count == 0 ? "No designs have been created for this project." : $"{rows.Count} designs in this project.";
        }
        catch (Exception ex) { DesignsStatus = "Could not load designs: " + ex.Message; }
    }

    [RelayCommand]
    private void CreateDesign()
    {
        try
        {
            var model = new CAD_Model
            {
                Name = string.IsNullOrWhiteSpace(DesignName) ? $"{World.Name} - {SelectedDesignType}" : DesignName.Trim(),
                Description = DesignDescription,
                ModelType = SelectedDesignType,
                CAD_AppName = CAD_Model.CAD_AppEnum.Other,
                FileType = CAD_Model.CAD_FileTypeEnum.other
            };
            var created = _designsStore.Create(World.WorldId.ToString(), model);
            RefreshDesigns();
            SelectedDesign = Designs.FirstOrDefault(d => d.Id == created.Id);
            DesignName = "";
            DesignDescription = "";
            DesignsStatus = $"Created {model.Name}.";
        }
        catch (Exception ex) { DesignsStatus = "Could not create design: " + ex.Message; }
    }

    private bool CanUseSelectedDesign() => !IsBusy && SelectedDesign is not null;

    private void NotifyDesignFusionCommands()
    {
        NewFusionProjectCommand.NotifyCanExecuteChanged();
        EditFusionProjectCommand.NotifyCanExecuteChanged();
        AddSelectedDesignToFusionCommand.NotifyCanExecuteChanged();
        RemoveDesignCommand.NotifyCanExecuteChanged();
    }

    private bool CanAddSelectedDesignToFusion() => CanUseSelectedDesign() && SelectedDesign!.Model.ModelType is CAD_Model.CAD_ModelTypeEnum.Assembly or CAD_Model.CAD_ModelTypeEnum.Component;

    [RelayCommand(CanExecute = nameof(CanAddSelectedDesignToFusion))]
    private void AddSelectedDesignToFusion()
    {
        if (SelectedDesign is not { } design) return;
        try { new PDQStudio.Views.AddToFusionWindow(World.WorldId, design) { Owner = Application.Current?.MainWindow }.ShowDialog(); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Add to Fusion", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    [RelayCommand(CanExecute = nameof(CanUseSelectedDesign))]
    private void RemoveDesign()
    {
        if (SelectedDesign is not { } design) return;
        if (MessageBox.Show($"Remove '{design.Model.Name}' from this project and its database tables? Linked Fusion content will be retained.",
            "Remove Design", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        try
        {
            if (!_designsStore.Remove(World.WorldId.ToString(), design.Id))
                throw new InvalidOperationException("The selected design is no longer in this project.");
            RefreshDesigns();
            DesignsStatus = $"Removed {design.Model.Name}.";
        }
        catch (Exception ex) { DesignsStatus = "Could not remove design: " + ex.Message; }
    }

    [RelayCommand(CanExecute = nameof(CanUseSelectedDesign))]
    private async Task NewFusionProjectAsync()
    {
        var design = SelectedDesign!;
        var projectId = World.WorldId.ToString();
        if (_designFusionProjects.LoadForDesign(projectId, design.Id) is { } existing)
        {
            DesignsStatus = $"{design.Model.Name} is already linked to Fusion project {existing.Name}. Use Edit to open it.";
            return;
        }

        IsBusy = true;
        NotifyDesignFusionCommands();
        var designName = string.IsNullOrWhiteSpace(design.Model.Name) ? "Untitled Design" : design.Model.Name.Trim();
        DesignsStatus = $"Creating {designName} in Fusion...";
        try
        {
            using var runner = new global::Fusion.Scripting.FusionPythonHttpRunner();
            var result = await new DWM.Shared.Tooling.Cad.FusionProjectService(runner)
                .CreateAsync(designName, design.Model.Description ?? string.Empty);
            var saved = new SavedFusionProject(projectId, result.Id, result.Name,
                design.Model.Description ?? string.Empty, result.Hub, DateTimeOffset.UtcNow.ToString("O"));
            _designFusionProjects.Save(saved);
            _designFusionProjects.LinkToDesign(projectId, design.Id, saved.FusionId);
            DesignsStatus = $"Created {saved.Name} in Fusion and linked it to the selected design.";
        }
        catch (Exception ex) { DesignsStatus = "Could not create the Fusion project: " + ex.Message; }
        finally { IsBusy = false; NotifyDesignFusionCommands(); }
    }

    [RelayCommand(CanExecute = nameof(CanUseSelectedDesign))]
    private void EditFusionProject()
    {
        if (SelectedDesign is not { } design) return;
        IsBusy = true;
        NotifyDesignFusionCommands();
        DesignsStatus = $"Opening {design.Model.Name} design properties...";
        try
        {
            var projectId = World.WorldId.ToString();
            var project = _designFusionProjects.LoadForDesign(projectId, design.Id);
            if (project is null)
            {
                var available = _designFusionProjects.Load(projectId);
                project = _designFusionProjects.LoadCurrent(projectId)
                    ?? available.FirstOrDefault(x => string.Equals(x.Name, design.Model.Name, StringComparison.OrdinalIgnoreCase))
                    ?? available.FirstOrDefault();
                if (project is not null)
                    _designFusionProjects.LinkToDesign(projectId, design.Id, project.FusionId);
            }
            project ??= new SavedFusionProject(projectId, "local-design:" + design.Id, design.Model.Name ?? "Untitled Design",
                design.Model.Description ?? string.Empty, "", DateTimeOffset.UtcNow.ToString("O"));

            // Editing local design properties must not depend on a running Fusion bridge.
            // The popup inspects Fusion after it opens; Add to CAD performs the CAD operation.
            var popup = new PDQStudio.Views.FusionEditProjectWindow(new FusionEditProjectViewModel(project, design))
            { Owner = Application.Current?.MainWindow };
            if (popup.ShowDialog() == true)
            {
                RefreshDesigns();
                SelectedDesign = Designs.FirstOrDefault(x => x.Id == design.Id);
                DesignsStatus = $"Saved {design.Model.Name} design properties.";
            }
            else DesignsStatus = "Design editing canceled.";
        }
        catch (Exception ex)
        {
            DesignsStatus = "Could not open the design editor: " + ex.Message;
            MessageBox.Show(DesignsStatus, "Edit Design", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally { IsBusy = false; NotifyDesignFusionCommands(); }
    }
}
