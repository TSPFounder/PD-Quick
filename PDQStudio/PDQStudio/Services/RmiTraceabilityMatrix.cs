using System.IO;
using System.Text;
using DWM.Shared.Matlab;

namespace PDQStudio.Services;

/// <summary>One requirement and the Simulink objects that link to it, by either route.</summary>
public sealed record RmiTraceRow(string RequirementId, string Kind, string Title, IReadOnlyList<RmiLink> PdqLinks, IReadOnlyList<RmiLink> ExcelLinks, IReadOnlyList<RmiLink> WordLinks)
{
    public bool IsTraced => PdqLinks.Count + ExcelLinks.Count + WordLinks.Count > 0;
    public string Status => IsTraced ? "Traced" : "Untraced";
    // Separate properties for the grid: the lists are arrays, whose Count is an explicit interface member WPF cannot bind to.
    public int PdqCount => PdqLinks.Count;
    public int ExcelCount => ExcelLinks.Count;
    public int WordCount => WordLinks.Count;
    /// <summary>Distinct object paths, so a block linked both ways is listed once.</summary>
    public IReadOnlyList<string> Objects => PdqLinks.Concat(ExcelLinks).Concat(WordLinks).Select(l => l.ObjectPath).Distinct(StringComparer.Ordinal).ToArray();
    public string ObjectsText => string.Join("; ", Objects);
    public string KindText => Kind == nameof(RequirementKind.MissionRequirement) ? "Mission" : "System";
}

/// <summary>
/// Requirements of one mission against the links in one model: what is traced, what is not, and
/// which links point at nothing this mission holds.
/// </summary>
public sealed record RmiTraceabilityMatrix(RmiLinkReport Report, IReadOnlyList<RmiTraceRow> Rows, IReadOnlyList<RmiLink> Orphans, IReadOnlyList<RmiLink> OtherLinks)
{
    public int TracedCount => Rows.Count(r => r.IsTraced);

    public static RmiTraceabilityMatrix Build(ProjectRequirements requirements, RmiLinkReport report)
    {
        var routed = report.Links.Where(l => l.RequirementId is not null).ToLookup(l => l.RequirementId!, StringComparer.Ordinal);
        var rows = RmiRequirementCatalog.Rows(requirements).Select(r => new RmiTraceRow(r.Id, r.Kind, r.Title,
            routed[r.Id].Where(l => l.Route == RmiRoute.Pdq).ToArray(),
            routed[r.Id].Where(l => l.Route == RmiRoute.Excel).ToArray(),
            routed[r.Id].Where(l => l.Route == RmiRoute.Word).ToArray())).ToArray();
        return new(report, rows, report.Orphans(rows.Select(r => r.RequirementId)), report.Links.Where(l => l.Route is null).ToArray());
    }

    public string Summary =>
        $"{TracedCount} of {Rows.Count} requirements are linked from {Report.Model} (MATLAB R{Report.Release.TrimStart('R')}). " +
        $"{Rows.Count - TracedCount} untraced, {Orphans.Count} link(s) to requirements not in this mission, " +
        $"{OtherLinks.Count} other link(s) (for example, Word bookmarks or Excel cells).";

    /// <summary>One line per requirement, then the orphans, for a review record outside PD Quick.</summary>
    public void SaveCsv(string path)
    {
        var text = new StringBuilder();
        text.AppendLine("Status,Kind,RequirementID,Title,PdqLinks,ExcelLinks,Objects,WordLinks");
        foreach (var row in Rows)
            text.AppendLine(string.Join(",", row.Status, row.KindText, Csv(row.RequirementId), Csv(row.Title),
                row.PdqLinks.Count, row.ExcelLinks.Count, Csv(row.ObjectsText), row.WordCount));
        foreach (var link in Orphans)
            text.AppendLine(string.Join(",", "Orphan link", Csv(link.Route.ToString() ?? ""), Csv(link.RequirementId ?? ""), Csv(link.Description),
                link.Route == RmiRoute.Pdq ? 1 : 0, link.Route == RmiRoute.Excel ? 1 : 0, Csv(link.ObjectPath), link.Route == RmiRoute.Word ? 1 : 0));
        var target = Path.GetFullPath(path);
        var temporary = Path.Combine(Path.GetDirectoryName(target)!, "." + Guid.NewGuid() + ".tmp");
        try { File.WriteAllText(temporary, text.ToString(), new UTF8Encoding(true)); File.Move(temporary, target, overwrite: true); }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    // Quoted always; a leading = + - @ is prefixed so Excel shows it as text instead of running it.
    private static string Csv(string value)
    {
        if (value.Length > 0 && "=+-@".Contains(value[0])) value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}

/// <summary>Runs tools/rmi/pdq_collect_links.m in a MATLAB session and reads its output back.</summary>
public static class RmiLinkCollector
{
    public static string Command(string rmiToolsDirectory, string modelPath, string outputPath) =>
        $"addpath({MatlabStageService.MatlabLiteral(rmiToolsDirectory)}); " +
        $"pdq_collect_links({MatlabStageService.MatlabLiteral(modelPath)}, {MatlabStageService.MatlabLiteral(outputPath)});";

    /// <summary>
    /// Success is judged by the error sentinel and a fresh output file, never by Execute's text:
    /// COM Execute returns MATLAB errors as ordinary strings.
    /// </summary>
    public static RmiLinkReport Collect(IMatlabSession session, string rmiToolsDirectory, string modelPath, string outputPath)
    {
        if (!File.Exists(Path.Combine(rmiToolsDirectory, "pdq_collect_links.m")))
            throw new FileNotFoundException("The MATLAB link tools are missing. Rebuild PD Quick.", Path.Combine(rmiToolsDirectory, "pdq_collect_links.m"));
        if (!File.Exists(modelPath)) throw new FileNotFoundException("The Simulink model was not found.", modelPath);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
        if (File.Exists(outputPath)) File.Delete(outputPath);
        session.Execute(MatlabStageService.BuildGuardedCommand(Command(rmiToolsDirectory, modelPath, outputPath)));
        var error = session.GetCharArray(MatlabStageService.ErrorSentinel);
        if (!string.IsNullOrWhiteSpace(error))
            throw new MatlabStageException("MATLAB could not collect the model's requirement links: " + error +
                (error.Contains("rmi", StringComparison.OrdinalIgnoreCase)
                    ? "\n\nRequirement links need Simulink Verification and Validation (R2011a) or Requirements Toolbox (R2025b)." : ""));
        if (!File.Exists(outputPath))
            throw new MatlabStageException("MATLAB reported no error but wrote no links file to " + outputPath + ".");
        return RmiLinkReport.Read(outputPath);
    }
}
