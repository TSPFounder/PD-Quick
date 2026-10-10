using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using DWM.Shared.Matlab;
using DWM.Shared.Tooling;
using DWM.Shared.Tooling.Uav;
using Microsoft.Win32;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Views;

public sealed class FlightPlanWindow : Window
{
    private readonly FlightPlanStore _store;
    private readonly string _projectId;
    private readonly Mission _mission;
    private FlightPlan _plan;
    private readonly ObservableCollection<FlightPlanItem> _items = new();
    private readonly Dictionary<string, TextBox> _fields = new();
    private readonly CheckBox _terrain = new() { Content = "Check terrain (Mapping Toolbox)", IsChecked = true };
    private readonly TextBlock _terrainState = new() { Text = "Availability is checked in the selected MATLAB session before each terrain run.", TextWrapping = TextWrapping.Wrap };
    private readonly TextBox _results = new() { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 150, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly Image _plot = new() { MaxHeight = 350 };
    private readonly DataGrid _grid;
    private readonly StackPanel _body = new() { Margin = new Thickness(20) };
    private readonly List<Button> _actions = new();
    private readonly ListBox _requirements = new() { SelectionMode = SelectionMode.Extended, MinHeight = 65, MaxHeight = 140, DisplayMemberPath = "Title" };
    private CancellationTokenSource? _cancel;
    private readonly string _settingsPath;
    private readonly UavToolSettings _settings;
    private bool _busy;

    public FlightPlanWindow(string projectId, Mission mission, FlightPlanStore? store = null)
    {
        _store = store ?? new();
        _projectId = projectId; _mission = mission;
        _plan = _store.Load(mission.MissionID) ?? new FlightPlan { MissionID = mission.MissionID };
        _settingsPath = Path.Combine(Path.GetDirectoryName(_store.DatabasePath)!, "UavTools", Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(projectId))) + ".json");
        _settings = UavToolSettings.Load(_settingsPath);
        Title = "Flight plan — " + mission.MissionName; Width = 1200; Height = 900; MinWidth = 850; MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = (System.Windows.Media.Brush?)TryFindResource("DwmShellBrush") ?? System.Windows.Media.Brushes.Black;
        Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(224, 228, 236));
        var inputStyle = new Style(typeof(Control));
        inputStyle.Setters.Add(new Setter(Control.ForegroundProperty, System.Windows.Media.Brushes.Black));
        inputStyle.Setters.Add(new Setter(Control.BackgroundProperty, System.Windows.Media.Brushes.White));
        Resources[typeof(TextBox)] = new Style(typeof(TextBox), inputStyle);
        Resources[typeof(ListBox)] = new Style(typeof(ListBox), inputStyle);
        Resources[typeof(DataGrid)] = new Style(typeof(DataGrid), inputStyle);
        var buttonStyle = new Style(typeof(Button));
        buttonStyle.Setters.Add(new Setter(Control.ForegroundProperty, System.Windows.Media.Brushes.Black));
        buttonStyle.Setters.Add(new Setter(Control.BackgroundProperty, new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0, 184, 204))));
        buttonStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10, 6, 10, 6)));
        Resources[typeof(Button)] = buttonStyle;
        _terrainState.Foreground = Foreground;
        _terrain.Foreground = Foreground;
        Content = new ScrollViewer { Content = _body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Label("Flight plan — " + mission.MissionName, 26);
        Label("One plan per mission. Coordinates use WGS84; route altitudes are metres above home; home elevation is metres AMSL. Numeric fields use a decimal point.");
        Field("Home latitude", _plan.HomeLat); Field("Home longitude", _plan.HomeLon); Field("Home elevation (m AMSL)", _plan.HomeElevationM);
        Field("Cruise altitude (m)", _plan.CruiseAltM); Field("Speed (m/s)", _plan.SpeedMps);
        Field("Minimum cruise clearance (m)", _plan.MinClearanceM); Field("Maximum cross-track error (m)", _plan.MaxCrossTrackErrorM); Field("Maximum altitude error (m)", _plan.MaxAltitudeErrorM);
        _terrain.IsChecked = _plan.TerrainCheckEnabled; _body.Children.Add(_terrain); _body.Children.Add(_terrainState);
        Field("DEM path", _plan.DemPath); var demButtons = Row(); Button(demButtons, "Browse DEM", () => PickFile("DEM path", "Geographic GeoTIFF|*.tif;*.tiff|All files|*.*"));
        Label("Waypoints (commands: 22 = takeoff, 16 = waypoint, 21 = land, 20 = return home). Seq is assigned when saved.");
        foreach (var item in _plan.Items) _items.Add(item);
        _grid = new DataGrid { ItemsSource = _items, AutoGenerateColumns = false, CanUserAddRows = false, MinHeight = 200,
            SelectionMode = DataGridSelectionMode.Single, SelectionUnit = DataGridSelectionUnit.FullRow };
        foreach (var property in new[] { "Seq", "Command", "Lat", "Lon", "AltM", "AcceptanceRadiusM" })
            _grid.Columns.Add(new DataGridTextColumn { Header = property, Binding = new System.Windows.Data.Binding(property) { UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.LostFocus }, IsReadOnly = property == "Seq" });
        _body.Children.Add(_grid);
        var edit = Row(); Button(edit, "Add takeoff", () => Add(22)); Button(edit, "Add waypoint", () => Add(16)); Button(edit, "Add land", () => Add(21));
        Button(edit, "Add return home", () => Add(20)); Button(edit, "Move up", () => Move(-1)); Button(edit, "Move down", () => Move(1));
        Button(edit, "Remove waypoint", () => { if (_grid.SelectedItem is FlightPlanItem item) _items.Remove(item); Renumber(); });
        var files = Row(); Button(files, "Save plan", Save); Button(files, "Import .waypoints", Import); Button(files, "Export .waypoints", Export);
        Label("Tools (settings belong to this PD Quick project)");
        Field("ArduCopter SITL executable", _settings.SitlExecutable); Field("Mission Planner executable", _settings.MissionPlannerExecutable); Field("Vehicle parameter file (.parm)", _settings.ParameterFile);
        var tools = Row(); Button(tools, "Browse SITL", () => PickFile("ArduCopter SITL executable", "Executable|*.exe|All files|*.*"));
        Button(tools, "Browse Mission Planner", () => PickFile("Mission Planner executable", "Executable|*.exe")); Button(tools, "Browse parameters", () => PickFile("Vehicle parameter file (.parm)", "Parameters|*.parm;*.param|All files|*.*"));
        Button(tools, "Use MATLAB R2025b", () => { var selected = MatlabInstallation.ForRelease("R2025b"); new MatlabSelectionStore().Save(_projectId, selected); Report("Project MATLAB selection set to R2025b."); });
        Label("Link comparison evidence to mission requirements (Ctrl-click to select). Passing numeric checks does not automatically verify every linked requirement.");
        _requirements.ItemsSource = new RequirementsStore(_store.DatabasePath).Load(projectId, mission.MissionID).MissionRequirements; _body.Children.Add(_requirements);
        var actions = Row();
        AsyncButton(actions, "Check terrain", () => RunMatlab(UavStage.Terrain)); AsyncButton(actions, "Preview trajectory", () => RunMatlab(UavStage.Trajectory));
        AsyncButton(actions, "Fly in simulator", Fly); Button(actions, "Open Mission Planner", OpenPlanner);
        AsyncButton(actions, "Import flight log", ImportLog); Button(actions, "Run history", () => _results.Text = string.Join("\n\n", _store.RunHistory(_mission.MissionID)));
        var cancel = new Button { Content = "Cancel running simulator / stage", Margin = new Thickness(4) }; cancel.Click += (_, _) => _cancel?.Cancel(); _body.Children.Add(cancel);
        Label("Results and warnings"); _body.Children.Add(_results); _body.Children.Add(_plot);
        Closing += (_, e) => { if (_busy) { _cancel?.Cancel(); e.Cancel = true; Report("Waiting for the active stage to stop. Close this window after it finishes."); } };
        _results.Text = string.Join("\n\n", _store.RunHistory(mission.MissionID).Take(1));
    }
    private void Label(string text, double size = 14) => _body.Children.Add(new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 4) });
    private void Field(string label, object value)
    {
        Label(label); var box = new TextBox { Text = value is double n ? n.ToString("R", CultureInfo.InvariantCulture) : value.ToString(), MinHeight = 25 };
        _fields.Add(label, box); _body.Children.Add(box);
    }
    private System.Windows.Controls.WrapPanel Row() { var row = new System.Windows.Controls.WrapPanel { Margin = new Thickness(0, 5, 0, 5) }; _body.Children.Add(row); return row; }
    private void Button(Panel row, string name, Action action)
    {
        var button = new Button { Content = name, Margin = new Thickness(4), Padding = new Thickness(10, 5, 10, 5) };
        button.Click += (_, _) => { try { action(); } catch (Exception ex) { Report(ex.Message); } }; row.Children.Add(button); _actions.Add(button);
    }
    private void AsyncButton(Panel row, string name, Func<Task> action)
    {
        var button = new Button { Content = name, Margin = new Thickness(4), Padding = new Thickness(10, 5, 10, 5) };
        button.Click += async (_, _) =>
        {
            if (_busy) return; _busy = true; _cancel = new(); foreach (var b in _actions) b.IsEnabled = false; _grid.IsEnabled = false;
            foreach (var box in _fields.Values) box.IsEnabled = false; _terrain.IsEnabled = false;
            try { Save(); await action(); } catch (Exception ex) { Report(ex.Message); }
            finally { _busy = false; _cancel.Dispose(); _cancel = null; foreach (var b in _actions) b.IsEnabled = true; _grid.IsEnabled = true; foreach (var box in _fields.Values) box.IsEnabled = true; _terrain.IsEnabled = true; }
        };
        row.Children.Add(button); _actions.Add(button);
    }
    private void Report(string text) { _results.AppendText(text + Environment.NewLine); _results.ScrollToEnd(); }
    private double Number(string field) => double.TryParse(_fields[field].Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && double.IsFinite(n) ? n : throw new InvalidDataException("Enter a finite number for " + field);
    private void Renumber() { for (var i = 0; i < _items.Count; i++) _items[i].Seq = i + 1; _grid.Items.Refresh(); }
    private void Add(int command)
    {
        var lat = Number("Home latitude"); var lon = Number("Home longitude");
        _items.Add(new() { Command = command, Lat = lat, Lon = lon, AltM = command is 21 or 20 ? 0 : Number("Cruise altitude (m)") }); Renumber();
    }
    private void Move(int delta) { if (_grid.SelectedItem is FlightPlanItem item) { var i = _items.IndexOf(item); var next = i + delta; if (next >= 0 && next < _items.Count) _items.Move(i, next); Renumber(); _grid.SelectedItem = item; } }
    private void Save()
    {
        if (!_grid.CommitEdit(DataGridEditingUnit.Cell, true) || !_grid.CommitEdit(DataGridEditingUnit.Row, true))
            throw new InvalidDataException("Correct the invalid waypoint cell before saving.");
        if (System.Windows.Controls.Validation.GetHasError(_grid) || _grid.Items.Cast<object>().Any(o => _grid.ItemContainerGenerator.ContainerFromItem(o) is DependencyObject d && System.Windows.Controls.Validation.GetHasError(d)))
            throw new InvalidDataException("Correct the invalid waypoint cell before saving.");
        Renumber();
        _plan = new() { MissionID = _mission.MissionID, HomeLat = Number("Home latitude"), HomeLon = Number("Home longitude"), HomeElevationM = Number("Home elevation (m AMSL)"),
            CruiseAltM = Number("Cruise altitude (m)"), SpeedMps = Number("Speed (m/s)"), MinClearanceM = Number("Minimum cruise clearance (m)"),
            MaxCrossTrackErrorM = Number("Maximum cross-track error (m)"), MaxAltitudeErrorM = Number("Maximum altitude error (m)"),
            TerrainCheckEnabled = _terrain.IsChecked == true, DemPath = _fields["DEM path"].Text.Trim(), Items = _items.ToList() };
        _store.Save(_plan); _mission.FlightPlan = _plan;
        _settings.SitlExecutable = _fields["ArduCopter SITL executable"].Text.Trim(); _settings.MissionPlannerExecutable = _fields["Mission Planner executable"].Text.Trim();
        _settings.ParameterFile = _fields["Vehicle parameter file (.parm)"].Text.Trim(); _settings.Save(_settingsPath);
        Report("Saved flight plan to database and JSON.");
    }
    private void PickFile(string field, string filter) { var dialog = new OpenFileDialog { Filter = filter }; if (dialog.ShowDialog(this) == true) _fields[field].Text = dialog.FileName; }
    private void Import()
    {
        var dialog = new OpenFileDialog { Filter = "Mission waypoints|*.waypoints" }; if (dialog.ShowDialog(this) != true) return;
        var imported = WaypointsFile.Read(dialog.FileName, _mission.MissionID); _items.Clear(); foreach (var i in imported.Items) _items.Add(i);
        _fields["Home latitude"].Text = imported.HomeLat.ToString("R", CultureInfo.InvariantCulture); _fields["Home longitude"].Text = imported.HomeLon.ToString("R", CultureInfo.InvariantCulture);
        _fields["Home elevation (m AMSL)"].Text = imported.HomeElevationM.ToString("R", CultureInfo.InvariantCulture);
        _fields["Cruise altitude (m)"].Text = imported.CruiseAltM.ToString("R", CultureInfo.InvariantCulture);
        Report("Imported route. Speed and terrain settings are retained; .waypoints files do not contain these settings.");
    }
    private void Export() { Save(); var dialog = new SaveFileDialog { Filter = "Mission waypoints|*.waypoints", FileName = "mission.waypoints" }; if (dialog.ShowDialog(this) == true) { WaypointsFile.Write(_plan, dialog.FileName); Report("Exported " + dialog.FileName); } }
    private string NewRunDirectory(string stage)
    {
        var path = Path.Combine(_store.MissionDirectory(_mission.MissionID), "Runs", DateTime.UtcNow.ToString("yyyyMMddTHHmmssfff") + "-" + stage + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path); WaypointsFile.Write(_plan, Path.Combine(path, "mission.waypoints")); return path;
    }
    private async Task<UavMissionStageResult> ExecuteMatlab(UavStage stage, string? log = null, string kind = "Simulated")
    {
        var selected = new MatlabSelectionStore().Load(_projectId);
        if (selected.Release != "R2025b") throw new InvalidOperationException("Select MATLAB R2025b for this project using the button above or the MATLAB App card.");
        var directory = NewRunDirectory(stage.ToString()); var request = new UavMissionStageRequest(_plan, selected,
            Path.Combine(AppContext.BaseDirectory, "tools", "uav"), Path.Combine(directory, "mission.waypoints"), directory, stage, log);
        Report("Running " + stage + "…");
        var result = await Task.Run(() => { _cancel?.Token.ThrowIfCancellationRequested(); using var session = new MatlabComSession(allowLaunch: true, progId: selected.ProgId); return new UavMissionStageService().Run(request, session); });
        _store.RecordRun(_mission.MissionID, kind, new { Plan = _plan, result.Run, result.SummaryJson, result.Skipped });
        File.WriteAllText(Path.Combine(directory, "run.json"), JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
        Show(result.Run); if (result.SummaryJson is { } json) Report(json);
        if (stage == UavStage.Terrain) _terrainState.Text = result.Skipped ? string.Join(" ", result.Run.Warnings) : "Terrain check " + result.Run.Status;
        var image = result.Run.Outputs.FirstOrDefault(p => p.EndsWith(".png"));
        if (image is not null && File.Exists(image)) { var bitmap = new BitmapImage(); bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad; bitmap.UriSource = new Uri(image); bitmap.EndInit(); bitmap.Freeze(); _plot.Source = bitmap; }
        if (stage == UavStage.Comparison)
        {
            var evidence = new FlightVerification { VerificationID = Guid.NewGuid().ToString(), MissionID = _mission.MissionID, EvidenceKind = kind,
                VerificationTitle = _mission.MissionName + " — " + kind + " route comparison", Description = "Numeric route checks; see plan thresholds and recorded warnings.",
                PlanSnapshot = _plan, PassedNumericChecks = result.Run.ProducedUsableOutput, SummaryJson = result.SummaryJson ?? "", FlightLogPath = log ?? "",
                MyMissionRequirements = _requirements.SelectedItems.Cast<MissionRequirement>().ToList() };
            _store.SaveEvidence(evidence, evidence.MyMissionRequirements.Select(r => r.RequirementId ?? throw new InvalidDataException("A selected requirement has no database identity.")));
            Report("Saved SE_Test evidence, marked " + kind + ", with selected requirement links.");
        }
        _cancel?.Token.ThrowIfCancellationRequested(); return result;
    }
    private void Show(ToolRun run) { Report(run.StageId + ": " + run.Status + (run.FailureMessage is null ? "" : " — " + run.FailureMessage)); foreach (var w in run.Warnings) Report("Warning: " + w); }
    private async Task RunMatlab(UavStage stage) { await ExecuteMatlab(stage); }
    private async Task Fly()
    {
        // Fail optional terrain checks when attempted; only explicit skips continue.
        var terrain = await ExecuteMatlab(UavStage.Terrain); if (!terrain.Run.ProducedUsableOutput) return;
        var trajectory = await ExecuteMatlab(UavStage.Trajectory); if (!trajectory.Run.ProducedUsableOutput) return;
        var directory = NewRunDirectory("sitl"); Report("Starting owned local SITL and uploading mission…");
        var request = new SitlRequest(_plan, _settings.SitlExecutable, _settings.ParameterFile, directory);
        var run = await new SitlStageService(progress: text => Dispatcher.BeginInvoke(new Action(() => Report(text)))).RunAsync(request, _cancel!.Token); Show(run);
        _store.RecordRun(_mission.MissionID, "Simulated", new { Plan = _plan, Run = run });
        File.WriteAllText(Path.Combine(directory, "run.json"), JsonSerializer.Serialize(run, new JsonSerializerOptions { WriteIndented = true }));
        if (run.ProducedUsableOutput) await ExecuteMatlab(UavStage.Comparison, run.Outputs.First(p => p.EndsWith(".bin", StringComparison.OrdinalIgnoreCase)));
    }
    private async Task ImportLog()
    {
        var dialog = new OpenFileDialog { Filter = "ArduPilot Dataflash log|*.bin" }; if (dialog.ShowDialog(this) != true) return;
        var directory = NewRunDirectory("flown-log"); var copy = Path.Combine(directory, "flight.bin"); File.Copy(dialog.FileName, copy);
        _store.RecordRun(_mission.MissionID, "Flown", new { StageId = "real-flight", Manual = true, ImportedLog = copy, Plan = _plan,
            Note = "User-imported flight evidence; this records the manual handoff, not an autonomous flight command." });
        await ExecuteMatlab(UavStage.Comparison, copy, "Flown");
    }
    private void OpenPlanner()
    {
        Save(); if (!File.Exists(_settings.MissionPlannerExecutable)) throw new FileNotFoundException("Choose the Mission Planner executable above.");
        var file = Path.Combine(_store.MissionDirectory(_mission.MissionID), "mission.waypoints"); WaypointsFile.Write(_plan, file);
        Process.Start(new ProcessStartInfo(_settings.MissionPlannerExecutable) { UseShellExecute = true });
        Report("Mission Planner opened. Load " + file + " using Flight Plan → Load WP File. Real flight remains manual; import the downloaded .bin log afterward.");
    }
}
