using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DWM.Shared.Tooling.Fea;
using PDQStudio.Services;

namespace PDQStudio.ViewModels;

public sealed partial class ToolWorkspaceViewModel
{
    private bool CanImportGeometry() => IsFemap && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanImportGeometry))]
    private async Task ImportGeometryAsync()
    {
        var picker = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Import Geometry into FEMAP",
            Filter = "STEP and STL files|*.step;*.stp;*.stl|STEP files|*.step;*.stp|STL files|*.stl",
            CheckFileExists = true,
            Multiselect = false
        };
        var owner = System.Windows.Application.Current.Windows.OfType<System.Windows.Window>()
            .FirstOrDefault(w => ReferenceEquals(w.DataContext, this));
        if (picker.ShowDialog(owner) != true) return;
        IsBusy = true;
        StatusMessage = "Opening FEMAP and importing geometry…";
        try
        {
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
            // FEMAP COM calls stay on the WPF STA thread.
            StatusMessage = new FemapGeometryImporter(() => new FemapComSession()).Import(picker.FileName);
        }
        catch (Exception ex) { StatusMessage = $"Could not import geometry into FEMAP: {ex.Message}"; }
        finally { IsBusy = false; }
    }

    private readonly FemapModelStore _femapModelStore = new();
    public ObservableCollection<FemapModelRecord> FemapModels { get; } = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EditCommand))]
    [NotifyPropertyChangedFor(nameof(EditTarget))]
    [NotifyPropertyChangedFor(nameof(EditTooltip))]
    [NotifyPropertyChangedFor(nameof(ArtifactLabel))]
    private FemapModelRecord? _selectedFemapModel;

    private void RefreshFemapModels()
    {
        var current = _femapModelStore.LoadCurrent(_matlabProjectId);
        FemapModels.Clear();
        if (current is null && !string.IsNullOrWhiteSpace(Model.ArtifactPath))
            current = new("", _matlabProjectId,
                Path.GetFileNameWithoutExtension(Model.ArtifactPath), Path.GetFullPath(Model.ArtifactPath));
        if (current is not null) FemapModels.Add(current);
        SelectedFemapModel = current;
        StatusMessage = current is null ? "No current FEMAP model is configured." : string.Empty;
    }

    private void ShowCreateFemapModel()
    {
        var popup = new Views.CreateFemapModelWindow(
            _femapModelStore, _matlabProjectId, SelectedFemapModel?.Path ?? Model.ArtifactPath)
        {
            Owner = System.Windows.Application.Current.Windows.OfType<System.Windows.Window>()
                .FirstOrDefault(w => ReferenceEquals(w.DataContext, this))
        };
        if (popup.ShowDialog() != true) return;
        RefreshFemapModels();
        StatusMessage = $"Saved {popup.SavedModel!.Name} as the current FEMAP model.";
    }
}
