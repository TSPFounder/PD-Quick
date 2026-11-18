using System.Collections.ObjectModel;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using DWM.Shared.Visualization;
using Microsoft.Win32;
using PDQStudio.Models;
using PDQStudio.Services;

namespace PDQStudio.Views;

public sealed class ExportVisualizationWindow : Window
{
    private sealed record ResultRow(string File, string Component, string Analysis, string Version, VisualizationResultInput Input);
    private readonly ObservableCollection<ResultRow> results = new();
    private bool exporting;

    public ExportVisualizationWindow(WorldProject project) : this(project, VisualizationProjectSnapshot.Load(project, typeof(ExportVisualizationWindow).Assembly.GetName().Name!)) { }

    internal ExportVisualizationWindow(WorldProject project, VisualizationSnapshot snapshot)
    {
        Title = "Export Visualization Package"; Width = 920; Height = 800; MinWidth = 650; MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "DwmShellBrush"); SetResourceReference(ForegroundProperty, "DwmTextBrush");
        var root = new DockPanel { Margin = new Thickness(24) }; Content = root;
        var title = new StackPanel(); DockPanel.SetDock(title, Dock.Top); root.Children.Add(title);
        title.Children.Add(new TextBlock { Text = Title, FontSize = 25, FontWeight = FontWeights.SemiBold });
        title.Children.Add(new TextBlock { Text = $"{project.Name} • Version {project.Version}", FontSize = 18, Margin = new Thickness(0, 8, 0, 8) });
        title.Children.Add(new TextBlock { Text = "Exports saved project components, properties, model references and selected results. The ZIP includes world.db, a manifest and included files. It is a visualization snapshot, not a full project backup.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 16) });
        var footer = new StackPanel(); DockPanel.SetDock(footer, Dock.Bottom); root.Children.Add(footer);
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 10), MaxHeight = 110 };
        status.SetResourceReference(TextBlock.ForegroundProperty, "DwmTextBrush"); footer.Children.Add(status);
        var buttons = new WrapPanel(); footer.Children.Add(buttons);
        var export = new Button { Content = "Export Visualization Package…", IsDefault = true, Style = (Style)Application.Current.FindResource("PrimaryButtonStyle"), Margin = new Thickness(0, 0, 10, 0) };
        var close = new Button { Content = "Close", IsCancel = true }; buttons.Children.Add(export); buttons.Children.Add(close);
        var form = new StackPanel(); root.Children.Add(new ScrollViewer { Content = form, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        form.Children.Add(new TextBlock { Text = $"{snapshot.Blocks.Count} components (including the project root) • {snapshot.Analyses.Count} analyses • {snapshot.Assets.Count} file references", FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        var include = new CheckBox { Content = "Include referenced model files", IsChecked = true, Margin = new Thickness(0, 14, 0, 8) }; form.Children.Add(include);
        form.Children.Add(new TextBlock { Text = "Files are included individually. Dependencies inside native CAD or Unreal projects are not collected recursively. Missing files and external references are listed in the manifest.", TextWrapping = TextWrapping.Wrap });
        var fileList = new ListBox { ItemsSource = snapshot.Assets.Select(a => $"{a.Role}: {a.Path} — {(File.Exists(a.Path) ? "available" : a.Path.StartsWith("/Game/") || a.Path.StartsWith("/Engine/") ? "Unreal reference" : "missing / external")}").ToArray(), MaxHeight = 110, Margin = new Thickness(0, 10, 0, 16) }; form.Children.Add(fileList);
        form.Children.Add(new TextBlock { Text = "Optional result files", FontSize = 20, FontWeight = FontWeights.SemiBold });
        form.Children.Add(new TextBlock { Text = "CSV: first column Time or Time[s], in seconds; remaining columns are numeric channels. Add units in brackets, e.g. Thrust[N] or Position[rad]. Unlabelled channel units are recorded as unspecified. Results are never generated or substituted.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 10) });
        var selection = new Grid(); selection.ColumnDefinitions.Add(new ColumnDefinition()); selection.ColumnDefinitions.Add(new ColumnDefinition()); form.Children.Add(selection);
        var componentPanel = new StackPanel { Margin = new Thickness(0, 0, 8, 0) }; selection.Children.Add(componentPanel);
        componentPanel.Children.Add(new TextBlock { Text = "Component", Margin = new Thickness(0, 0, 0, 5) });
        var component = new ComboBox { ItemsSource = snapshot.Blocks, DisplayMemberPath = "Name", SelectedIndex = 0 }; componentPanel.Children.Add(component);
        var analysisPanel = new StackPanel { Margin = new Thickness(8, 0, 0, 0) }; Grid.SetColumn(analysisPanel, 1); selection.Children.Add(analysisPanel);
        analysisPanel.Children.Add(new TextBlock { Text = "Source analysis", Margin = new Thickness(0, 0, 0, 5) });
        var analysis = new ComboBox { ItemsSource = snapshot.Analyses, DisplayMemberPath = "Name", SelectedIndex = snapshot.Analyses.Count > 0 ? 0 : -1 }; analysisPanel.Children.Add(analysis);
        form.Children.Add(new TextBlock { Text = "Analysis version / run label (required when adding results)", Margin = new Thickness(0, 12, 0, 5) });
        var version = new TextBox { Text = (analysis.SelectedItem as VisualizationAnalysis)?.Version ?? "" }; form.Children.Add(version);
        analysis.SelectionChanged += (_, _) => version.Text = (analysis.SelectedItem as VisualizationAnalysis)?.Version ?? "";
        var add = new Button { Content = "Add result CSVs…", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 10), IsEnabled = snapshot.Analyses.Count > 0 }; form.Children.Add(add);
        if (snapshot.Analyses.Count == 0) form.Children.Add(new TextBlock { Text = "Add a project analysis before attaching result files. You can export the model snapshot without results.", TextWrapping = TextWrapping.Wrap });
        var grid = new DataGrid { ItemsSource = results, AutoGenerateColumns = false, IsReadOnly = true, CanUserAddRows = false, MinHeight = 140, MaxHeight = 230 };
        foreach (var (heading, path) in new[] { ("CSV file", "File"), ("Component", "Component"), ("Analysis", "Analysis"), ("Version / run", "Version") })
            grid.Columns.Add(new DataGridTextColumn { Header = heading, Binding = new Binding(path), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        form.Children.Add(grid);
        var remove = new Button { Content = "Remove selected result", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0) }; form.Children.Add(remove);
        remove.Click += (_, _) => { if (grid.SelectedItem is ResultRow row) results.Remove(row); };
        add.Click += (_, _) =>
        {
            if (component.SelectedItem is not VisualizationBlock block || analysis.SelectedItem is not VisualizationAnalysis source || string.IsNullOrWhiteSpace(version.Text))
            { status.Text = "Choose a component, source analysis, and analysis version / run label first."; return; }
            var picker = new OpenFileDialog { Title = "Choose result CSV files", Filter = "CSV files|*.csv", Multiselect = true, CheckFileExists = true };
            if (picker.ShowDialog(this) != true) return;
            foreach (var path in picker.FileNames)
                if (!results.Any(r => r.Input.Path == path && r.Input.BlockId == block.Id && r.Input.AnalysisId == source.Id))
                    results.Add(new(System.IO.Path.GetFileName(path), block.Name, source.Name, version.Text.Trim(), new(path, block.Id, source.Id, version.Text.Trim())));
            status.Text = "Result files will be validated during export.";
        };
        export.Click += async (_, _) =>
        {
            var filename = Regex.Replace(project.Name + "-" + project.Version, "[^A-Za-z0-9._-]", "_");
            var picker = new SaveFileDialog { Title = "Save visualization package", Filter = "Visualization package (*.dwmviz.zip)|*.dwmviz.zip", FileName = filename + ".dwmviz.zip", DefaultExt = ".dwmviz.zip", AddExtension = true, OverwritePrompt = true };
            if (picker.ShowDialog(this) != true) return;
            var selectedResults = results.Select(r => r.Input).ToArray(); var includeFiles = include.IsChecked == true;
            try
            {
                exporting = true; form.IsEnabled = false; export.IsEnabled = false; close.IsEnabled = false;
                status.Text = "Exporting saved project data and validating referenced files…";
                var outcome = await Task.Run(() => new VisualizationPackageExporter().Export(picker.FileName, snapshot, selectedResults, includeFiles));
                status.Text = $"Exported {outcome.Blocks} components and {outcome.ResultSources} result sources to {outcome.Path}. {outcome.Warnings.Count} notes are recorded in manifest.json.";
            }
            catch (Exception ex) { status.Text = "Export failed: " + ex.Message; }
            finally { exporting = false; form.IsEnabled = true; export.IsEnabled = true; close.IsEnabled = true; }
        };
        Closing += (_, e) => { if (exporting) e.Cancel = true; };
    }
}
