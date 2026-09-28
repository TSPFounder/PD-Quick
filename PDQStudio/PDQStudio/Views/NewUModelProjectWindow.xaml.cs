using System.IO;
using System.Windows;
using System.Windows.Threading;
using PDQStudio.Services;

namespace PDQStudio.Views;
public partial class NewUModelProjectWindow : Window
{
    private readonly SysMlStore _store;
    private readonly string _projectId;
    private readonly Action<string> _createNative;
    private bool _saving;
    public SysMlProject? CreatedProject { get; private set; }

    public NewUModelProjectWindow(SysMlStore store, string projectId, string projectName, Action<string> createNative)
    {
        InitializeComponent();
        _store = store;
        _projectId = projectId;
        _createNative = createNative;
        NameInput.Text = projectName;
        PathInput.Text = store.SuggestProjectPath(projectName);
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog {
            Title = "Save new UModel project", Filter = "UModel projects (*.ump)|*.ump",
            DefaultExt = ".ump", AddExtension = true, OverwritePrompt = true,
            FileName = Path.GetFileName(_store.SuggestProjectPath(NameInput.Text))
        };
        if (dialog.ShowDialog(this) == true) PathInput.Text = dialog.FileName;
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_saving) return;
        _saving = true;
        FormPanel.IsEnabled = false;
        StatusText.Text = "Creating and saving UModel project…";
        try
        {
            var name = NameInput.Text.Trim();
            var description = DescriptionInput.Text;
            var path = PathInput.Text.Trim();
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Choose a save location.");
            await Dispatcher.Yield(DispatcherPriority.Background);
            CreatedProject = _store.Create(_projectId, name, description, _createNative, path);
            _saving = false;
            DialogResult = true;
        }
        catch (Exception ex) { StatusText.Text = "Could not save UModel project: " + ex.Message; }
        finally { _saving = false; FormPanel.IsEnabled = true; }
    }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_saving) e.Cancel = true;
    }
}
