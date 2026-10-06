extern alias SysMlObjects;
using S = SysMlObjects::SysML;
using PDQStudio.Services;

public sealed class SysMlAdditionalDiagramTests
{
    [Fact] public void Classes_have_correct_types_and_item_ids()
    {
        var diagrams=new S.SysML_Diagram[]{new S.SysML_PackageDiagram("P","1"),new S.SysML_ActivityDiagram("A","2"),new S.SysML_StateMachineDiagram("S","3"),new S.SysML_ParametricDiagram("P","4")};
        Assert.Equal(new[]{S.SysML_Diagram.DiagramTypeEnum.Package,S.SysML_Diagram.DiagramTypeEnum.Activity,S.SysML_Diagram.DiagramTypeEnum.StateMachine,S.SysML_Diagram.DiagramTypeEnum.Parametric},diagrams.Select(d=>d.DiagramType));
        foreach(var d in diagrams)Assert.Contains(d.GetType(),SysMlObjectSchema.DiagramTypes);
        Assert.Equal("4",((S.SysML_ParametricDiagram)diagrams[3]).ItemId);
    }
    [Fact] public void Package_containment_and_imports_are_registered_and_cycles_rejected()
    {
        var d=new S.SysML_PackageDiagram();var parent=d.AddPackage("Parent");var child=d.AddPackage("Child");
        d.AddNestedPackage(parent,child);Assert.Contains(child,parent.Members);Assert.Contains(parent,child.Owners);
        Assert.Throws<ArgumentException>(()=>d.AddNestedPackage(child,parent));
        var import=d.AddImport(child,parent);Assert.Contains(import,d.Lines);Assert.Contains(import,d.PackageRelationships);
    }
    [Fact] public void Activity_flows_and_state_transitions_keep_metadata_and_reject_foreign_endpoints()
    {
        var a=new S.SysML_ActivityDiagram();var start=a.AddNode("Start",S.SysML_ActivityNodeKind.Initial);var action=a.AddAction("Launch");
        var flow=a.AddControlFlow(start,action,"ready");Assert.Contains(flow,a.Lines);Assert.Equal("ready",flow.Metadata["Guard"]);
        var other=new S.SysML_ActivityDiagram().AddAction("Other");Assert.Throws<ArgumentException>(()=>a.AddObjectFlow(action,other));
        var s=new S.SysML_StateMachineDiagram();var idle=s.AddState("Idle");var flight=s.AddState("Flight");
        var transition=s.AddTransition(idle,flight,"launch","ready","start engine");
        Assert.Contains(transition,s.Transitions);Assert.Contains(transition,s.Lines);Assert.Equal("start engine",transition.Metadata["Effect"]);
        Assert.Throws<ArgumentException>(()=>s.AddTransition(idle,action));
    }
    [Fact] public void Parametric_bindings_use_real_ids_and_require_defined_parameters()
    {
        var p=new S.SysML_ParametricDiagram();var constraint=p.AddConstraint("Mass","m=a+b");var mass=p.AddValueProperty("Mass","Real","kg");
        Assert.Throws<ArgumentException>(()=>p.BindParameter(constraint,"m",mass));
        constraint.SetParameter("m",0);var binding=p.BindParameter(constraint,"m",mass);p.BindParameter(constraint,"m",mass);
        Assert.Single(p.ParameterBindings);Assert.Equal(mass.Id,binding.ValuePropertyId);Assert.Equal(constraint.Id,binding.ConstraintId);Assert.Contains(constraint,p.Blocks);
    }
}
