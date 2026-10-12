using System.IO;
using System.Text;

namespace PDQStudio.Services;

/// <summary>
/// The C# half of the MATLAB 'pdq' RMI link type (tools/rmi). PD Quick writes a requirements
/// catalog (*.pdqreq) that rmipdqlinktype.m browses and links to, and reads back the links file
/// that pdq_collect_links.m writes. Both are UTF-8 tab-separated text with \\ \t \r \n escapes, so
/// R2011a can parse them with fgetl and regexp alone.
/// </summary>
public static class RmiRequirementCatalog
{
    public const string Extension = ".pdqreq";
    public const string LinkType = "rmipdqlinktype";

    public static int Write(string path, string projectId, string projectName, string missionId, string missionName,
        ProjectRequirements requirements)
    {
        if (!string.Equals(Path.GetExtension(path), Extension, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose a file with the " + Extension + " extension.");
        // The ID written here is the Requirements.RequirementID key, the same one RequirementsStore saves under,
        // so a link stays valid when the requirement title changes.
        var rows = requirements.MissionRequirements.Select(r => (Id: r.ID ?? "", Kind: nameof(RequirementKind.MissionRequirement), Title: r.Title ?? ""))
            .Concat(requirements.SystemRequirements.Select(r => (Id: RequirementsStore.GetRecordId(r), Kind: nameof(RequirementKind.SystemRequirement), Title: r.Title ?? "")))
            .ToArray();
        var blank = rows.FirstOrDefault(r => string.IsNullOrWhiteSpace(r.Id));
        if (blank != default) throw new InvalidOperationException("Requirement '" + blank.Title + "' has no ID and cannot be linked.");
        var text = new StringBuilder();
        text.Append("#pdq-requirements\t1\n");
        text.Append("#project\t").Append(Escape(projectId)).Append('\t').Append(Escape(projectName)).Append('\n');
        text.Append("#mission\t").Append(Escape(missionId)).Append('\t').Append(Escape(missionName)).Append('\n');
        text.Append("RequirementID\tKind\tTitle\n");
        foreach (var row in rows)
            text.Append(Escape(row.Id)).Append('\t').Append(row.Kind).Append('\t').Append(Escape(row.Title)).Append('\n');
        var target = Path.GetFullPath(path);
        var temporary = Path.Combine(Path.GetDirectoryName(target)!, "." + Guid.NewGuid() + ".tmp");
        try { File.WriteAllText(temporary, text.ToString(), new UTF8Encoding(false)); File.Move(temporary, target, overwrite: true); }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
        return rows.Length;
    }

    internal static string Escape(string value) =>
        value.Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\r", "\\r").Replace("\n", "\\n");

    internal static string Unescape(string value)
    {
        if (!value.Contains('\\')) return value;
        var text = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (c == '\\' && i + 1 < value.Length)
            {
                c = value[++i] switch { 't' => '\t', 'n' => '\n', 'r' => '\r', var other => other };
            }
            text.Append(c);
        }
        return text.ToString();
    }
}

/// <summary>One RMI link read from pdq_collect_links.m output.</summary>
public sealed record RmiLink(string Sid, string ObjectPath, string ObjectType, string LinkType, string Document,
    string Location, string Description)
{
    /// <summary>The PD Quick RequirementID for a pdq link; null for Word, Excel, DOORS and other link types.</summary>
    public string? RequirementId =>
        LinkType == RmiRequirementCatalog.LinkType && Location.StartsWith('@') && Location.Length > 1 ? Location[1..] : null;
}

public sealed record RmiLinkReport(string Model, string ModelFile, string Release, IReadOnlyList<RmiLink> Links)
{
    private static readonly string[] Columns = { "SID", "ObjectPath", "ObjectType", "LinkType", "Document", "Location", "Description" };

    public static RmiLinkReport Read(string path)
    {
        string model = "", modelFile = "", release = "", format = "";
        var links = new List<RmiLink>();
        var sawHeader = false;
        var number = 0;
        foreach (var raw in File.ReadLines(path, Encoding.UTF8))
        {
            number++;
            var line = raw.TrimEnd('\r');
            if (line.Length == 0) continue;
            var fields = line.Split('\t').Select(RmiRequirementCatalog.Unescape).ToArray();
            if (line[0] == '#')
            {
                switch (fields[0])
                {
                    case "#pdq-rmi-links" when fields.Length >= 2: format = fields[1]; break;
                    case "#model" when fields.Length >= 3: model = fields[1]; modelFile = fields[2]; break;
                    case "#release" when fields.Length >= 2: release = fields[1]; break;
                }
                continue;
            }
            if (!sawHeader)
            {
                if (!fields.SequenceEqual(Columns)) throw new InvalidDataException($"{path}:{number}: unexpected column header.");
                sawHeader = true;
                continue;
            }
            if (fields.Length != Columns.Length) throw new InvalidDataException($"{path}:{number}: expected {Columns.Length} fields.");
            links.Add(new RmiLink(fields[0], fields[1], fields[2], fields[3], fields[4], fields[5], fields[6]));
        }
        if (format != "1") throw new InvalidDataException(path + " is not a version 1 pdq-rmi-links file.");
        return new RmiLinkReport(model, modelFile, release, links);
    }

    /// <summary>pdq links whose RequirementID is not in the catalog: the requirement was deleted or belongs to another mission.</summary>
    public IReadOnlyList<RmiLink> Orphans(IEnumerable<string> requirementIds)
    {
        var known = new HashSet<string>(requirementIds, StringComparer.Ordinal);
        return Links.Where(l => l.RequirementId is { } id && !known.Contains(id)).ToArray();
    }
}

/// <summary>pdq://requirement/&lt;RequirementID&gt;, opened by rmipdqlinktype.m when the scheme is registered.</summary>
public static class PdqUri
{
    private const string Prefix = "pdq://requirement/";

    public static string ForRequirement(string requirementId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(requirementId);
        return Prefix + Uri.EscapeDataString(requirementId);
    }

    public static bool TryParseRequirement(string? uri, out string requirementId)
    {
        requirementId = "";
        if (uri is null || !uri.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) return false;
        var tail = uri[Prefix.Length..].TrimEnd('/');
        if (tail.Length == 0 || tail.Contains('/')) return false;
        requirementId = Uri.UnescapeDataString(tail);
        return requirementId.Trim().Length > 0;
    }
}
