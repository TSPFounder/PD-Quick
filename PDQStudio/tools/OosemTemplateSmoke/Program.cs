using SysML;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

class Program
{
    [STAThread] static void Main(string[] args)
    {
        string catalog=args.Length>0?args[0]:Path.Combine(AppContext.BaseDirectory,"OOSEM","catalog.json");
        string path=Path.Combine(Path.GetTempPath(),"OOSEM-templates-"+Guid.NewGuid().ToString("N")+".ump");
        using var json=JsonDocument.Parse(File.ReadAllText(catalog));
        int count=0,expectedNodes=0,expectedLinks=0;
        using(var creator=new SysmlDiagramCreator(false,false))
        {
            foreach(var row in json.RootElement.GetProperty("Diagrams").EnumerateArray())
            {
                string Get(string field)=>row.GetProperty(field).ValueKind==JsonValueKind.Null?"":row.GetProperty(field).GetString()??"";
                var type=Get("DiagramType").Trim();if(type is "Tables" or "Fishbone")continue;
                var kind=SysmlDiagramCreator.Kinds.Single(k=>k.Label==type);
                var values=new Dictionary<string,string>{{"SoI","UAV"},{"Component","Airframe"},{"Node Logical Architecture SubSystem","Flight control"},{"Functional Requirement","Navigate route"},{"Enterprise Use Case","Fly mission"},{"Mission Requirement","Mission performance"},{"MoE Name","Mission effectiveness"}};
                string Resolve(string text)=>Regex.Replace(text,@"<([^<>]+)>",m=>values[m.Groups[1].Value]);
                var plan=OosemDiagramTemplate.Build(kind.Label,Resolve(Get("Step")),Resolve(Get("Name")),Get("OOSEMCategory"),values);
                var title=new[]{Get("DiagramName"),Get("Name"),Get("Step"),type}.First(s=>!string.IsNullOrWhiteSpace(s));
                creator.Create(path,kind,Resolve(title),plan);
                count++;expectedNodes+=plan.Nodes.Count;expectedLinks+=plan.Links.Count;
                Console.WriteLine($"PASS row {row.GetProperty("SourceRow")}: {type} ({plan.Nodes.Count} nodes/{plan.Links.Count} links)");
            }
        }
        var xml=XDocument.Load(path);
        var nativeDiagrams=xml.Descendants().Where(e=>SysmlDiagramCreator.Kinds.Any(k=>k.StoredKind==e.Name.LocalName)).ToArray();
        if(nativeDiagrams.Length!=count)throw new Exception("Missing native diagrams");
        foreach(var d in nativeDiagrams)
            if(!d.Descendants().Any(e=>e.Attribute("guiLink_Element")!=null))throw new Exception("Empty diagram");
        var references=nativeDiagrams.SelectMany(d=>d.Descendants().Where(e=>e.Attribute("guiLink_Element")!=null)).ToArray();
        if(references.Length<expectedNodes+expectedLinks)throw new Exception("Missing saved nodes or links");
        using(var reopened=new SysmlDiagramCreator(false,false))reopened.OpenProject(path);
        Console.WriteLine($"PASS: {count} catalog diagrams; {expectedNodes} elements; {expectedLinks} relationships; saved and reopened. {path}");
    }
}
