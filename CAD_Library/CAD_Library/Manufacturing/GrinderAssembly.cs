#nullable enable
namespace CAD;

/// <summary>Typical grinder component definitions; geometry and dimensions are supplied by the design.</summary>
public class GrinderAssembly : CAD_Assembly
{
    public GrinderAssembly() => Name = "Grinder";
    public ManufacturingTool.ToolTypeEnum ToolType => ManufacturingTool.ToolTypeEnum.Grinder;

    public CAD_Component Base { get; set; } = new() { Name = "Base" };
    public CAD_Component DriveMotor { get; set; } = new() { Name = "Drive Motor" };
    public CAD_Component Spindle { get; set; } = new() { Name = "Spindle" };
    public CAD_Component GrindingWheel { get; set; } = new() { Name = "Grinding Wheel" };
    public CAD_Component WheelGuard { get; set; } = new() { Name = "Wheel Guard" };
    public CAD_Component ToolRest { get; set; } = new() { Name = "Tool Rest" };
    public CAD_Component EyeShield { get; set; } = new() { Name = "Eye Shield" };
    public CAD_Component DustCollectionPort { get; set; } = new() { Name = "Dust Collection Port" };
    public CAD_Component ControlSwitch { get; set; } = new() { Name = "Control Switch" };
}
