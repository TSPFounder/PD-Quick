namespace SysML;

public sealed record SysML_ParameterBinding(Guid ConstraintId,string ParameterName,Guid ValuePropertyId);

/// <summary>Constraint properties, value properties, and equality bindings; no numeric solver.</summary>
public class SysML_ParametricDiagram : SysML_Diagram
{
    public SysML_ParametricDiagram() : this("Parametric") { }
    public SysML_ParametricDiagram(string name) => Configure(name,DiagramTypeEnum.Parametric);
    public SysML_ParametricDiagram(string name,string itemId) : this(name) => ItemId=itemId;
    public string? ItemId { get; set; }
    public List<SysML_ConstraintBlock> ConstraintProperties { get; } = new();
    // Distinct from the BDD's per-block ValueProperties dictionary.
    public List<SysML_ValueProperty> ParameterValues { get; } = new();
    public List<SysML_ParameterBinding> ParameterBindings { get; } = new();
    public SysML_ConstraintBlock AddConstraint(string name,string expression)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(expression);
        var constraint=new SysML_ConstraintBlock(name);constraint.AddExpression(expression);
        ConstraintProperties.Add(constraint);AddBlock(constraint);return constraint;
    }
    public SysML_ValueProperty AddValueProperty(string name,string type,string? unit=null,string? defaultValue=null)
    {
        var value=new SysML_ValueProperty(name,type,unit,defaultValue);ParameterValues.Add(value);return value;
    }
    public SysML_ParameterBinding BindParameter(SysML_ConstraintBlock constraint,string parameterName,SysML_ValueProperty value)
    {
        if(!ConstraintProperties.Contains(constraint)||!ParameterValues.Contains(value))throw new ArgumentException("Binding endpoints must belong to this parametric diagram.");
        if(!constraint.Parameters.ContainsKey(parameterName))throw new ArgumentException("Define the constraint parameter before binding it.",nameof(parameterName));
        var binding=new SysML_ParameterBinding(constraint.Id,parameterName,value.Id);
        if(!ParameterBindings.Contains(binding))ParameterBindings.Add(binding);return binding;
    }
}
