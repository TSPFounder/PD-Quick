using System.Collections.ObjectModel;
using System.Windows.Data;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DWM.Shared.Tooling.Cad;
using PDQStudio.Services;

namespace PDQStudio.ViewModels;

public sealed partial class FusionEditProjectViewModel : ObservableObject
{
    private readonly SavedFusionProject _project;
    public string Title => "Edit Project — " + _project.Name;
    public ObservableCollection<FusionProjectFile> Files { get; } = new();
    public ICollectionView Contents { get; }
    public IReadOnlyList<string> Types { get; } = new[] { "All", "Part", "Assembly", "Hybrid", "Electronics", "Drawing", "Electronics Library", "Design (type unavailable)", "Other" };
    public IReadOnlyList<string> DesignTypes { get; } = new[] { "Part", "Assembly", "Hybrid", "Electronics" };
    [ObservableProperty] private string _selectedType = "All";
    [ObservableProperty] private string _designType = "Part";
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private FusionProjectFile? _selectedFile;

    public FusionEditProjectViewModel(SavedFusionProject project)
    {
        _project = project;
        Contents = CollectionViewSource.GetDefaultView(Files);
        Contents.Filter = item => SelectedType == "All" || ((FusionProjectFile)item).Type == SelectedType;
    }
    partial void OnSelectedTypeChanged(string value) { Contents.Refresh(); SelectedFile = null; }
    partial void OnSelectedFileChanged(FusionProjectFile? value)
    {
        OpenSelectedCommand.NotifyCanExecuteChanged();
        NewDrawingCommand.NotifyCanExecuteChanged();
    }
    partial void OnIsBusyChanged(bool value)
    {
        RefreshCommand.NotifyCanExecuteChanged();
        OpenSelectedCommand.NotifyCanExecuteChanged();
        NewDesignCommand.NotifyCanExecuteChanged();
        NewDrawingCommand.NotifyCanExecuteChanged();
        NewLibraryCommand.NotifyCanExecuteChanged();
    }
    private bool CanAct() => !IsBusy;
    private bool CanOpen() => !IsBusy && SelectedFile is not null;
    private bool CanDraw() => !IsBusy && SelectedFile?.Type is "Part" or "Assembly" or "Hybrid";

    [RelayCommand(CanExecute = nameof(CanAct))]
    public async Task RefreshAsync()
    {
        IsBusy = true;
        Status = "Loading project files and design types...";
        try
        {
            using var runner = new global::Fusion.Scripting.FusionPythonHttpRunner();
            var result = await new FusionProjectContentsService(runner).ListAsync(_project.FusionId);
            SelectedFile = null;
            Files.Clear();
            foreach (var file in result.Files.OrderBy(f => f.Type).ThenBy(f => f.Name)) Files.Add(file);
            Status = Files.Count == 0 ? "This project has no saved files yet." :
                $"{Files.Count} files loaded. Save new files in {_project.Name}, then click Refresh.";
        }
        catch (Exception ex) { Status = ex.Message; }
        finally { IsBusy = false; }
    }

    [RelayCommand(CanExecute = nameof(CanOpen))]
    private async Task OpenSelectedAsync()
    {
        var file = SelectedFile!;
        await PerformAsync(s => s.OpenFileAsync(_project.FusionId, file.Id), $"Opened {file.Name} in Fusion.");
    }
    [RelayCommand(CanExecute = nameof(CanAct))]
    private Task NewDesignAsync() => StartNewAsync(DesignType);
    [RelayCommand(CanExecute = nameof(CanDraw))]
    private Task NewDrawingAsync() => StartNewAsync("Drawing", SelectedFile!.Id);
    [RelayCommand(CanExecute = nameof(CanAct))]
    private Task NewLibraryAsync() => StartNewAsync("Electronics Library");

    private Task StartNewAsync(string type, string? sourceId = null) =>
        PerformAsync(s => s.NewAsync(_project.FusionId, type, sourceId),
            $"Started New {type} in Fusion. Finish creation and save in {_project.Name}, then click Refresh.");

    private async Task PerformAsync(Func<FusionProjectContentsService, Task> action, string success)
    {
        if (IsBusy) return;
        IsBusy = true;
        Status = "Working in Fusion...";
        try
        {
            using var runner = new global::Fusion.Scripting.FusionPythonHttpRunner();
            await action(new FusionProjectContentsService(runner));
            Status = success;
        }
        catch (Exception ex) { Status = ex.Message; }
        finally { IsBusy = false; }
    }
}
