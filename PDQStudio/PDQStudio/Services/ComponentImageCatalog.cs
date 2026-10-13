using System.Text.RegularExpressions;

namespace PDQStudio.Services;

/// <summary>Maps generic stabilizer template objects as well as dedicated component classes.</summary>
internal static class ComponentImageCatalog
{
    internal static string Resolve(string componentType, string? name, string? cadName)
    {
        if(componentType != "StructuralElement" && componentType != "SE_Component") return componentType;
        foreach(var candidate in new[] { name, cadName })
        {
            if(string.IsNullOrWhiteSpace(candidate)) continue;
            foreach(var (key, pattern) in new[] {
                ("LeadingEdge", @"(?:^|[\s/\\_-])Leading[\s_-]*Edge[\s_-]*\d*$"),
                ("TrailingEdge", @"(?:^|[\s/\\_-])Trailing[\s_-]*Edge[\s_-]*\d*$"),
                ("Tip", @"(?:^|[\s/\\_-])Tip[\s_-]*\d*$") })
                if(Regex.IsMatch(candidate.Trim(),pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)) return key;
        }
        return componentType;
    }
}
