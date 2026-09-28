using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using PDQStudio.Services;

namespace PDQStudio.ViewModels;

public sealed partial class ToolWorkspaceViewModel
{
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
