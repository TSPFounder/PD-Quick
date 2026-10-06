namespace SysML;

public enum SysML_ActivityNodeKind { Action, Initial, ActivityFinal, FlowFinal, Decision, Merge, Fork, Join, Object }

/// <summary>Activity nodes with control and object flows; not an execution engine.</summary>
public class SysML_ActivityDiagram : SysML_Diagram
{
    public SysML_ActivityDiagram() : this("Activity") { }
    public SysML_ActivityDiagram(string name) => Configure(name,DiagramTypeEnum.Activity);
    public SysML_ActivityDiagram(string name,string itemId) : this(name) => ItemId=itemId;
    public string? ItemId { get; set; }
    public List<SysML_Block> ActivityNodes { get; } = new();
    public List<SysML_Line> ControlFlows { get; } = new();
    public List<SysML_Line> ObjectFlows { get; } = new();
    public SysML_Block AddAction(string name) => AddNode(name,SysML_ActivityNodeKind.Action);
    public SysML_Block AddNode(string name,SysML_ActivityNodeKind kind)
    {
        if(!Enum.IsDefined(kind))throw new ArgumentOutOfRangeException(nameof(kind));
        var node=new SysML_Block(kind==SysML_ActivityNodeKind.Action?SysML_Block.SysML_BlockTypeEnum.Action:SysML_Block.SysML_BlockTypeEnum.Node,name);
        node.SetExtendedProperty("ActivityNodeKind",kind.ToString());ActivityNodes.Add(node);AddBlock(node);return node;
    }
    public SysML_Line AddControlFlow(SysML_Block source,SysML_Block target,string? guard=null) => Flow(source,target,guard,false);
    public SysML_Line AddObjectFlow(SysML_Block source,SysML_Block target,string? itemType=null) => Flow(source,target,itemType,true);
    SysML_Line Flow(SysML_Block source,SysML_Block target,string? text,bool objectFlow)
    {
        if(!ActivityNodes.Contains(source)||!ActivityNodes.Contains(target))throw new ArgumentException("Flow endpoints must belong to this activity diagram.");
        var line=ConnectBlocks(SysML_Line.SysML_LineTypeEnum.Path,source,target,text);
        line.SetMetadata("FlowKind",objectFlow?"Object":"Control");
        line.SetMetadata(objectFlow?"ItemType":"Guard",text);
        (objectFlow?ObjectFlows:ControlFlows).Add(line);return line;
    }
}
