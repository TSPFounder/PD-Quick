using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.ViewModels;

public sealed partial class LibraryViewModel : ObservableObject
{
    private readonly SystemsLibraryStore _store;
    public ObservableCollection<SE_System> Systems { get; } = new();
    public IReadOnlyList<SE_System.SystemTypeEnum> SystemTypes { get; } = Enum.GetValues<SE_System.SystemTypeEnum>();
    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveSystemCommand))]
    private bool _isNewSystemOpen;
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveSystemCommand))]
    private string _systemName = string.Empty;
    [ObservableProperty] private string _systemDescription = string.Empty;
    [ObservableProperty] private SE_System.SystemTypeEnum _systemType = SE_System.SystemTypeEnum.Other;

    public string CountLabel => $"{Systems.Count} {(Systems.Count == 1 ? "system" : "systems")} in your library";
    public bool IsEmpty => Systems.Count == 0;

    public LibraryViewModel() : this(new SystemsLibraryStore()) { }
    public LibraryViewModel(SystemsLibraryStore store)
    {
        _store = store;
        Systems.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(CountLabel));
            OnPropertyChanged(nameof(IsEmpty));
        };
        Refresh();
    }

    [RelayCommand]
    public void Refresh()
    {
        try
        {
            var systems = _store.Load();
            Systems.Clear();
            foreach (var system in systems) Systems.Add(system);
            StatusMessage = string.Empty;
        }
        catch (Exception ex) { StatusMessage = "Could not load systems: " + ex.Message; }
    }

    [RelayCommand]
    private void NewSystem()
    {
        if (IsNewSystemOpen) return;
        SystemName = string.Empty;
        SystemDescription = string.Empty;
        SystemType = SE_System.SystemTypeEnum.Other;
        StatusMessage = string.Empty;
        IsNewSystemOpen = true;
        try
        {
            var window = new PDQStudio.Views.NewSystemWindow(this)
            {
                Owner = System.Windows.Application.Current?.MainWindow
            };
            window.ShowDialog();
        }
        finally { IsNewSystemOpen = false; }
    }

    [RelayCommand]
    private void CancelNewSystem() => IsNewSystemOpen = false;

    private bool CanSaveSystem() => IsNewSystemOpen && !string.IsNullOrWhiteSpace(SystemName);

    [RelayCommand(CanExecute = nameof(CanSaveSystem))]
    private void SaveSystem()
    {
        if (!CanSaveSystem()) return;
        var system = new SE_System { Name = SystemName, Description = SystemDescription, SystemType = SystemType };
        try { _store.SaveNew(system); }
        catch (Exception ex)
        {
            StatusMessage = "Could not save system: " + ex.Message;
            return; // Preserve the form so the user can correct or retry it.
        }
        Systems.Add(system);
        IsNewSystemOpen = false;
        StatusMessage = $"Saved {system.Name}.";
    }
}
