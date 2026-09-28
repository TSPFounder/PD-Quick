using System.IO;
using System.Windows;
using Microsoft.Win32;
using PDQStudio.Services;

namespace PDQStudio.Views;

public partial class CreateFemapModelWindow : Window
{
    private readonly FemapModelStore _store;
    private readonly string _projectId;
    public FemapModelRecord? SavedModel { get; private set; }

    public CreateFemapModelWindow(FemapModelStore store, string projectId, string? suggestedPath)
    {
        InitializeComponent();
        _store = store;
        _projectId = projectId;
        PathInput.Text = suggestedPath ?? "";
        NameInput.Text = string.IsNullOrWhiteSpace(suggestedPath)
            ? "" : Path.GetFileNameWithoutExtension(suggestedPath);
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Choose FEMAP model path",
            FileName = Path.GetFileName(PathInput.Text),
            DefaultExt = ".modfem",
            Filter = "FEMAP model (*.modfem)|*.modfem|Nastran model (*.dat;*.bdf)|*.dat;*.bdf|All files (*.*)|*.*",
            AddExtension = true, OverwritePrompt = false
        };
        var folder = Path.GetDirectoryName(PathInput.Text);
        if (!string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder)) dialog.InitialDirectory = folder;
        if (dialog.ShowDialog(this) == true) PathInput.Text = dialog.FileName;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SavedModel = _store.SaveAsCurrent(_projectId, NameInput.Text, PathInput.Text);
            DialogResult = true;
        }
        catch (Exception ex) { ErrorText.Text = "Could not save FEMAP model: " + ex.Message; }
    }
}
