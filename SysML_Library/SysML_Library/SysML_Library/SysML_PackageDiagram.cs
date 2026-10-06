namespace SysML;

/// <summary>Packages and their containment, import and dependency relationships.</summary>
public class SysML_PackageDiagram : SysML_Diagram
{
    public SysML_PackageDiagram() : this("Package") { }
    public SysML_PackageDiagram(string name) => Configure(name, DiagramTypeEnum.Package);
    public SysML_PackageDiagram(string name,string itemId) : this(name) => ItemId=itemId;
    public string? ItemId { get; set; }
    public List<SysML_PackageBlock> Packages { get; } = new();
    public List<SysML_Line> PackageRelationships { get; } = new();
    public SysML_PackageBlock AddPackage(string name)
    {
        var package=new SysML_PackageBlock(name);Packages.Add(package);AddBlock(package);return package;
    }
    public SysML_Line AddDependency(SysML_PackageBlock source,SysML_PackageBlock target) => Link(source,target,"Dependency",SysML_Line.SysML_LineTypeEnum.Dependency);
    public SysML_Line AddImport(SysML_PackageBlock source,SysML_PackageBlock target) => Link(source,target,"Import",SysML_Line.SysML_LineTypeEnum.Dependency);
    public SysML_Line AddNestedPackage(SysML_PackageBlock parent,SysML_PackageBlock child)
    {
        Check(parent,child);
        var visited=new HashSet<Guid>();
        bool Contains(SysML_Block block) => block==parent || visited.Add(block.Id)&&block.OwnedBlocks.Any(Contains);
        if(Contains(child))throw new ArgumentException("Package containment cannot form a cycle.");
        parent.AddMember(child);return Link(parent,child,"Containment",SysML_Line.SysML_LineTypeEnum.Containment);
    }
    void Check(SysML_PackageBlock source,SysML_PackageBlock target)
    {
        if(!Packages.Contains(source)||!Packages.Contains(target)||source==target)throw new ArgumentException("Choose two distinct packages in this diagram.");
    }
    SysML_Line Link(SysML_PackageBlock source,SysML_PackageBlock target,string kind,SysML_Line.SysML_LineTypeEnum lineType)
    {
        Check(source,target);var line=ConnectBlocks(lineType,source,target,kind);line.SetMetadata("RelationshipKind",kind);PackageRelationships.Add(line);return line;
    }
}
