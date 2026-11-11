using System.IO;
using Newtonsoft.Json.Linq;
using SysML;

namespace PDQStudio.Tools;

/// <summary>One native UModel diagram to create: its SysML kind label, title and populated content.</summary>
public sealed record UavDiagramPlan(string Kind, string Title, OosemDiagramTemplate Template);

/// <summary>
/// Turns the baseline's requirements, allocations and system hierarchy into diagram content for
/// SysmlDiagramCreator: one requirement diagram per mission requirement (deriveReqt from each derived
/// system requirement, satisfy from each allocated system, verify from each planned check), a block
/// definition diagram of the Family of Systems, and a use case diagram per mission.
/// Building the plans needs no UModel; creating them does.
/// </summary>
public static class UavUModelDiagrams
{
    private const int Column = 260, Row = 170, Top = 110;

    public static IReadOnlyList<UavDiagramPlan> Build(JObject baseline)
    {
        var plans = new List<UavDiagramPlan>();
        foreach (var mission in baseline["mission_requirements"]!) plans.Add(RequirementTrace(baseline, mission));
        plans.Add(Structure(baseline));
        foreach (var mission in baseline["missions"]!)
            if (baseline["use_cases"]!.Any(u => (string)u["mission"]! == (string)mission["key"]!)) plans.Add(UseCases(baseline, mission));
        return plans;
    }

    private static UavDiagramPlan RequirementTrace(JObject baseline, JToken mission)
    {
        var number = (string)mission["number"]!;
        var nodes = new List<OosemTemplateNode>();
        var links = new List<OosemTemplateLink>();
        var derived = baseline["system_requirements"]!.Where(s => s["derived_from"]!.Any(d => (string)d! == number)).ToList();
        var systems = derived.SelectMany(s => s["allocated_to"]!.Select(a => (string)a!)).Distinct().ToList();
        nodes.Add(new(number, "Requirement", number + " " + (string)mission["title"]!, 40 + Column * Math.Max(derived.Count - 1, 0) / 2, Top, (string)mission["text"]!));
        for (int i = 0; i < derived.Count; i++)
        {
            var id = (string)derived[i]["number"]!;
            nodes.Add(new(id, "Requirement", id + " " + (string)derived[i]["title"]!, 40 + Column * i, Top + Row, (string)derived[i]["text"]!));
            links.Add(new("DeriveReqt", id, number));
        }
        for (int i = 0; i < systems.Count; i++) nodes.Add(new("block:" + systems[i], "Block", systems[i], 40 + Column * i, Top + Row * 2));
        foreach (var requirement in derived)
            foreach (var system in requirement["allocated_to"]!)
                links.Add(new("Satisfy", "block:" + (string)system!, (string)requirement["number"]!));
        var checks = baseline["verification"]!.Where(v => derived.Any(d => (string)d["number"]! == (string)v["requirement"]!)).ToList();
        for (int i = 0; i < checks.Count; i++)
        {
            var id = (string)checks[i]["id"]!;
            nodes.Add(new("check:" + id, "TestCase", id, 40 + Column * i, Top + Row * 3,
                $"{checks[i]["method"]}: {checks[i]["procedure"]} Threshold: {checks[i]["threshold"]}."));
            links.Add(new("Verify", "check:" + id, (string)checks[i]["requirement"]!));
        }
        var needs = string.Join(", ", mission["needs"]!);
        return new("Requirements", number + " requirement trace", new OosemDiagramTemplate(
            "Analyze System Requirements", number + " requirement trace", "UAV baseline " + (string)baseline["meta"]!["baseline"]!,
            nodes, links, $"Source needs: {needs}. Requirement ids carry the creator's TEMPLATE- prefix; the PD Quick records hold the approved wording. "
                + "Thresholds marked TBD (G2) are not approved values."));
    }

    private static UavDiagramPlan Structure(JObject baseline)
    {
        var nodes = new List<OosemTemplateNode>();
        var links = new List<OosemTemplateLink>();
        var root = baseline["systems"]!;
        var parts = root["children"]!.ToList();
        var column = 0;
        var rootName = (string)root["name"]!;
        foreach (var part in parts)
        {
            var name = (string)part["name"]!;
            var first = column;
            foreach (var leaf in part["children"] ?? new JArray())
            {
                nodes.Add(new((string)leaf["name"]!, "Block", (string)leaf["name"]!, 40 + Column * column++, Top + Row * 2, (string?)leaf["description"] ?? ""));
                links.Add(new("Composition", name, (string)leaf["name"]!));
            }
            if (column == first) column++;
            nodes.Add(new(name, "Block", name, 40 + Column * (first + column - 1) / 2, Top + Row, (string?)part["description"] ?? ""));
            links.Add(new("Composition", rootName, name));
        }
        nodes.Add(new(rootName, "Block", rootName, 40 + Column * (column - 1) / 2, Top, (string?)root["description"] ?? ""));
        // The creator resolves link ends by node id, so every node must exist before a link names it.
        return new("Block Definition", "Family of Systems structure", new OosemDiagramTemplate(
            "Define Logical Architecture", "Family of Systems structure", "UAV baseline " + (string)baseline["meta"]!["baseline"]!,
            nodes, links, "Family of Systems, its systems of interest and their subsystems, as recorded in PD Quick Systems."));
    }

    private static UavDiagramPlan UseCases(JObject baseline, JToken mission)
    {
        var nodes = new List<OosemTemplateNode>();
        var links = new List<OosemTemplateLink>();
        var cases = baseline["use_cases"]!.Where(u => (string)u["mission"]! == (string)mission["key"]!).ToList();
        var actors = cases.Select(u => (string)u["actor"]!).Distinct().ToList();
        for (int i = 0; i < actors.Count; i++)
        {
            var person = baseline["stakeholders"]!.Single(s => (string)s["id"]! == actors[i]);
            nodes.Add(new("actor:" + actors[i], "Actor", (string)person["name"]!, 40, Top + Row * i, (string)person["role"]!));
        }
        for (int i = 0; i < cases.Count; i++)
        {
            var id = (string)cases[i]["id"]!;
            nodes.Add(new(id, "UseCase", id + " " + (string)cases[i]["name"]!, 40 + Column * 2, Top + Row * i, (string)cases[i]["description"]!));
            links.Add(new("Association", "actor:" + (string)cases[i]["actor"]!, id));
        }
        var title = (string)mission["name"]! + " use cases";
        return new("Use Case", title, new OosemDiagramTemplate("Analyze Stakeholder Needs", title,
            "UAV baseline " + (string)baseline["meta"]!["baseline"]!, nodes, links,
            "Actors are outside the system boundary. Emergency responders are external and are not modelled as system parts."));
    }
}
