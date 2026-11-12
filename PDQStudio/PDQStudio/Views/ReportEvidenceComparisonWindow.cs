using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using DWM.Shared.Reporting;

namespace PDQStudio.Views;

internal sealed class ReportEvidenceComparisonWindow : Window
{
    private sealed record Choice(AnalysisReportRun Run)
    {
        public string Label => $"{Run.StartedUtc.ToLocalTime():g} · {Run.Id}";
    }

    private sealed record Difference(string Item, string Baseline, string Selected);

    public ReportEvidenceComparisonWindow(AnalysisReportRun selected, IReadOnlyList<AnalysisReportRun> candidates)
    {
        Title = "Compare Report Runs";
        Width = 1000;
        Height = 570;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var layout = new DockPanel { Margin = new Thickness(16) };
        Content = layout;
        var header = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(header, Dock.Top);
        layout.Children.Add(header);
        header.Children.Add(new TextBlock { Text = "Selected run · " + new Choice(selected).Label });
        header.Children.Add(new TextBlock { Text = "Baseline run", Margin = new Thickness(0, 8, 0, 4) });
        var picker = new ComboBox { DisplayMemberPath = nameof(Choice.Label) };
        header.Children.Add(picker);
        var summary = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 0) };
        header.Children.Add(summary);
        var grid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true };
        layout.Children.Add(grid);
        foreach (var (label, member) in new (string, string)[]
        {
            ("Item", nameof(Difference.Item)), ("Baseline", nameof(Difference.Baseline)), ("Selected", nameof(Difference.Selected))
        })
            grid.Columns.Add(new DataGridTextColumn { Header = label, Binding = new Binding(member),
                Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        picker.SelectionChanged += (_, _) =>
        {
            if (picker.SelectedItem is not Choice baseline) return;
            var before = Entries(baseline.Run);
            var after = Entries(selected);
            var differences = before.Keys.Union(after.Keys, StringComparer.OrdinalIgnoreCase)
                .Select(key => new Difference(key, before.GetValueOrDefault(key, "—"), after.GetValueOrDefault(key, "—")))
                .Where(row => row.Baseline != row.Selected).OrderBy(row => row.Item).ToArray();
            grid.ItemsSource = differences;
            summary.Text = $"{differences.Length} changed report settings, model snapshot values, or evidence references.";
        };
        picker.ItemsSource = candidates.Select(candidate => new Choice(candidate)).ToArray();
        picker.SelectedIndex = 0;
    }

    private static Dictionary<string, string> Entries(AnalysisReportRun run)
    {
        var settings = run.Request.Settings;
        var entries = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["MATLAB release"] = run.MatlabRelease,
            ["Report template"] = settings.Template.ToString(),
            ["Assumptions"] = settings.Assumptions,
            ["Results summary"] = settings.ResultsSummary,
            ["Conclusions"] = settings.Conclusions,
            ["Word output"] = string.IsNullOrEmpty(run.WordPath) ? "None" : "Included"
        };
        foreach (var source in run.Sources)
            entries["Source · " + source.Path] = source.Sha256;
        foreach (var artifact in run.Request.Artifacts ?? [])
        {
            var key = string.IsNullOrEmpty(artifact.LinkId)
                ? $"{artifact.Kind} · {artifact.SourcePath} · {artifact.Target} · {artifact.SectionAnchor}"
                : artifact.LinkId;
            entries["Artifact · " + key] = string.Join(" | ", artifact.Kind, artifact.SourcePath, artifact.Target,
                artifact.SectionAnchor, artifact.RequirementId, artifact.Revision, artifact.LinkedHash,
                artifact.DiagramId, artifact.DiagramElement);
        }
        AddSnapshot(entries, run);
        return entries;
    }

    private static void AddSnapshot(Dictionary<string, string> entries, AnalysisReportRun run)
    {
        if (string.IsNullOrEmpty(run.ModelSnapshotSha256)) return;
        try
        {
            var bytes = File.ReadAllBytes(run.ModelSnapshotPath);
            if (Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)) != run.ModelSnapshotSha256)
                throw new InvalidDataException("The model snapshot changed.");
            using var json = JsonDocument.Parse(bytes);
            foreach (var property in json.RootElement.EnumerateObject())
            {
                if (property.Name != "Blocks")
                {
                    entries["Model · " + property.Name] = property.Value.ToString();
                    continue;
                }

                if (property.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var block in property.Value.EnumerateArray())
                        AddBlock(block);
                }
                else if (property.Value.ValueKind == JsonValueKind.Object)
                    AddBlock(property.Value);
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            entries["Model snapshot status"] = ex.Message;
        }

        void AddBlock(JsonElement block)
        {
            var sid = block.GetProperty("SID").GetString();
            entries["Block · " + sid] = $"{block.GetProperty("Path")} | {block.GetProperty("Type")} | Ports {block.GetProperty("PortCounts")}";
        }
    }
}
