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
    private readonly FusionCadObjectStore _objectStore = new();
    private List<FusionCadObject> _savedObjects = new();
    public string Title => "Edit Project — " + _project.Name;
    public ObservableCollection<FusionProjectFile> Files { get; } = new();
    public ICollectionView Contents { get; }
    public IReadOnlyList<string> Types { get; } = new[] { "All", "Part", "Assembly", "Hybrid", "Electronics", "Drawing", "Electronics Library", "Design (type unavailable)", "Other" };
    public IReadOnlyList<string> DesignTypes { get; } = new[] { "Part", "Assembly", "Hybrid", "Electronics", "Drawing", "Electronics Library" };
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
            LoadSavedObjects();
            var result = await new FusionProjectContentsService(runner).ListAsync(_project.FusionId);
            SelectedFile = null;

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
        if (file.Id.StartsWith("local:"))
        {
            EditObject(file.Type, _savedObjects.First(x => "local:" + x.Id == file.Id));
            return;
        }
        await PerformAsync(s => s.OpenFileAsync(_project.FusionId, file.Id), $"Opened {file.Name} in Fusion.");
    }
    [RelayCommand(CanExecute = nameof(CanAct))]
    private void NewDesign() => EditObject(DesignType);
    [RelayCommand(CanExecute = nameof(CanAct))]
    private void NewDrawing() => EditObject("Drawing");
    [RelayCommand(CanExecute = nameof(CanAct))]
    private void NewLibrary() => EditObject("Electronics Library");

    private void LoadSavedObjects()
    {
        _savedObjects = _objectStore.Load(_project);
        Files.Clear();
        foreach (var row in _savedObjects)
            Files.Add(new FusionProjectFile("local:" + row.Id, row.Name, row.Kind, row.JsonPath, "json", "Saved CAD object properties. Open Selected to edit."));
    }
    private void EditObject(string kind, FusionCadObject? existing = null)
    {
        try
        {
            var popup = new Views.FusionCadObjectWindow(_objectStore, _project, kind, existing);
            popup.Owner = System.Windows.Application.Current.Windows.OfType<System.Windows.Window>().FirstOrDefault(w => ReferenceEquals(w.DataContext, this));
            if (popup.ShowDialog() != true) return;
            var cloud = Files.Where(x => !x.Id.StartsWith("local:")).ToArray();
            LoadSavedObjects();
            foreach (var file in cloud) Files.Add(file);
            SelectedType = "All";
            SelectedFile = Files.FirstOrDefault(x => x.Id == "local:" + popup.SavedObject!.Id);
            Status = $"Saved {popup.SavedObject!.Name} properties to the database and JSON file.";
        }
        catch (Exception ex) { Status = "Could not edit CAD object: " + ex.Message; }
    }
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
