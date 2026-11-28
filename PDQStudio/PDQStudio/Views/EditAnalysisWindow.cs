using System.IO;
using System.Text.RegularExpressions;
using DWM.Shared.Matlab;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using PDQStudio.Services;

namespace PDQStudio.Views;

/// <summary>Edits a detached draft. Save and model creation explicitly persist the analysis properties.</summary>
public sealed class EditAnalysisWindow : Window
{
    private AnalysisModel original;
    private readonly AnalysisModelType type;
    private readonly AnalysesStore store;
    private readonly ComboBox? simulinkRelease;
    private readonly MatlabInstallation? projectMatlab;
    private readonly TextBox name = new(), description = new();
    private readonly Dictionary<string, TextBox> fields = new();
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.OrangeRed };
    private readonly Button save = new() { Content = "Save", IsDefault = true };
    private bool saving;
    public AnalysisModel? SavedRecord { get; private set; }

    public EditAnalysisWindow(AnalysisModel model, AnalysisModelType selectedType, AnalysesStore store)
    {
        original = model; type = selectedType; this.store = store;
        Title = "Edit Analysis"; Width = 820; Height = 700; MinWidth = 600; MinHeight = 450;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.FromRgb(25, 29, 33)); Foreground = Brushes.White;
        var body = new DockPanel { Margin = new Thickness(26) }; Content = body;
        var heading = new StackPanel(); DockPanel.SetDock(heading, Dock.Top); body.Children.Add(heading);
        heading.Children.Add(new TextBlock { Text = "Edit Analysis", FontSize = 28, Margin = new Thickness(0, 0, 0, 12) });
        heading.Children.Add(new TextBlock { Text = $"Model type: {type}", FontSize = 18, Margin = new Thickness(0, 0, 0, 8) });
        if (type == AnalysisModelType.Simulink)
        {
            try
            {
                projectMatlab = new MatlabSelectionStore().Load(model.ProjectId);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.Text.Json.JsonException)
            {
                status.Text = "Could not read the project MATLAB settings. " + ex.Message;
            }

            var savedRelease = model.Settings.Simulink.MatlabRelease;
            var release = MatlabInstallation.Releases.Contains(savedRelease)
                ? savedRelease : projectMatlab?.Release ?? MatlabInstallation.Releases[0];
            var releaseLabel = new TextBlock { Text = "MATLAB release", Margin = new Thickness(0, 0, 0, 4) };
            heading.Children.Add(releaseLabel);
            simulinkRelease = new ComboBox
            {
                ItemsSource = MatlabInstallation.Releases,
                SelectedItem = release,
                MinWidth = 150,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 0, 0, 12)
            };
            System.Windows.Automation.AutomationProperties.SetLabeledBy(simulinkRelease, releaseLabel);
            heading.Children.Add(simulinkRelease);
        }
        heading.Children.Add(new TextBlock { Text = $"Choose a model filename with Browse, then Create {type} Model to create a new model and save this analysis. Save updates properties only.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) });
        heading.Children.Add(LinkedWorkLauncher.Button(this, model.ProjectId, "Analysis", model.Id, model.Name));
        var reportsButton = new Button { Content = "Calculation Notebook / Reports…", HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 4, 0, 8) };
        heading.Children.Add(reportsButton);
        reportsButton.Click += async (_, _) =>
        {
            try
            {
                saving = true; body.IsEnabled = false;
                var draft = Draft(); draft.Settings.Validate(type);
                original = SavedRecord = await Task.Run(() => store.Update(draft));
                var reports = new AnalysisReportsWindow(original, store) { Owner = this };
                reports.ShowDialog(); original = SavedRecord = reports.Record;
                status.Text = "Analysis and report associations saved.";
            }
            catch (Exception ex) { status.Text = "Could not open reports: " + ex.Message; }
            finally { saving = false; body.IsEnabled = true; }
        };
        var footer = new StackPanel(); DockPanel.SetDock(footer, Dock.Bottom); body.Children.Add(footer);
        footer.Children.Add(status);
        var buttons = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) }; footer.Children.Add(buttons);
        var cancel = new Button { Content = "Cancel", IsCancel = true };
        foreach (var button in new[] { save, cancel })
        { button.Padding = new Thickness(18, 8, 18, 8); button.Margin = new Thickness(0, 0, 10, 0); buttons.Children.Add(button); }
        var form = new StackPanel();
        body.Children.Add(new ScrollViewer { Content = form, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Label(form, "Name"); name.Text = model.Name; form.Children.Add(name);
        Label(form, "Description"); description.Text = model.Description; description.AcceptsReturn = true;
        description.TextWrapping = TextWrapping.Wrap; description.MinHeight = 65; form.Children.Add(description);
        var group = new GroupBox { Header = $"{type} properties", Margin = new Thickness(0, 16, 0, 0), Padding = new Thickness(12) };
        var properties = new StackPanel(); group.Content = properties; form.Children.Add(group);
        var settings = model.Settings;
        switch (type)
        {
            case AnalysisModelType.Simulink:
                PathField(properties, "ModelPath", "Model file (.mdl / .slx)", settings.Simulink.ModelPath, "Simulink models|*.mdl;*.slx|All files|*.*");
                var createModel = new Button { Content = "Create Simulink Model", HorizontalAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 10, 0, 0) };
                properties.Children.Add(createModel);
                createModel.Click += async (_, _) =>
                {
                    string? createdPath = null;
                    try
                    {
                        var draft = Draft();
                        ArgumentException.ThrowIfNullOrWhiteSpace(draft.Name);
                        draft.Settings.Validate(type);
                        var installation = SelectedMatlabInstallation();
                        var target = SimulinkAnalysisModelCreator.Destination(draft.Settings.Simulink, installation);
                        saving = true; body.IsEnabled = false;
                        status.Text = $"Creating model with MATLAB {installation.Release}. Starting MATLAB may take a moment...";
                        createdPath = await new SimulinkAnalysisModelCreator().CreateAsync(draft.Settings.Simulink with { ModelPath = target }, installation);
                        fields["ModelPath"].Text = createdPath;
                        draft = draft with { Settings = draft.Settings with { Simulink = draft.Settings.Simulink with { ModelPath = createdPath } } };
                        SavedRecord = await Task.Run(() => store.Update(draft));
                        status.Text = $"Created {createdPath} and saved the analysis. You can continue editing or close this popup.";
                    }
                    catch (Exception ex)
                    {
                        status.Text = createdPath is null ? "Could not create Simulink model: " + ex.Message
                            : $"Model created at {createdPath}, but the analysis could not be saved: {ex.Message} Click Save to retry.";
                    }
                    finally { saving = false; body.IsEnabled = true; }
                };
                Field(properties, "StartTime", "Start time (s)", settings.Simulink.StartTime);
                Field(properties, "StopTime", "Stop time (s)", settings.Simulink.StopTime);
                Field(properties, "Solver", "Solver name", settings.Simulink.Solver);
                Field(properties, "RelativeTolerance", "Relative tolerance", settings.Simulink.RelativeTolerance);
                break;
            case AnalysisModelType.Mystran:
                PathField(properties, "InputDeckPath", "Input deck (.bdf / .dat / .nas)", settings.Mystran.InputDeckPath, "Nastran decks|*.bdf;*.dat;*.nas|All files|*.*");
                AddFeaEditButton(properties, title =>
                {
                    var session = MystranTextFileSession.Open(fields["InputDeckPath"].Text);
                    new MystranTextFileWindow(session, title) { Owner = this }.ShowDialog();
                });
                AddFeaCreateButton(properties, body);
                properties.Children.Add(new TextBlock { Text = "Creates an empty SOL 101 starter deck. Add geometry, materials, constraints and loads before solving.",
                    TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) });
                PathField(properties, "OutputDirectory", "Output folder", settings.Mystran.OutputDirectory, null);
                Field(properties, "TimeoutSeconds", "Timeout (s)", settings.Mystran.TimeoutSeconds);
                break;
            case AnalysisModelType.FEMAP:
                PathField(properties, "ModelPath", "FEMAP model file", settings.FEMAP.ModelPath, "FEMAP models|*.modfem;*.mod|All files|*.*");
                AddFeaEditButton(properties, _ =>
                {
                    var path = FeaAnalysisModelCreator.Destination(fields["ModelPath"].Text, type);
                    if (!File.Exists(path))
                        throw new FileNotFoundException($"The selected FEMAP model does not exist: {path}", path);
                    using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path)
                        { UseShellExecute = true });
                });
                AddFeaCreateButton(properties, body);
                properties.Children.Add(new TextBlock { Text = "Creates a blank native FEMAP model with a linear-static MSC Nastran analysis set at the selected ID.",
                    TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) });
                Field(properties, "AnalysisSetId", "Analysis set ID", settings.FEMAP.AnalysisSetId);
                PathField(properties, "OutputDirectory", "Output folder", settings.FEMAP.OutputDirectory, null);
                break;
        }
        save.Click += async (_, _) =>
        {
            try
            {
                var draft = Draft();
                draft.Settings.Validate(type);
                saving = true; body.IsEnabled = false; status.Text = "Saving analysis...";
                SavedRecord = await Task.Run(() => store.Update(draft));
                saving = false; DialogResult = true;
            }
            catch (Exception ex) { status.Text = "Could not save analysis: " + ex.Message; }
            finally { saving = false; body.IsEnabled = true; }
        };
        Closing += (_, e) => { if (saving) e.Cancel = true; };
    }

    private static void Label(Panel parent, string text) => parent.Children.Add(new TextBlock { Text = text, Margin = new Thickness(0, 10, 0, 4) });
    private TextBox Field(Panel parent, string key, string label, object value)
    {
        Label(parent, label);
        var box = new TextBox { Text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "" };
        fields.Add(key, box); parent.Children.Add(box); return box;
    }
    private void PathField(Panel parent, string key, string label, string value, string? filter)
    {
        Label(parent, label);
        var row = new DockPanel(); parent.Children.Add(row);
        var browse = new Button { Content = "Browse", Margin = new Thickness(8, 0, 0, 0), Padding = new Thickness(8, 2, 8, 2) };
        DockPanel.SetDock(browse, Dock.Right); row.Children.Add(browse);
        var box = new TextBox { Text = value }; fields.Add(key, box); row.Children.Add(box);
        browse.Click += (_, _) =>
        {
            if (key is "ModelPath" or "InputDeckPath")
            {
                try
                {
                    var oldMatlab = type == AnalysisModelType.Simulink && SelectedMatlabRelease == "R2011a";
                    var extensions = type switch
                    {
                        AnalysisModelType.Mystran => new[] { ".bdf", ".dat", ".nas" },
                        AnalysisModelType.FEMAP => new[] { ".modfem", ".mod" },
                        _ => oldMatlab ? new[] { ".mdl" } : new[] { ".slx", ".mdl" }
                    };
                    var suggestedName = Regex.Replace(name.Text.Trim(), "[^A-Za-z0-9_]", "_");
                    if (suggestedName.Length == 0 || !char.IsAsciiLetter(suggestedName[0])) suggestedName = "Model_" + suggestedName;
                    suggestedName = suggestedName[..Math.Min(suggestedName.Length, 63)];
                    var picker = new SaveFileDialog { Title = $"Choose location for {type} model",
                        Filter = string.Join("|", extensions.Select(ext => $"{type} model (*{ext})|*{ext}")),
                        DefaultExt = extensions[0], AddExtension = true, CheckPathExists = true,
                        OverwritePrompt = false, FileName = suggestedName };
                    if (!string.IsNullOrWhiteSpace(box.Text))
                    {
                        picker.FileName = Path.GetFileName(box.Text);
                        var parent = Path.GetDirectoryName(box.Text);
                        if (Directory.Exists(parent)) picker.InitialDirectory = parent;
                        var index = Array.FindIndex(extensions, ext => ext.Equals(Path.GetExtension(box.Text), StringComparison.OrdinalIgnoreCase));
                        if (index >= 0) picker.FilterIndex = index + 1;
                    }
                    if (picker.ShowDialog(this) == true) box.Text = picker.FileName;
                }
                catch (Exception ex) { status.Text = "Could not select model location: " + ex.Message; }
            }
            else if (filter is null)
            { var picker = new OpenFolderDialog(); if (picker.ShowDialog(this) == true) box.Text = picker.FolderName; }
            else
            { var picker = new OpenFileDialog { Filter = filter }; if (picker.ShowDialog(this) == true) box.Text = picker.FileName; }
        };
    }
    private void AddFeaEditButton(Panel parent, Action<string> openModel)
    {
        var title = $"Edit {type} Model";
        var edit = new Button { Content = title, HorizontalAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 10, 0, 0) };
        parent.Children.Add(edit);
        edit.Click += (_, _) =>
        {
            status.Text = "";
            try { openModel(title); }
            catch (Exception ex) { status.Text = $"Could not open {type} model: {ex.Message}"; }
        };
    }

    private void AddFeaCreateButton(Panel parent, UIElement body)
    {
        var create = new Button { Content = $"Create {type} Model", HorizontalAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 10, 0, 0) };
        parent.Children.Add(create);
        create.Click += async (_, _) =>
        {
            string? createdPath = null;
            try
            {
                var draft = Draft();
                ArgumentException.ThrowIfNullOrWhiteSpace(draft.Name);
                draft.Settings.Validate(type);
                saving = true; body.IsEnabled = false;
                status.Text = $"Creating {type} model...";
                var creator = new FeaAnalysisModelCreator();
                createdPath = type == AnalysisModelType.Mystran
                    ? await creator.CreateMystranAsync(draft) : await creator.CreateFemapAsync(draft);
                var settings = draft.Settings;
                if (type == AnalysisModelType.Mystran)
                {
                    fields["InputDeckPath"].Text = createdPath;
                    settings = settings with { Mystran = settings.Mystran with { InputDeckPath = createdPath } };
                }
                else
                {
                    fields["ModelPath"].Text = createdPath;
                    settings = settings with { FEMAP = settings.FEMAP with { ModelPath = createdPath } };
                }
                SavedRecord = await Task.Run(() => store.Update(draft with { Settings = settings }));
                status.Text = $"Created {createdPath} and saved the analysis. " +
                    (type == AnalysisModelType.Mystran ? "Add geometry, materials, constraints and loads before solving." : "The blank model contains the selected analysis set.");
            }
            catch (Exception ex)
            {
                status.Text = createdPath is null ? $"Could not create {type} model: {ex.Message}"
                    : $"Model created at {createdPath}, but the analysis could not be saved: {ex.Message} Click Save to retry.";
            }
            finally { saving = false; body.IsEnabled = true; }
        };
    }

    private string Text(string key) => fields[key].Text.Trim();
    private double Number(string key)
    {
        if (!double.TryParse(Text(key), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) || !double.IsFinite(value))
            throw new ArgumentException($"Enter a valid number for {key} (use a decimal point).");
        return value;
    }
    private int Integer(string key)
    {
        if (!int.TryParse(Text(key), out var value)) throw new ArgumentException($"Enter a whole number for {key}.");
        return value;
    }
    private string SelectedMatlabRelease => (string)simulinkRelease!.SelectedItem;

    private MatlabInstallation SelectedMatlabInstallation()
    {
        var release = SelectedMatlabRelease;
        return projectMatlab is { } installation && installation.Release == release
            ? installation : MatlabInstallation.ForRelease(release);
    }

    private AnalysisModel Draft()
    {
        var settings = original.Settings;
        settings = type switch
        {
            AnalysisModelType.Simulink => settings with
            {
                Simulink = new()
                {
                    ModelPath = Text("ModelPath"),
                    MatlabRelease = SelectedMatlabRelease,
                    StartTime = Number("StartTime"),
                    StopTime = Number("StopTime"),
                    Solver = Text("Solver"),
                    RelativeTolerance = Number("RelativeTolerance")
                }
            },
            AnalysisModelType.Mystran => settings with { Mystran = new() { InputDeckPath = Text("InputDeckPath"), OutputDirectory = Text("OutputDirectory"), TimeoutSeconds = Integer("TimeoutSeconds") } },
            AnalysisModelType.FEMAP => settings with { FEMAP = new() { ModelPath = Text("ModelPath"), AnalysisSetId = Integer("AnalysisSetId"), OutputDirectory = Text("OutputDirectory") } },
            _ => throw new ArgumentException("Choose a valid analysis model type.")
        };
        return original with { Name = name.Text, Description = description.Text, ModelType = type, Settings = settings };
    }
}
