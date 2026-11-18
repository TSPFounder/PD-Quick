using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Data.Sqlite;
using PDQStudio.Services;
using PDQStudio.ViewModels;
using SysML;

namespace PDQStudio.Views;

public partial class SysMlWorkbenchView : UserControl
{
    private WorldDetailViewModel? model;
    private readonly List<OosemCreatedDiagram> diagrams = [];
    private SysMlProject? selectedProject;
    private string? selectedDiagramId;
    private bool rebuilding;
    private bool compact;
    private string category = "All";
    private OosemCreatedDiagram? activeDiagram;

    public SysMlWorkbenchView()
    {
        InitializeComponent();
        Loaded += (_, _) => AttachModel();
        Unloaded += (_, _) => DetachModel();
        SizeChanged += (_, _) => UpdateLayoutMode();
    }

    private void UpdateLayoutMode()
    {
        var next = ActualWidth < 920;
        if (next == compact) return;
        compact = next;
        Grid.SetColumn(Inspector, compact ? 0 : 4);
        Grid.SetRow(Inspector, compact ? 1 : 0);
        Grid.SetColumnSpan(Inspector, compact ? 5 : 1);
        Inspector.Height = compact ? 300 : double.NaN;
        Inspector.Margin = compact ? new Thickness(0, 10, 0, 0) : new Thickness(0);
        InspectorSplitter.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        WorkspaceGrid.ColumnDefinitions[3].Width = new GridLength(compact ? 0 : 6);
        WorkspaceGrid.ColumnDefinitions[4].MinWidth = compact ? 0 : 260;
        WorkspaceGrid.ColumnDefinitions[4].Width = new GridLength(compact ? 0 : 310);
        WorkspaceGrid.ColumnDefinitions[0].Width = new GridLength(compact ? 190 : 220);
    }

    private void AttachModel()
    {
        DetachModel();
        model = DataContext as WorldDetailViewModel;
        if (model is null) return;
        model.SysMlProjects.CollectionChanged += ProjectsChanged;
        model.PropertyChanged += ModelChanged;
        LoadDiagrams();
    }

    private void DetachModel()
    {
        if (model is null) return;
        model.SysMlProjects.CollectionChanged -= ProjectsChanged;
        model.PropertyChanged -= ModelChanged;
        model = null;
    }

    private void ProjectsChanged(object? sender, NotifyCollectionChangedEventArgs e) => RebuildBrowser();
    private void ModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WorldDetailViewModel.SysMlStatus))
            StatusText.Text = model?.SysMlStatus ?? "";
        if (e.PropertyName == nameof(WorldDetailViewModel.SelectedSysMlProject) && !rebuilding &&
            model?.SelectedSysMlProject is { } project)
            ShowProject(project);
    }

    private void LoadDiagrams()
    {
        if (model is null) return;
        try
        {
            diagrams.Clear();
            using var db = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = SystemsLibraryStore.DefaultPath, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
            db.Open();
            using var command = db.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='OOSEMCreatedDiagrams'";
            if (Convert.ToInt64(command.ExecuteScalar()) != 0)
            {
                command.CommandText = "SELECT SnapshotJson FROM OOSEMCreatedDiagrams WHERE ProjectId=$project AND TargetApplication='UModel' ORDER BY CreatedUtc,Id";
                command.Parameters.AddWithValue("$project", model.World.WorldId);
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    if (JsonSerializer.Deserialize<OosemCreatedDiagram>(reader.GetString(0)) is { } diagram)
                        diagrams.Add(diagram);
                }
            }
            RebuildBrowser();
        }
        catch (Exception ex) { StatusText.Text = "Could not load diagram previews: " + ex.Message; }
    }

    private void RebuildBrowser()
    {
        if (model is null || Browser is null) return;
        rebuilding = true;
        try
        {
            Browser.Items.Clear();
            var query = SearchInput.Text.Trim();
            foreach (var project in model.SysMlProjects)
            {
                var all = diagrams.Where(d => d.UModelProjectId == project.Id && (category == "All" || Category(d) == category)).ToList();
                var children = all.Where(d => d.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    project.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    d.Representation?.Nodes.Any(n => n.Name.Contains(query, StringComparison.OrdinalIgnoreCase)) == true).ToList();
                if (query.Length > 0 && children.Count == 0 && !project.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                    continue;
                var root = new TreeViewItem { Header = project.Name, Tag = project, IsExpanded = true };
                Browser.Items.Add(root);
                foreach (var group in children.GroupBy(Category))
                {
                    var folder = new TreeViewItem { Header = group.Key, IsExpanded = true };
                    root.Items.Add(folder);
                    foreach (var diagram in group)
                    {
                        var item = new TreeViewItem { Header = diagram.Title, Tag = diagram, ToolTip = diagram.NativeType, IsExpanded = diagram.Id == selectedDiagramId };
                        folder.Items.Add(item);
                        if (diagram.Representation is { } representation)
                            foreach (var node in representation.Nodes)
                                item.Items.Add(new TreeViewItem { Header = node.Name, Tag = (diagram, node.Id), ToolTip = node.Kind });
                        if (diagram.Id == selectedDiagramId) item.IsSelected = true;
                    }
                }
                if (selectedDiagramId is null && project.Id == model.SelectedSysMlProject?.Id) root.IsSelected = true;
            }
        }
        finally { rebuilding = false; }
        if (model.SelectedSysMlProject is { } selected) ShowProject(selected);
        if (diagrams.FirstOrDefault(d => d.Id == selectedDiagramId) is { } existing) ShowDiagram(existing);
        else
        {
            selectedDiagramId = null;
            activeDiagram = null;
            ClearDiagram();
            DiagramTitle.Text = selectedProject?.Name ?? "SysML workspace";
            PreviewHint.Text = "Choose a saved diagram, or use Open in UModel to inspect the native project.";
        }
    }

    private void Browser_Selected(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (rebuilding || model is null || Browser.SelectedItem is not TreeViewItem selected) return;
        if (selected.Tag is SysMlProject project)
        {
            selectedDiagramId = null;
            activeDiagram = null;
            model.SelectedSysMlProject = project;
            ShowProject(project);
            ClearDiagram();
            DiagramTitle.Text = project.Name;
            PreviewHint.Text = "Choose a saved diagram, or use Open in UModel to inspect the native project.";
            DiagramDetails.Text = "UModel project file\n" + project.UModelProjectPath;
        }
        else if (selected.Tag is OosemCreatedDiagram || selected.Tag is ValueTuple<OosemCreatedDiagram, string>)
        {
            var diagram = selected.Tag is OosemCreatedDiagram saved ? saved : ((ValueTuple<OosemCreatedDiagram, string>)selected.Tag).Item1;

            selectedDiagramId = diagram.Id;
            model.SelectedSysMlProject = model.SysMlProjects.FirstOrDefault(p => p.Id == diagram.UModelProjectId);
            if (model.SelectedSysMlProject is { } owner) ShowProject(owner);
            ShowDiagram(diagram);
            if (selected.Tag is ValueTuple<OosemCreatedDiagram, string> nodeSelection)
                DiagramCanvas.Children.OfType<Button>().FirstOrDefault(b => Equals(b.Tag, nodeSelection.Item2))?.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
    }

    private void ShowProject(SysMlProject project)
    {
        if (selectedProject?.Id != project.Id || !ProjectName.IsKeyboardFocusWithin && !ProjectDescription.IsKeyboardFocusWithin)
        {
            ProjectName.Text = project.Name;
            ProjectDescription.Text = project.Description;
        }
        selectedProject = project;
        ProjectFile.Text = project.UModelProjectPath;
        SaveProject.IsEnabled = true;
    }

    private void ClearDiagram()
    {
        DiagramCanvas.Children.Clear();
        SelectedElementName.Text = ""; SelectedElementType.Text = "";
        ElementDetails.Text = "Select a diagram node to inspect its saved properties.";
    }

    private void ShowDiagram(OosemCreatedDiagram diagram)
    {
        activeDiagram = diagram;
        DiagramTitle.Text = diagram.Title;
        PreviewHint.Text = "Saved OOSEM snapshot \u2022 " + diagram.NativeType + " \u2022 " + diagram.Status +
            ". Open in UModel for the current native model.";
        ClearDiagram();
        SelectedElementName.Text = ""; SelectedElementType.Text = "";
        ElementDetails.Text = "Select a diagram node to inspect its saved properties.";
        var representation = diagram.Representation;
        DiagramDetails.Text = $"Type\n{diagram.NativeType}\n\nOOSEM step\n{diagram.Template.Step}\n\nStatus\n{diagram.Status}\n\nSource\n{diagram.UModelProjectPath}";
        if (representation is null || representation.Nodes.Count == 0)
        {
            PreviewHint.Text = "This record has no saved diagram geometry. Open in UModel to view it.";
            return;
        }
        const double width = 190, height = 94;
        var nodes = representation.Nodes.ToDictionary(node => node.Id);
        var minX = representation.Nodes.Min(n => n.X);
        var minY = representation.Nodes.Min(n => n.Y);
        Point Position(OosemTemplateNode node) => new(node.X - minX + 35, node.Y - minY + 35);
        DiagramCanvas.Width = representation.Nodes.Max(n => Position(n).X) + width + 35;
        DiagramCanvas.Height = representation.Nodes.Max(n => Position(n).Y) + height + 35;
        foreach (var link in representation.Links)
        {
            if (!nodes.TryGetValue(link.Source, out var source) || !nodes.TryGetValue(link.Target, out var target)) continue;
            var a = Position(source); var b = Position(target);
            if (b.Y > a.Y + height)
            {
                var sourceX = a.X + width / 2;
                var targetX = b.X + width / 2;
                var sourceY = a.Y + height;
                var middleY = (sourceY + b.Y) / 2;
                var line = new Polyline { StrokeThickness = 1.5, Points = new PointCollection {
                    new(sourceX, sourceY), new(sourceX, middleY), new(targetX, middleY), new(targetX, b.Y) } };
                line.SetResourceReference(Shape.StrokeProperty, "DwmTextBrush");
                DiagramCanvas.Children.Add(line);
                if (link.Kind.Contains("composition", StringComparison.OrdinalIgnoreCase))
                {
                    var diamond = new Polygon { Points = new PointCollection { new(sourceX,sourceY), new(sourceX-5,sourceY+7), new(sourceX,sourceY+14), new(sourceX+5,sourceY+7) } };
                    diamond.SetResourceReference(Shape.FillProperty, "DwmTextBrush");
                    DiagramCanvas.Children.Add(diamond);
                }
                var arrow = new Polygon { Points = new PointCollection { new(targetX,b.Y), new(targetX-4,b.Y-8), new(targetX+4,b.Y-8) } };
                arrow.SetResourceReference(Shape.FillProperty, "DwmTextBrush");
                DiagramCanvas.Children.Add(arrow);
            }
            else
            {
                var line = new Line { X1=a.X+width/2, Y1=a.Y+height/2, X2=b.X+width/2, Y2=b.Y+height/2, StrokeThickness=1.5 };
                line.SetResourceReference(Shape.StrokeProperty, "DwmTextBrush");
                DiagramCanvas.Children.Add(line);
            }
        }
        foreach (var node in representation.Nodes)
        {
            var text = new TextBlock { Text = "«" + node.Kind + "»\n" + node.Name, TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center, FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(8) };
            text.SetResourceReference(TextBlock.ForegroundProperty, "DwmTextBrush");
            var block = new Button { Content = text, Tag = node.Id, Width = width, Height = height,
                ToolTip = node.Description, Padding = new Thickness(4), BorderThickness = new Thickness(1.3) };
            block.SetResourceReference(Control.BackgroundProperty, "DwmCardBrush");
            block.SetResourceReference(Control.BorderBrushProperty, "DwmTextBrush");
            block.Click += (_, _) =>
            {
                foreach (var candidate in DiagramCanvas.Children.OfType<Button>())
                {
                    candidate.SetResourceReference(Control.BorderBrushProperty, "DwmTextBrush");
                    candidate.SetResourceReference(Control.BackgroundProperty, "DwmCardBrush");
                    candidate.BorderThickness = new Thickness(1.3);
                }
                block.SetResourceReference(Control.BackgroundProperty, "DwmSelectionBrush");
                block.BorderThickness = new Thickness(2.5);
                block.SetResourceReference(Control.BorderBrushProperty, "DwmCadBrush");
                SelectedElementName.Text = node.Name; SelectedElementType.Text = node.Kind;
                ElementDetails.Text = node.Description;
            };
            var position = Position(node);
            Canvas.SetLeft(block, position.X); Canvas.SetTop(block, position.Y);
            DiagramCanvas.Children.Add(block);
        }
        DiagramDetails.Text += "\n\nSaved relationships\n" + string.Join("\n",
            representation.Links.Select(link => $"{link.Source} \u2192 {link.Target} ({link.Kind})"));
    }

    private static string Category(OosemCreatedDiagram diagram)
    {
        var type = diagram.NativeType.ToLowerInvariant();
        if (type.Contains("requirement")) return "Requirements";
        if (type.Contains("activity") || type.Contains("sequence") || type.Contains("state") || type.Contains("use case")) return "Behavior";
        return "Structure";
    }

    private void Category_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is not RadioButton { Tag: string value }) return;
        category = value;
        if (Browser is not null) { selectedDiagramId = null; activeDiagram = null; RebuildBrowser(); }
    }

    private void Validate_Click(object sender, RoutedEventArgs e)
    {
        if (activeDiagram?.Representation is not { } representation)
        { StatusText.Text = "Select a saved diagram to validate its snapshot."; return; }
        var ids = representation.Nodes.Select(n => n.Id).ToHashSet();
        var issues = new List<string>();
        if (ids.Count != representation.Nodes.Count) issues.Add("Duplicate node identifiers.");
        if (representation.Nodes.Any(n => string.IsNullOrWhiteSpace(n.Name))) issues.Add("One or more nodes need names.");
        if (representation.Links.Any(l => !ids.Contains(l.Source) || !ids.Contains(l.Target))) issues.Add("One or more relationships reference missing nodes.");
        if (ids.Count == 0) issues.Add("No saved nodes.");
        StatusText.Text = issues.Count == 0 ? "Snapshot validation passed: all nodes are named and relationship endpoints exist. Use UModel for native model validation." : string.Join(" ", issues);
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        if (activeDiagram is null) { StatusText.Text = "Select a saved diagram to export."; return; }
        var dialog = new Microsoft.Win32.SaveFileDialog { Title = "Export saved diagram snapshot", Filter = "JSON snapshot (*.json)|*.json", FileName = "diagram-snapshot.json" };
        if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;
        try { File.WriteAllText(dialog.FileName, JsonSerializer.Serialize(activeDiagram, new JsonSerializerOptions { WriteIndented = true })); StatusText.Text = "Saved diagram snapshot exported."; }
        catch (Exception ex) { StatusText.Text = "Could not export snapshot: " + ex.Message; }
    }

    private void Search_Changed(object sender, TextChangedEventArgs e) => RebuildBrowser();
    private void Refresh_Click(object sender, RoutedEventArgs e)
    {
        model?.RefreshSysMlProjects();
        LoadDiagrams();
    }
    private void NewDiagram_Click(object sender, RoutedEventArgs e)
    {
        if (model is null) return;
        try
        {
            new OosemDiagramWindow(model.World.WorldId, model.World.Name, model.SelectedSysMlProject)
            { Owner = Window.GetWindow(this) }.ShowDialog();
            model.RefreshSysMlProjects();
            LoadDiagrams();
        }
        catch (Exception ex) { StatusText.Text = "Could not open diagram creation: " + ex.Message; }
    }
    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (model is null || selectedProject is null) return;
        try
        {
            new SysMlStore().UpdateDetails(model.World.WorldId, selectedProject.Id, ProjectName.Text, ProjectDescription.Text);
            model.RefreshSysMlProjects();
            StatusText.Text = "Project details saved.";
        }
        catch (Exception ex) { StatusText.Text = "Could not save project details: " + ex.Message; }
    }
}
