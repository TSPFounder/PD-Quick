using CAD;
using PDQStudio.Services;
using SE_Library;
using Structures;

internal static class ComponentChecks
{
    public static void Run()
    {
        if (typeof(StructuralElement).BaseType != typeof(SE_Component)) throw new Exception("StructuralElement must inherit SE_Component.");
        if (typeof(SE_System).IsAssignableFrom(typeof(SE_Component)) || typeof(CAD_Part).IsAssignableFrom(typeof(SE_Component)))
            throw new Exception("Engineering components must remain distinct from system and CAD classes.");
        var fastener = new Fastener { ID = "fastener-1", Name = "Bolt1", Version = "A", FastenerType = Fastener.FastenerTypeEnum.Bolt };
        SE_Component component = fastener;
        if (component.Name != fastener.Name || component.Version != fastener.Version) throw new Exception("Fastener identity is hidden by a duplicate property.");
        component.Name = "Bolt2";
        if (fastener.Name != "Bolt2") throw new Exception("Base and derived identity must share the same storage.");
        var owner = new SE_System { ID = "owner-1", Name = "Airframe" };
        fastener.MySystem = owner;
        fastener.MyCAD_Model.Name = "Bolt CAD";
        fastener.MyCAD_Model.MySystem = owner;
        var loaded = (Fastener)ObjectPropertyColumns.DeserializeObject(ObjectPropertyColumns.SerializeObject(fastener), typeof(Fastener));
        if (loaded.Name != "Bolt2" || loaded.ID != "fastener-1" || loaded.FastenerType != Fastener.FastenerTypeEnum.Bolt
            || loaded.MyCAD_Model.Name != "Bolt CAD" || !ReferenceEquals(loaded.MySystem, loaded.MyCAD_Model.MySystem))
            throw new Exception("Component identity, CAD representation or owning-system JSON round trip failed.");
        const string legacy = "{\"Name\":\"Legacy bolt\",\"Version\":\"B\",\"FastenerType\":0,\"MyCAD_Model\":{\"Name\":\"Legacy CAD\"},\"Holes\":[] ,\"MyLoads\":[]}";
        var old = (Fastener)ObjectPropertyColumns.DeserializeObject(legacy, typeof(Fastener));
        if (old.Name != "Legacy bolt" || old.Version != "B" || old.MyCAD_Model.Name != "Legacy CAD"
            || old.Requirements is null || old.Interfaces is null || old.Parameters is null || old.Tests is null)
            throw new Exception("Legacy structural JSON is incompatible with SE_Component.");
        foreach (var item in new StructuralElement[] { new Spar(), new Rib(), new Skin(), new Stringer(), new Bulkhead(), new Fastener() })
        {
            if (item is not SE_Component || item.MyCAD_Model is null || item.Holes.Count != 0 || item.MyLoads.Count != 0)
                throw new Exception("Inherited structural defaults changed.");
        }
        Console.WriteLine("SE_Component checks passed: distinct inheritance, shared identity, owner/CAD reference round trip, legacy JSON and structural defaults.");
    }
}
