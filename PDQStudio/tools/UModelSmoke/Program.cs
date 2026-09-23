using SysML;
using System.Xml.Linq;
internal static class Program
{
    [STAThread]
    static void Main()
    {
        var path = Path.Combine(Path.GetTempPath(), "PDQ-SysML-" + Guid.NewGuid().ToString("N") + ".ump");
        using (var creator = new SysmlDiagramCreator(visible: false, leaveOpen: false))
        {
            foreach (var kind in SysmlDiagramCreator.Kinds)
                Console.WriteLine("Created " + creator.Create(path, kind));
            if (creator.Create(path, SysmlDiagramCreator.Kinds[0]) != "Requirements 2") throw new Exception("Duplicate name check failed");
        }
        var xml = XDocument.Load(path);
        foreach (var kind in SysmlDiagramCreator.Kinds)
            if (!xml.Descendants().Any(e => e.Name.LocalName == kind.StoredKind)) throw new Exception("Missing " + kind.Label);
        using (var reopened = new SysmlDiagramCreator(visible: false, leaveOpen: false))
            if (reopened.Create(path, SysmlDiagramCreator.Kinds[0]) != "Requirements 3") throw new Exception("Reopen check failed");
        Console.WriteLine("PASS: nine native SysML types, duplicate names, save and reopen. " + path);
    }
}