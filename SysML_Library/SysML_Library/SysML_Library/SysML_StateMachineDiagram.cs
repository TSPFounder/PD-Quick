namespace SysML;

public enum SysML_StateKind { State, Initial, Final, Choice, Junction, Fork, Join, ShallowHistory, DeepHistory, Terminate }

/// <summary>State vertices and transitions with trigger, guard and effect metadata.</summary>
public class SysML_StateMachineDiagram : SysML_Diagram
{
    public SysML_StateMachineDiagram() : this("State Machine") { }
    public SysML_StateMachineDiagram(string name) => Configure(name,DiagramTypeEnum.StateMachine);
    public SysML_StateMachineDiagram(string name,string itemId) : this(name) => ItemId=itemId;
    public string? ItemId { get; set; }
    public List<SysML_Block> States { get; } = new();
    public List<SysML_Line> Transitions { get; } = new();
    public SysML_Block AddState(string name) => AddState(name,SysML_StateKind.State);
    public SysML_Block AddState(string name,SysML_StateKind kind)
    {
        if(!Enum.IsDefined(kind))throw new ArgumentOutOfRangeException(nameof(kind));
        var state=new SysML_Block(SysML_Block.SysML_BlockTypeEnum.Node,name);
        state.SetExtendedProperty("StateKind",kind.ToString());States.Add(state);AddBlock(state);return state;
    }
    public SysML_Line AddTransition(SysML_Block source,SysML_Block target,string? trigger=null,string? guard=null,string? effect=null)
    {
        if(!States.Contains(source)||!States.Contains(target))throw new ArgumentException("Transition endpoints must belong to this state machine.");
        var line=ConnectBlocks(SysML_Line.SysML_LineTypeEnum.Path,source,target,trigger);
        line.SetMetadata("Trigger",trigger);line.SetMetadata("Guard",guard);line.SetMetadata("Effect",effect);
        Transitions.Add(line);return line;
    }
}
