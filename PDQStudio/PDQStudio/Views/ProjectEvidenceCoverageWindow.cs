using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using DWM.Shared.Reporting;
using PDQStudio.Services;

namespace PDQStudio.Views;

internal sealed class ProjectEvidenceCoverageWindow : Window
{
    private sealed record Row(string Requirement, string Title, string Status, string Document, string Section,
        string Target, string SourcePath, string DocumentPath);

    public ProjectEvidenceCoverageWindow(ProjectDocumentsStore store, string projectId)
    {
        Title = "Project Evidence Coverage";
        Width = 1100;
        Height = 600;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var layout = new DockPanel { Margin = new Thickness(16) };
        Content = layout;
        var footer = new StackPanel();
        DockPanel.SetDock(footer, Dock.Bottom);
        layout.Children.Add(footer);
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap };
        footer.Children.Add(status);
        var actions = new WrapPanel();
        footer.Children.Add(actions);
        var grid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, SelectionMode = DataGridSelectionMode.Single };
        layout.Children.Add(grid);
        foreach (var (label, property) in new (string, string)[]
        {
            ("Requirement", nameof(Row.Requirement)), ("Title", nameof(Row.Title)), ("Evidence Status", nameof(Row.Status)),
            ("Document", nameof(Row.Document)), ("Section", nameof(Row.Section)), ("Target", nameof(Row.Target)),
            ("Source", nameof(Row.SourcePath))
        })
            grid.Columns.Add(new DataGridTextColumn { Header = label, Binding = new Binding(property) });

        IReadOnlyList<Row> rows = [];
        var reviewOnly = new CheckBox { Content = "Show items needing review", Margin = new Thickness(8), VerticalAlignment = VerticalAlignment.Center };
        actions.Children.Add(reviewOnly);
        var sourceFilter = new TextBox { Width = 230, Margin = new Thickness(6) };
        actions.Children.Add(new TextBlock { Text = "Source or target contains", VerticalAlignment = VerticalAlignment.Center });
        actions.Children.Add(sourceFilter);
        sourceFilter.TextChanged += (_, _) => Filter();
        reviewOnly.Checked += (_, _) => Filter();
        reviewOnly.Unchecked += (_, _) => Filter();
        Button("Open Document", () => Open((grid.SelectedItem as Row)?.DocumentPath));
        Button("Open Source", () => Open((grid.SelectedItem as Row)?.SourcePath));
        Loaded += async (_, _) =>
        {
            status.Text = "Checking linked sources…";
            try
            {
                rows = await Task.Run(() => ReadRows(store, projectId));
                Filter();
                status.Text = "Status compares source files with their linked revisions.";
            }
            catch (Exception ex) { status.Text = ex.Message; }
        };

        void Filter()
        {
            var query = sourceFilter.Text.Trim();
            grid.ItemsSource = rows.Where(row =>
                (reviewOnly.IsChecked != true || row.Status != "Source matches link") &&
                (query.Length == 0 || row.SourcePath.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    row.Target.Contains(query, StringComparison.OrdinalIgnoreCase))).ToArray();
        }
        void Button(string text, Action action)
        {
            var button = new Button { Content = text, Margin = new Thickness(6), Padding = new Thickness(8, 4, 8, 4) };
            actions.Children.Add(button);
            button.Click += (_, _) =>
            {
                try { action(); }
                catch (Exception ex) { status.Text = ex.Message; }
            };
        }
    }

    private static void Open(string? path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            throw new FileNotFoundException("Select a row with an available file.");
        using var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    private static IReadOnlyList<Row> ReadRows(ProjectDocumentsStore store, string projectId)
    {
        var requirements = new RequirementsStore(store.DatabasePath).ListProjectIndex(projectId)
            .ToDictionary(item => item.Id, item => item.Title, StringComparer.OrdinalIgnoreCase);
        var linked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var hashes = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var rows = new List<Row>();
        foreach (var document in store.ListProject(projectId))
        foreach (var artifact in store.ListArtifacts(projectId, document.FilePath))
        {
            if (!hashes.TryGetValue(artifact.SourcePath, out var hash))
            {
                try { hash = File.Exists(artifact.SourcePath) ? ReportFiles.Hash(artifact.SourcePath) : null; }
                catch (IOException) { hash = null; }
                catch (UnauthorizedAccessException) { hash = null; }
                hashes.Add(artifact.SourcePath, hash);
            }

            var resolved = requirements.TryGetValue(artifact.RequirementId, out var title);
            if (resolved) linked.Add(artifact.RequirementId);
            var status = hash is null ? "Source unavailable"
                : hash != artifact.SourceHash ? "Source changed"
                : !File.Exists(document.FilePath) ? "Document unavailable"
                : !resolved && artifact.RequirementId.Length > 0 ? "Requirement unresolved"
                : "Source matches link";
            rows.Add(new(artifact.RequirementId, title ?? "", status, document.Name, artifact.SectionAnchor,
                artifact.Target, artifact.SourcePath, document.FilePath));
        }
        rows.AddRange(requirements.Where(requirement => !linked.Contains(requirement.Key))
            .Select(requirement => new Row(requirement.Key, requirement.Value, "No document evidence link", "", "", "", "", "")));
        return rows.OrderBy(row => row.Requirement, StringComparer.OrdinalIgnoreCase).ThenBy(row => row.Document).ToArray();
    }
}
