using System.Globalization;
using System.Text.RegularExpressions;
using SE_Library;

namespace PDQStudio.Services;

public static class SystemWbsLevel
{
    public static int GetLevel(SE_System system)
    {
        if (system.WBS_Level > 0) return system.WBS_Level;
        // Older Get from WBS copies retained the catalog code only in their description.
        var match = Regex.Match(system.Description ?? "", @"\bWBS\s+(?<code>(?:[1-9][0-9]*(?:\.[0-9]+)*|L\.[3-6](?:\.[0-9]+)*))(?=\s|[;,)]|\.(?:\s|$)|$)", RegexOptions.IgnoreCase);
        return match.Success ? new WBS_Element { Code = match.Groups["code"].Value.ToUpperInvariant() }.Level : 0;
    }

    public static IReadOnlyList<string> Options(IEnumerable<SE_System> systems, string? selected = null)
    {
        var maximum = Math.Max(10, systems.Select(GetLevel).DefaultIfEmpty(0).Max());
        if (short.TryParse(selected, out var active) && active > maximum) maximum = active;
        return new[] { "All", "None" }.Concat(Enumerable.Range(1, maximum).Select(level => level.ToString(CultureInfo.InvariantCulture))).ToList();
    }
}