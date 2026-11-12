using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using DWM.Shared.Matlab;
using Microsoft.Win32;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Views;

/// <summary>
/// Mission requirements against the requirement links in a Simulink model. The links come from
/// tools/rmi/pdq_collect_links.m, run in the project's chosen MATLAB release, or from a links file
/// collected earlier. Double-clicking a requirement selects it on the Requirements tab.
/// </summary>
public sealed class TraceabilityWindow : Window
{
    private readonly RequirementsStore _store;
    private readonly string _projectId;
    private readonly Mission _mission;
    private readonly Action<RequirementKind, string>? _selectRequirement;
    private readonly TextBox _model = new() { MinWidth = 420, Margin = new Thickness(0, 0, 8, 0), VerticalContentAlignment = VerticalAlignment.Center };
    private readonly TextBlock _summary = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 14, 0, 10) };
    private readonly DataGrid _rows = Grid();
    private readonly DataGrid _problems = Grid();
    private readonly TextBlock _problemsHeader = new() { FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 14, 0, 6) };
    private readonly Button _collect = new() { Content = "Collect from MATLAB", Margin = new Thickness(0, 0, 8, 0) };
    private readonly Button _open = new() { Content = "Open links file...", Margin = new Thickness(0, 0, 8, 0) };
    private readonly Button _save = new() { Content = "Save as CSV...", IsEnabled = false };
    private RmiTraceabilityMatrix? _matrix;

    public TraceabilityWindow(RequirementsStore store, string projectId, string projectName, Mission mission,
        Action<RequirementKind, string>? selectRequirement = null)
    {
        _store = store; _projectId = projectId; _mission = mission; _selectRequirement = selectRequirement;
        Title = "Simulink traceability — " + mission.MissionName; Width = 1100; Height = 760; MinWidth = 760; MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = (Brush?)TryFindResource("DwmShellBrush") ?? Brushes.Black;
        Foreground = new SolidColorBrush(Color.FromRgb(224, 228, 236));

        string release;
        try { release = new MatlabSelectionStore().Load(projectId).Release; }
        catch (Exception ex) when (ex is IOException or InvalidDataException or System.Text.Json.JsonException or ArgumentException or UnauthorizedAccessException)
        { release = "(settings unreadable)"; }
        _collect.Content = $"Collect from MATLAB {release}";
        foreach (var button in new[] { _collect, _open, _save })
            button.Style = (Style?)TryFindResource(button == _collect ? "PrimaryButtonStyle" : "GhostButtonStyle");

        var browse = new Button { Content = "Browse...", Style = (Style?)TryFindResource("GhostButtonStyle") };
        browse.Click += (_, _) => BrowseModel();
        _collect.Click += async (_, _) => await CollectAsync();
        _open.Click += (_, _) => OpenLinksFile();
        _save.Click += (_, _) => SaveCsv();

        AddColumn(_rows, "Status", nameof(RmiTraceRow.Status), 80);
        AddColumn(_rows, "Kind", nameof(RmiTraceRow.KindText), 70);
        AddColumn(_rows, "Requirement", nameof(RmiTraceRow.Title), 260);
        AddColumn(_rows, "pdq", nameof(RmiTraceRow.PdqCount), 45);
        AddColumn(_rows, "Excel", nameof(RmiTraceRow.ExcelCount), 50);
        AddColumn(_rows, "Word", nameof(RmiTraceRow.WordCount), 50);
        AddColumn(_rows, "Linked objects", nameof(RmiTraceRow.ObjectsText), 330);
        AddColumn(_rows, "ID", nameof(RmiTraceRow.RequirementId), 120);
        var untraced = new DataTrigger { Binding = new Binding(nameof(RmiTraceRow.IsTraced)), Value = false };
        untraced.Setters.Add(new Setter(ForegroundProperty, new SolidColorBrush(Color.FromRgb(255, 170, 120))));
        var rowStyle = new Style(typeof(DataGridRow), (Style?)TryFindResource(typeof(DataGridRow))); // keep the theme's row look
        rowStyle.Triggers.Add(untraced);
        _rows.RowStyle = rowStyle;
        _rows.MouseDoubleClick += (_, _) =>
        {
            if (_rows.SelectedItem is RmiTraceRow row && _selectRequirement is not null)
                _selectRequirement(Enum.Parse<RequirementKind>(row.Kind), row.RequirementId);
        };
        AddColumn(_problems, "Problem", nameof(ProblemRow.Problem), 150);
        AddColumn(_problems, "Object", "Link.ObjectPath", 260);
        AddColumn(_problems, "Link type", "Link.LinkType", 140);
        AddColumn(_problems, "Document", "Link.Document", 200);
        AddColumn(_problems, "Location", "Link.Location", 150);
        AddColumn(_problems, "Description", "Link.Description", 200);

        var modelRow = new DockPanel { Margin = new Thickness(0, 14, 0, 0) };
        DockPanel.SetDock(browse, Dock.Right);
        modelRow.Children.Add(browse);
        modelRow.Children.Add(_model);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
        foreach (var button in new[] { _collect, _open, _save }) actions.Children.Add(button);

        var top = new StackPanel();
        top.Children.Add(new TextBlock { Text = "Simulink traceability", FontSize = 22, FontWeight = FontWeights.SemiBold });
        top.Children.Add(new TextBlock { Text = $"Project: {projectName}\nMission: {mission.MissionName}", Margin = new Thickness(0, 8, 0, 0), Foreground = new SolidColorBrush(Color.FromRgb(200, 208, 220)) });
        top.Children.Add(new TextBlock { Text = "Simulink model (.slx or .mdl)", Margin = new Thickness(0, 14, 0, 0) });
        top.Children.Add(modelRow);
        top.Children.Add(actions);
        top.Children.Add(_summary);
        _summary.Text = $"Choose the model and collect its links. MATLAB {release} is this project's selected release (Apps > MATLAB to change it); " +
            "the model's links need Simulink Verification and Validation (R2011a) or Requirements Toolbox (R2025b). " +
            "Untraced requirements are shown in orange. Double-click a requirement to select it in PD Quick.";

        var bottom = new StackPanel();
        bottom.Children.Add(_problemsHeader);
        bottom.Children.Add(_problems);
        _problems.MaxHeight = 200;

        var layout = new DockPanel { Margin = new Thickness(20) };
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(bottom, Dock.Bottom);
        layout.Children.Add(top);
        layout.Children.Add(bottom);
        layout.Children.Add(_rows);
        Content = layout;
        Display(null);
    }

    // WPF binds to properties, not fields, so a ValueTuple's Item1/Item2 would show blank cells.
    private sealed record ProblemRow(string Problem, RmiLink Link);

    private static DataGrid Grid() => new()
    {
        AutoGenerateColumns = false, IsReadOnly = true, CanUserAddRows = false, HeadersVisibility = DataGridHeadersVisibility.Column,
        SelectionMode = DataGridSelectionMode.Single, GridLinesVisibility = DataGridGridLinesVisibility.Horizontal
    };

    private static void AddColumn(DataGrid grid, string header, string path, double width) =>
        grid.Columns.Add(new DataGridTextColumn { Header = header, Binding = new Binding(path), Width = new DataGridLength(width) });

    private void BrowseModel()
    {
        var dialog = new OpenFileDialog { Title = "Choose the Simulink model", Filter = "Simulink models (*.slx;*.mdl)|*.slx;*.mdl|All files (*.*)|*.*" };
        if (File.Exists(_model.Text)) dialog.InitialDirectory = Path.GetDirectoryName(_model.Text);
        if (dialog.ShowDialog(this) == true) _model.Text = dialog.FileName;
    }

    private async Task CollectAsync()
    {
        var model = _model.Text.Trim();
        if (!File.Exists(model)) { _summary.Text = "Choose an existing .slx or .mdl model first."; return; }
        MatlabInstallation selected;
        try { selected = new MatlabSelectionStore().Load(_projectId); }
        catch (Exception ex) { _summary.Text = "Could not read this project's MATLAB selection (Apps > MATLAB): " + ex.Message; return; }
        var tools = Path.Combine(AppContext.BaseDirectory, "tools", "rmi");
        var output = Path.Combine(Path.GetTempPath(), "PD Quick", "rmi", Guid.NewGuid().ToString("N") + ".tsv");
        SetBusy(true, $"Collecting links from {Path.GetFileName(model)} in MATLAB {selected.Release}. A cold MATLAB start takes tens of seconds...");
        try
        {
            var report = await Task.Run(() =>
            {
                using var session = new MatlabComSession(allowLaunch: true, progId: selected.ProgId);
                selected.VerifySession(session);
                return RmiLinkCollector.Collect(session, tools, model, output);
            });
            Display(report);
        }
        catch (Exception ex) { _summary.Text = "Could not collect links: " + ex.Message; }
        finally { SetBusy(false, null); try { if (File.Exists(output)) File.Delete(output); } catch (IOException) { } }
    }

    private void OpenLinksFile()
    {
        var dialog = new OpenFileDialog { Title = "Open a links file written by pdq_collect_links", Filter = "Links files (*.tsv;*.txt)|*.tsv;*.txt|All files (*.*)|*.*" };
        if (dialog.ShowDialog(this) != true) return;
        try { Display(RmiLinkReport.Read(dialog.FileName)); }
        catch (Exception ex) { _summary.Text = "Could not read the links file: " + ex.Message; }
    }

    private void SaveCsv()
    {
        if (_matrix is null) return;
        var name = string.Concat((_mission.MissionName + " Traceability").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        var dialog = new SaveFileDialog { Title = "Save traceability matrix", FileName = name + ".csv", DefaultExt = ".csv", Filter = "CSV (*.csv)|*.csv", OverwritePrompt = true };
        if (dialog.ShowDialog(this) != true) return;
        try { _matrix.SaveCsv(dialog.FileName); _summary.Text = _matrix.Summary + "\nSaved to " + dialog.FileName; }
        catch (Exception ex) { _summary.Text = "Could not save the matrix: " + ex.Message; }
    }

    private void Display(RmiLinkReport? report)
    {
        // With no report yet, list the requirements so the window shows what is to be traced.
        ProjectRequirements requirements;
        try { requirements = _store.Load(_projectId, _mission.MissionID); }
        catch (Exception ex) { _summary.Text = "Could not load this mission's requirements: " + ex.Message; return; }
        var matrix = RmiTraceabilityMatrix.Build(requirements, report ?? new RmiLinkReport("", "", "", Array.Empty<RmiLink>()));
        _rows.ItemsSource = matrix.Rows;
        var problems = matrix.Orphans.Select(l => new ProblemRow("Requirement not in mission", l))
            .Concat(matrix.OtherLinks.Select(l => new ProblemRow("Not a PD Quick link", l))).ToArray();
        _problems.ItemsSource = problems;
        _problemsHeader.Text = problems.Length == 0 ? "" : "Links that do not trace to this mission's requirements";
        _problems.Visibility = problems.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (report is null) return;
        _matrix = matrix;
        _save.IsEnabled = true;
        _summary.Text = matrix.Summary;
        if (!string.IsNullOrEmpty(report.ModelFile) && string.IsNullOrWhiteSpace(_model.Text)) _model.Text = report.ModelFile;
    }

    private void SetBusy(bool busy, string? message)
    {
        _collect.IsEnabled = _open.IsEnabled = !busy;
        _save.IsEnabled = !busy && _matrix is not null;
        Cursor = busy ? Cursors.Wait : null;
        if (message is not null) _summary.Text = message;
    }
}
