using System.IO;
using System.Windows;
using PDQStudio.Services;

namespace PDQStudio.Views;

public partial class AddSimulinkModelWindow : Window
{
    private readonly SimulinkModelStore _store;
    private readonly string _projectId;
    public string? AddedFilePath { get; private set; }

    public AddSimulinkModelWindow(SimulinkModelStore store, string projectId)
    {
        InitializeComponent();
        _store = store;
        _projectId = projectId;
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var browser = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Choose Simulink model",
            Filter = "Simulink models (*.slx;*.mdl)|*.slx;*.mdl",
            CheckFileExists = true, Multiselect = false
        };
        if (browser.ShowDialog(this) == true)
        {
            ModelPathInput.Text = browser.FileName;
            ErrorText.Text = "";
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = Path.GetFullPath(ModelPathInput.Text.Trim());
            if (Path.GetExtension(path).ToLowerInvariant() is not (".slx" or ".mdl"))
                throw new ArgumentException("Choose a .slx or .mdl Simulink model.");
            if (!File.Exists(path)) throw new FileNotFoundException("The selected model file does not exist.");
            _store.Register(_projectId, path);
            AddedFilePath = path;
            DialogResult = true;
        }
        catch (Exception ex) { ErrorText.Text = "Could not add model: " + ex.Message; }
    }
}