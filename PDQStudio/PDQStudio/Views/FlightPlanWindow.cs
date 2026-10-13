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
    private readonly CheckBox _los = new() { Content = "Require home-to-waypoint line of sight" };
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
    private readonly ComboBox _vehicle = new() { ItemsSource = Enum.GetValues<FlightVehicleProfile>().Select(p => new { Profile = p, Name = SitlVehicleProfile.For(p).Name }).ToArray(), DisplayMemberPath = "Name", SelectedValuePath = "Profile", MinHeight = 28 };
    private FlightVehicleProfile _displayedProfile;
    private FlightVehicleProfile SelectedProfile => (FlightVehicleProfile)_vehicle.SelectedValue;

    public FlightPlanWindow(string projectId, Mission mission, FlightPlanStore? store = null)
    {
        _store = store ?? new();
        _projectId = projectId; _mission = mission;
        var savedPlan = _store.Load(mission.MissionID);
        _settingsPath = Path.Combine(Path.GetDirectoryName(_store.DatabasePath)!, "UavTools", Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(projectId))) + ".json");
        _settings = UavToolSettings.Load(_settingsPath);
        _plan = savedPlan ?? new FlightPlan { MissionID = mission.MissionID, VehicleProfile = _settings.PreferredProfile };
        _displayedProfile = _plan.VehicleProfile; _vehicle.SelectedValue = _displayedProfile;
        Title = "Flight plan — " + mission.MissionName; Width = 1200; Height = 900; MinWidth = 850; MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = (System.Windows.Media.Brush?)TryFindResource("DwmShellBrush") ?? System.Windows.Media.Brushes.Black;
        Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(224, 228, 236));
        var inputStyle = new Style(typeof(Control));
        inputStyle.Setters.Add(new Setter(Control.ForegroundProperty, System.Windows.Media.Brushes.Black));
        inputStyle.Setters.Add(new Setter(Control.BackgroundProperty, System.Windows.Media.Brushes.White));
        Resources[typeof(ComboBox)] = new Style(typeof(ComboBox), inputStyle);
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
        _los.Foreground = Foreground;
        Content = new ScrollViewer { Content = _body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Label("Flight plan — " + mission.MissionName, 26);
        Label("One plan per mission. Coordinates use WGS84; route altitudes are metres above home; home elevation is metres AMSL. Numeric fields use a decimal point.");
        Label("Vehicle profile"); _body.Children.Add(_vehicle);
        Label("QuadPlane and Tailsitter use ArduPlane, VTOL Takeoff (84), VTOL Land (85), and optional Transition (3000): state 3 = multirotor, 4 = fixed wing. Their speed field is cruise airspeed. Use an explicit VTOL landing waypoint rather than RTL. The copter-motor tailsitter model requires Q_TAILSIT_ENABLE=2.");
        Field("Home latitude", _plan.HomeLat); Field("Home longitude", _plan.HomeLon); Field("Home elevation (m AMSL)", _plan.HomeElevationM);
        Field("Cruise altitude (m)", _plan.CruiseAltM); Field("Speed (m/s)", _plan.SpeedMps);
        Field("Observer height above home (m)", _plan.ObserverHeightM); Field("Home / DEM warning tolerance (m)", _plan.HomeElevationToleranceM);
        _los.IsChecked = _plan.RequireLineOfSight; _body.Children.Add(_los);
        Field("Minimum cruise clearance (m)", _plan.MinClearanceM); Field("Maximum cross-track error (m)", _plan.MaxCrossTrackErrorM); Field("Maximum altitude error (m)", _plan.MaxAltitudeErrorM);
        _terrain.IsChecked = _plan.TerrainCheckEnabled; _body.Children.Add(_terrain); _body.Children.Add(_terrainState);
        Field("DEM path", _plan.DemPath); var demButtons = Row(); Button(demButtons, "Browse DEM", () => PickFile("DEM path", "Geographic GeoTIFF|*.tif;*.tiff|All files|*.*"));
        Label("Waypoints (commands: 22/84 = takeoff/VTOL takeoff, 16 = waypoint, 21/85 = land/VTOL land, 20 = Copter return home, 3000 = transition). Seq is assigned when saved.");
        foreach (var item in _plan.Items) _items.Add(item);
        _grid = new DataGrid { ItemsSource = _items, AutoGenerateColumns = false, CanUserAddRows = false, CanUserDeleteRows = false, MinHeight = 200,
            SelectionMode = DataGridSelectionMode.Single, SelectionUnit = DataGridSelectionUnit.FullRow };
        foreach (var property in new[] { "Seq", "Command", "Lat", "Lon", "AltM", "AcceptanceRadiusM", "TransitionState" })
            _grid.Columns.Add(new DataGridTextColumn { Header = property, Binding = new System.Windows.Data.Binding(property) { UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.LostFocus }, IsReadOnly = property == "Seq" });
        _body.Children.Add(_grid);
        var edit = Row(); Button(edit, "Add takeoff", () => Add(SelectedProfile == FlightVehicleProfile.ArduCopter ? 22 : 84)); Button(edit, "Add waypoint", () => Add(16)); Button(edit, "Add land", () => Add(SelectedProfile == FlightVehicleProfile.ArduCopter ? 21 : 85));
        Button(edit, "Add return home", () => { if (SelectedProfile != FlightVehicleProfile.ArduCopter) throw new InvalidOperationException("Use Add land at home for QuadPlane/tailsitter return and landing."); Add(20); });
        Button(edit, "Transition to fixed wing", () => Add(3000, 4)); Button(edit, "Transition to VTOL", () => Add(3000, 3)); Button(edit, "Move up", () => Move(-1)); Button(edit, "Move down", () => Move(1));
        Button(edit, "Remove waypoint", () =>
        {
            if (_grid.SelectedItem is not FlightPlanItem item) return;
            if (!RemovalConfirmation.Confirm(this,$"Remove waypoint {item.Seq} from this flight plan?")) return;
            _items.Remove(item); Renumber();
        });
        var files = Row(); Button(files, "Save plan", Save); Button(files, "Import .waypoints", Import); Button(files, "Export .waypoints", Export);
        Label("Tools (settings belong to this PD Quick project)");
        Field("SITL executable", _settings.ExecutableFor(_displayedProfile)); Field("Mission Planner executable", _settings.MissionPlannerExecutable); Field("Vehicle parameter file (.parm)", _settings.ParametersFor(_displayedProfile));
        var tools = Row(); Button(tools, "Browse SITL", () => PickFile("SITL executable", "Executable|*.exe|All files|*.*"));
        Button(tools, "Browse Mission Planner", () => PickFile("Mission Planner executable", "Executable|*.exe")); Button(tools, "Browse parameters", () => PickFile("Vehicle parameter file (.parm)", "Parameters|*.parm;*.param|All files|*.*"));
        Button(tools, "Use MATLAB R2025b", () => { var selected = MatlabInstallation.ForRelease("R2025b"); new MatlabSelectionStore().Save(_projectId, selected); Report("Project MATLAB selection set to R2025b."); });
        _vehicle.SelectionChanged += (_, _) => ChangeProfile();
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
            foreach (var box in _fields.Values) box.IsEnabled = false; _terrain.IsEnabled = false; _los.IsEnabled = false; _vehicle.IsEnabled = false;
            try { Save(); await action(); } catch (Exception ex) { Report(ex.Message); }
            finally { _busy = false; _cancel.Dispose(); _cancel = null; foreach (var b in _actions) b.IsEnabled = true; _grid.IsEnabled = true; foreach (var box in _fields.Values) box.IsEnabled = true; _terrain.IsEnabled = true; _los.IsEnabled = true; _vehicle.IsEnabled = true; }
        };
        row.Children.Add(button); _actions.Add(button);
    }
    private void Report(string text) { _results.AppendText(text + Environment.NewLine); _results.ScrollToEnd(); }
    private double Number(string field) => double.TryParse(_fields[field].Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && double.IsFinite(n) ? n : throw new InvalidDataException("Enter a finite number for " + field);
    private void Renumber() { for (var i = 0; i < _items.Count; i++) _items[i].Seq = i + 1; _grid.Items.Refresh(); }
    private void Add(int command, int transitionState = 0)
    {
        if (command == 3000 && SelectedProfile == FlightVehicleProfile.ArduCopter) throw new InvalidOperationException("Transition commands require a QuadPlane or tailsitter profile.");
        var lat = Number("Home latitude"); var lon = Number("Home longitude");
        _items.Add(new() { Command = command, TransitionState = transitionState, Lat = command == 3000 ? 0 : lat, Lon = command == 3000 ? 0 : lon, AcceptanceRadiusM = command is 3000 or 84 or 85 ? 0 : 3, AltM = command is 21 or 20 or 85 or 3000 ? 0 : Number("Cruise altitude (m)") }); Renumber();
    }
    private void ChangeProfile()
    {
        _settings.SetProfileTools(_displayedProfile, _fields["SITL executable"].Text.Trim(), _fields["Vehicle parameter file (.parm)"].Text.Trim());
        var plane = SelectedProfile != FlightVehicleProfile.ArduCopter;
        foreach (var item in _items)
        {
            if (item.Command is 22 or 84) item.Command = plane ? 84 : 22;
            if (item.Command is 21 or 85) item.Command = plane ? 85 : 21;
            if (item.Command is 84 or 85) item.AcceptanceRadiusM = 0;
        }
        _displayedProfile = SelectedProfile;
        _fields["SITL executable"].Text = _settings.ExecutableFor(_displayedProfile);
        _fields["Vehicle parameter file (.parm)"].Text = _settings.ParametersFor(_displayedProfile);
        _grid.Items.Refresh();
        Report("Selected " + SitlVehicleProfile.For(SelectedProfile).Name + ". Check the matching executable, parameter file, cruise airspeed and waypoint commands before saving.");
    }
    private void Move(int delta) { if (_grid.SelectedItem is FlightPlanItem item) { var i = _items.IndexOf(item); var next = i + delta; if (next >= 0 && next < _items.Count) _items.Move(i, next); Renumber(); _grid.SelectedItem = item; } }
    private void Save()
    {
        if (!_grid.CommitEdit(DataGridEditingUnit.Cell, true) || !_grid.CommitEdit(DataGridEditingUnit.Row, true))
            throw new InvalidDataException("Correct the invalid waypoint cell before saving.");
        if (System.Windows.Controls.Validation.GetHasError(_grid) || _grid.Items.Cast<object>().Any(o => _grid.ItemContainerGenerator.ContainerFromItem(o) is DependencyObject d && System.Windows.Controls.Validation.GetHasError(d)))
            throw new InvalidDataException("Correct the invalid waypoint cell before saving.");
        Renumber();
        _plan = new() { VehicleProfile = SelectedProfile, MissionID = _mission.MissionID, HomeLat = Number("Home latitude"), HomeLon = Number("Home longitude"), HomeElevationM = Number("Home elevation (m AMSL)"),
            ObserverHeightM = Number("Observer height above home (m)"), HomeElevationToleranceM = Number("Home / DEM warning tolerance (m)"), RequireLineOfSight = _los.IsChecked == true,
            CruiseAltM = Number("Cruise altitude (m)"), SpeedMps = Number("Speed (m/s)"), MinClearanceM = Number("Minimum cruise clearance (m)"),
            MaxCrossTrackErrorM = Number("Maximum cross-track error (m)"), MaxAltitudeErrorM = Number("Maximum altitude error (m)"),
            TerrainCheckEnabled = _terrain.IsChecked == true, DemPath = _fields["DEM path"].Text.Trim(), Items = _items.ToList() };
        _store.Save(_plan); _mission.FlightPlan = _plan;
        _settings.SetProfileTools(SelectedProfile, _fields["SITL executable"].Text.Trim(), _fields["Vehicle parameter file (.parm)"].Text.Trim()); _settings.PreferredProfile = SelectedProfile; _settings.MissionPlannerExecutable = _fields["Mission Planner executable"].Text.Trim();
        _settings.Save(_settingsPath);
        Report("Saved flight plan to database and JSON.");
    }
    private void PickFile(string field, string filter) { var dialog = new OpenFileDialog { Filter = filter }; if (dialog.ShowDialog(this) == true) _fields[field].Text = dialog.FileName; }
    private void Import()
    {
        var dialog = new OpenFileDialog { Filter = "Mission waypoints|*.waypoints" }; if (dialog.ShowDialog(this) != true) return;
        var imported = WaypointsFile.Read(dialog.FileName, _mission.MissionID);
        // WPL distinguishes VTOL commands, but cannot distinguish QuadPlane from tailsitter geometry.
        if (imported.IsQuadPlane && SelectedProfile == FlightVehicleProfile.ArduPlaneTailsitter) imported.VehicleProfile = SelectedProfile;
        _vehicle.SelectedValue = imported.VehicleProfile;
        _items.Clear(); foreach (var i in imported.Items) _items.Add(i);
        _fields["Home latitude"].Text = imported.HomeLat.ToString("R", CultureInfo.InvariantCulture); _fields["Home longitude"].Text = imported.HomeLon.ToString("R", CultureInfo.InvariantCulture);
        _fields["Home elevation (m AMSL)"].Text = imported.HomeElevationM.ToString("R", CultureInfo.InvariantCulture);
        _fields["Cruise altitude (m)"].Text = imported.CruiseAltM.ToString("R", CultureInfo.InvariantCulture);
        _fields["Speed (m/s)"].Text = imported.SpeedMps.ToString("R", CultureInfo.InvariantCulture);
        Report("Imported route and any supported cruise-speed item. Review speed before saving if the file had no speed command; terrain settings are retained.");
    }
    private void Export() { Save(); var dialog = new SaveFileDialog { Filter = "Mission waypoints|*.waypoints", FileName = "mission.waypoints" }; if (dialog.ShowDialog(this) == true) { WaypointsFile.Write(_plan, dialog.FileName); Report("Exported " + dialog.FileName + " and its .parameters.json settings manifest. Review/apply the manifest in Mission Planner before real flight; imported flown logs must include matching PARM evidence."); } }
    private string NewRunDirectory(string stage)
    {
        var path = Path.Combine(_store.MissionDirectory(_mission.MissionID), "Runs", DateTime.UtcNow.ToString("yyyyMMddTHHmmssfff") + "-" + stage + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path); WaypointsFile.Write(_plan, Path.Combine(path, "mission.waypoints")); return path;
    }
    private async Task<UavMissionStageResult> ExecuteMatlab(UavStage stage, string? log = null, string kind = "Simulated", IMatlabSession? sharedSession = null)
    {
        var selected = new MatlabSelectionStore().Load(_projectId);
        if (selected.Release != "R2025b") throw new InvalidOperationException("Select MATLAB R2025b for this project using the button above or the MATLAB App card.");
        var directory = NewRunDirectory(stage.ToString()); var request = new UavMissionStageRequest(_plan, selected,
            Path.Combine(AppContext.BaseDirectory, "tools", "uav"), Path.Combine(directory, "mission.waypoints"), directory, stage, log, RequireParameterParity: kind == "Flown");
        Report("Running " + stage + "…");
        var result = await Task.Run(() => { _cancel?.Token.ThrowIfCancellationRequested(); if (sharedSession is not null) return new UavMissionStageService().Run(request, sharedSession); using var session = new MatlabComSession(allowLaunch: true, progId: selected.ProgId); return new UavMissionStageService().Run(request, session); });
        _store.RecordRun(_mission.MissionID, kind, new { Plan = _plan, result.Run, result.SummaryJson, result.Skipped, result.Outcome });
        File.WriteAllText(Path.Combine(directory, "run.json"), JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
        Show(result.Run); if (result.SummaryJson is { } json) Report(json);
        if (stage == UavStage.Terrain) _terrainState.Text = result.Skipped ? string.Join(" ", result.Run.Warnings) : "Terrain check " + result.Run.Status;
        var image = result.Run.Outputs.FirstOrDefault(p => p.EndsWith(".png"));
        if (image is not null && File.Exists(image)) { var bitmap = new BitmapImage(); bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad; bitmap.UriSource = new Uri(image); bitmap.EndInit(); bitmap.Freeze(); _plot.Source = bitmap; }
        if (stage == UavStage.Comparison)
        {
            var evidence = new FlightVerification { VerificationID = Guid.NewGuid().ToString(), MissionID = _mission.MissionID, EvidenceKind = kind,
                VerificationTitle = _mission.MissionName + " — " + kind + " route comparison", Description = "Numeric route checks; see plan thresholds and recorded warnings.",
                PlanSnapshot = _plan, Outcome = result.Outcome, Diagnostic = result.Run.FailureMessage ?? "", PassedNumericChecks = result.Outcome == FlightEvidenceOutcome.Passed, SummaryJson = result.SummaryJson ?? "", FlightLogPath = log ?? "",
                MyMissionRequirements = _requirements.SelectedItems.Cast<MissionRequirement>().ToList() };
            _store.SaveEvidence(evidence, evidence.MyMissionRequirements.Select(r => r.RequirementId ?? throw new InvalidDataException("A selected requirement has no database identity.")));
            Report("Saved SE_Test evidence: " + result.Outcome + ", marked " + kind + ", with diagnostic details and selected requirement links.");
        }
        _cancel?.Token.ThrowIfCancellationRequested(); return result;
    }
    private void Show(ToolRun run) { Report(run.StageId + ": " + run.Status + (run.FailureMessage is null ? "" : " — " + run.FailureMessage)); foreach (var w in run.Warnings) Report("Warning: " + w); }
    private async Task RunMatlab(UavStage stage) { await ExecuteMatlab(stage); }
    private async Task Fly()
    {
        var selected = new MatlabSelectionStore().Load(_projectId);
        if (selected.Release != "R2025b") throw new InvalidOperationException("Select MATLAB R2025b for this project.");
        await new UavMissionWorkflow().RunAsync(
            () => { var directory=NewRunDirectory("export"); Report("Exported mission and parameter manifest to " + directory); },
            ct => Task.Run<IMatlabSession>(() => { ct.ThrowIfCancellationRequested(); return new MatlabComSession(allowLaunch:true,progId:selected.ProgId); }, ct),
            (stage,session,log,ct) => ExecuteMatlab(stage,log,"Simulated",session),
            async ct =>
            {
                var directory=NewRunDirectory("sitl");Report("Starting owned local SITL and uploading mission…");
                var run=await new SitlStageService(progress:text=>Dispatcher.BeginInvoke(new Action(()=>Report(text)))).RunAsync(
                    new(_plan,_settings.ExecutableFor(_plan.VehicleProfile),_settings.ParametersFor(_plan.VehicleProfile),directory),ct);
                Show(run);_store.RecordRun(_mission.MissionID,"Simulated",new {Plan=_plan,Run=run});
                File.WriteAllText(Path.Combine(directory,"run.json"),JsonSerializer.Serialize(run,new JsonSerializerOptions{WriteIndented=true}));return run;
            }, _cancel!.Token);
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
