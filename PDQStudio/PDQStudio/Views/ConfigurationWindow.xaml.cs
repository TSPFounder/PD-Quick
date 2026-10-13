using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using DWM.Shared.Configuration;
using DWM.Shared.Tooling;
using Microsoft.Win32;
using PDQStudio.Models;
using PDQStudio.Services;

namespace PDQStudio.Views;
public partial class ConfigurationWindow : Window
{
    private readonly ConfigurationStore _store = new(SystemsLibraryStore.DefaultPath);
    private readonly WorldProject _project;
    private readonly List<ToolWorkspaceModel> _workspaces;
    private ConfigurationDocument _document = new();
    private ObservableCollection<ConfiguredModel> _models = new();
    private ObservableCollection<ConfigurationParameter> _parameters = new();
    private string? _runInputs;
    private bool _busy;
    public ConfigurationWindow(WorldProject project, IEnumerable<ToolWorkspaceModel> workspaces)
    {
        InitializeComponent(); _project = project; _workspaces = workspaces.ToList();
        RemovalConfirmation.GuardGridDeletion(ModelsGrid,"model entries");
        RemovalConfirmation.GuardGridDeletion(ParametersGrid,"parameters");
        Heading.Text = project.Name + " — Configuration";
        Closing += (_, e) => { if (_busy) e.Cancel = true; };
        Reload();
    }
    private void Reload()
    {
        _document = _store.Load(_project.WorldId);
        if (_document.Revision == 0)
        {
            _document.ProjectJson = ConfigurationJson.Serialize(_project);
            _document.Workspace = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            _store.Discover(_document);
            foreach (var path in new[] { _project.SimulinkModelPath, _project.FeaDeckPath, _project.FusionDocumentPath })
                if (!string.IsNullOrWhiteSpace(path) && !_document.Models.Any(m => m.Path == path))
                    _document.Models.Add(new() { Name = Path.GetFileNameWithoutExtension(path), Path = path });
            DiscoverWorkspaces();
        }
        Bind(); Status.Text = "Loaded configuration revision " + _document.Revision + ".";
    }
    private void Bind()
    {
        WorkspaceInput.Text = _document.Workspace; GitInput.Text = _document.GitRepository;
        ChecksInput.Text = string.Join(Environment.NewLine, _document.RequiredChecks);
        _models = new(_document.Models); ModelsGrid.ItemsSource = _models;
        _parameters = new(_document.Parameters); ParametersGrid.ItemsSource = _parameters;
        JsonInput.Text = ConfigurationJson.Serialize(_document);
        BaselinesGrid.ItemsSource = _store.Baselines(_project.WorldId);
    }
    private ConfigurationDocument Read()
    {
        foreach (var grid in new[] { ModelsGrid, ParametersGrid })
        { grid.CommitEdit(DataGridEditingUnit.Cell, true); grid.CommitEdit(DataGridEditingUnit.Row, true); }
        _document.Models = _models.ToList(); _document.Parameters = _parameters.ToList();
        _document.Workspace = WorkspaceInput.Text.Trim(); _document.GitRepository = GitInput.Text.Trim();
        _document.RequiredChecks = ChecksInput.Text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToList();
        return ConfigurationJson.Parse(ConfigurationJson.Serialize(_document));
    }
    private async Task Work(Func<string> action)
    {
        if (_busy) return;
        _busy = true; Controls.IsEnabled = false; Status.Text = "Working…";
        try { Status.Text = await Task.Run(action); }
        catch (Exception ex) { Status.Text = ex.Message; }
        finally { Controls.IsEnabled = true; _busy = false; }
    }
    private void Guard(Action action) { try { action(); } catch (Exception ex) { Status.Text = ex.Message; } }
    private void Save_Click(object sender, RoutedEventArgs e) => Guard(() =>
    {
        var next = Read(); next.ProjectJson = ConfigurationJson.Serialize(_project);
        _document = _store.Save(next, Environment.UserName); Bind(); _runInputs = null;
        Status.Text = "Saved configuration revision " + _document.Revision + ".";
    });
    private void Reload_Click(object sender, RoutedEventArgs e) => Guard(Reload);
    private void DiscoverWorkspaces()
    {
        foreach (var tool in _workspaces)
        {
            var path = tool.ArtifactPath;
            if (string.IsNullOrWhiteSpace(path) || (!File.Exists(path) && !Directory.Exists(path))) continue;
            if (path.EndsWith(".uproject", StringComparison.OrdinalIgnoreCase)) path = Path.GetDirectoryName(path)!;
            if (!_document.Models.Any(m => m.Path.Equals(path, StringComparison.OrdinalIgnoreCase)))
                _document.Models.Add(new() { Name = tool.Title, Kind = tool.ToolId, Path = path });
        }
    }
    private void Discover_Click(object sender, RoutedEventArgs e) => Guard(() => { _document = Read(); _store.Discover(_document); DiscoverWorkspaces(); Bind(); Status.Text = "Discovered database and workspace models. Review and save."; });
    private void Add(string path) { _models.Add(new() { Name = Path.GetFileNameWithoutExtension(path), Path = path, Kind = Directory.Exists(path) ? "Folder" : "File" }); }
    private void AddFile_Click(object sender, RoutedEventArgs e) => Guard(() => { var dlg = new OpenFileDialog { Multiselect = true }; if (dlg.ShowDialog(this) == true) foreach (var file in dlg.FileNames) Add(file); });
    private void AddFolder_Click(object sender, RoutedEventArgs e) => Guard(() => { var dlg = new OpenFolderDialog(); if (dlg.ShowDialog(this) == true) Add(dlg.FolderName); });
    private async void Revisions_Click(object sender, RoutedEventArgs e)
    { var d = Read(); await Work(() => { _store.RecordRevisions(d); return "Recorded SHA-256 revisions for the current model files."; }); }
    private async void Validate_Click(object sender, RoutedEventArgs e)
    {
        var d = Read(); List<ConfigurationIssue>? issues = null;
        await Work(() => { issues = _store.Validate(d); return $"Validation: {issues.Count(i => i.Severity == "Error")} errors, {issues.Count(i => i.Severity == "Warning")} warnings."; });
        if (issues != null) IssuesGrid.ItemsSource = issues;
    }
    private async void BeginRun_Click(object sender, RoutedEventArgs e)
    {
        var d = Read(); await Work(() =>
        {
            var errors = _store.Validate(d, false).Where(i => i.Severity == "Error").ToList();
            if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors.Select(i => i.Message)));
            _runInputs = _store.InputFingerprint(d); return "Inputs captured. Run the named check in its tool, then record its report.";
        });
    }
    private async void Run_Click(object sender, RoutedEventArgs e)
    {
        if (_runInputs is null) { Status.Text = "Capture inputs before running the check."; return; }
        var picker = new OpenFileDialog { Title = "Select validation or simulation report" }; if (picker.ShowDialog(this) != true) return;
        var d = Read(); var check = CheckName.Text.Trim(); var tool = RunTool.Text.Trim(); var passed = RunPassed.IsChecked == true; var token = _runInputs;
        await Work(() => { _store.RecordRun(d, check, tool, passed, picker.FileName, token); return "Recorded run evidence and its input fingerprint."; });
    }
    private async void Baseline_Click(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFolderDialog { Title = "Choose baseline output folder" }; if (picker.ShowDialog(this) != true) return;
        var d = Read(); var label = BaselineLabel.Text;
        await Work(() => { var baseline = _store.CreateBaseline(d, label, picker.FolderName); ConfigurationStore.VerifyBaseline(baseline); return "Created and verified baseline: " + baseline.Directory; });
        BaselinesGrid.ItemsSource = _store.Baselines(_project.WorldId);
    }
    private async void Verify_Click(object sender, RoutedEventArgs e)
    { if (BaselinesGrid.SelectedItem is BaselineEntry b) await Work(() => { ConfigurationStore.VerifyBaseline(b); return "Baseline manifest and all file hashes verified."; }); }
    private void OpenBaseline_Click(object sender, RoutedEventArgs e) => Guard(() =>
    { if (BaselinesGrid.SelectedItem is BaselineEntry b) Process.Start(new ProcessStartInfo(b.Directory) { UseShellExecute = true }); });
    private void Export_Click(object sender, RoutedEventArgs e) => Guard(() =>
    {
        var picker = new SaveFileDialog { Filter = "Configuration JSON|*.json", FileName = "configuration.json" };
        if (picker.ShowDialog(this) == true) { var json = ConfigurationJson.Serialize(Read()); File.WriteAllText(picker.FileName, json); JsonInput.Text = json; Status.Text = "Exported proposal metadata. Files remain in their separate workspaces."; }
    });
    private void Review(string json)
    {
        var proposed = ConfigurationJson.Parse(json); ConfigurationStore.ValidateDocument(proposed);
        if (proposed.ProjectId != _project.WorldId) throw new InvalidDataException("Proposal belongs to a different project.");
        _document = proposed; Bind(); Status.Text = "Proposal loaded for review. Save Configuration applies it with a revision conflict check.";
    }
    private void Import_Click(object sender, RoutedEventArgs e) => Guard(() =>
    { var picker = new OpenFileDialog { Filter = "Configuration JSON|*.json" }; if (picker.ShowDialog(this) == true) Review(File.ReadAllText(picker.FileName)); });
    private void Json_Click(object sender, RoutedEventArgs e) => Guard(() => Review(JsonInput.Text));
    private void History_Click(object sender, RoutedEventArgs e) => Guard(() =>
    {
        var picker = new SaveFileDialog { Filter = "Revision history JSON|*.json", FileName = "configuration-history.json" };
        if (picker.ShowDialog(this) == true) { File.WriteAllText(picker.FileName, _store.RevisionHistory(_project.WorldId)); Status.Text = "Exported model revisions, configuration change history, and run evidence."; }
    });
}
