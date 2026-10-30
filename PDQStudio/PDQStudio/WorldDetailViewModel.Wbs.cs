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
    private readonly WbsStore _wbsStore = new();
    public WBS_Manager WbsManager { get; } = new();
    public ObservableCollection<WbsRecord> ProjectWbs { get; } = new();
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenWbsCommand))]
    [NotifyCanExecuteChangedFor(nameof(RemoveWbsCommand))]
    private WbsRecord? _selectedWbs;
    [ObservableProperty] private string _wbsStatus = "";
    [RelayCommand]
    public void RefreshWbs()
    {
        try
        {
            var id = SelectedWbs?.Id;
            var rows = _wbsStore.Load(World.WorldId);
            ProjectWbs.Clear();
            foreach (var row in rows) ProjectWbs.Add(row);
            SelectedWbs = ProjectWbs.FirstOrDefault(x => x.Id == id) ?? ProjectWbs.FirstOrDefault();
            WbsStatus = rows.Count == 0 ? "No WBS structures have been created for this project." : $"{rows.Count(x => !x.IsReference)} project WBS structures; {rows.Count(x => x.IsReference)} standard reference structures.";
        }
        catch (Exception ex) { WbsStatus = "Could not load WBS: " + ex.Message; }
    }
    [RelayCommand]
    private void CreateWbs()
    {
        var popup = new WbsWindow(_wbsStore, World.WorldId, WbsManager, World.Name + " WBS") { Owner = Application.Current?.MainWindow };
        if (popup.ShowDialog() != true) return;
        RefreshWbs();
        SelectedWbs = ProjectWbs.FirstOrDefault(x => x.Id == popup.SavedRecord?.Id);
        WbsStatus = "WBS saved to the database and JSON file.";
    }
    private bool HasSelectedWbs() => SelectedWbs is not null;
    [RelayCommand(CanExecute = nameof(HasSelectedWbs))]
    private void OpenWbs()
    {
        if (SelectedWbs is not { } row) return;
        try
        {
            var wbs = _wbsStore.Open(World.WorldId, row.Id, WbsManager);
            new WbsWindow(_wbsStore, World.WorldId, WbsManager, row.Name, wbs) { Owner = Application.Current?.MainWindow }.ShowDialog();
            QueueProjectHierarchyRefresh();
        }
        catch (Exception ex) { WbsStatus = "Could not open WBS: " + ex.Message; }
    }
    private bool CanRemoveWbs() => SelectedWbs is { IsReference: false };
    [RelayCommand(CanExecute = nameof(CanRemoveWbs))]
    private void RemoveWbs()
    {
        if (SelectedWbs is not { } row) return;
        if (MessageBox.Show($"Remove '{row.Name}' and its elements and work-item links from the project database? Linked project objects and WBS JSON files will be retained.", "Remove WBS", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        try
        {
            _wbsStore.Remove(World.WorldId, row, WbsManager);
            RefreshWbs();
            WbsStatus = "WBS removed. Its JSON file was retained.";
        }
        catch (Exception ex) { WbsStatus = "Could not remove WBS: " + ex.Message; }
    }
}
