#nullable enable
namespace CAD;

/// <summary>Typical brake press component definitions; geometry and dimensions are supplied by the design.</summary>
public class BrakePressAssembly : CAD_Assembly
{
    public BrakePressAssembly() => Name = "Brake Press";
    public ManufacturingTool.ToolTypeEnum ToolType => ManufacturingTool.ToolTypeEnum.BrakePress;

    public CAD_Component Frame { get; set; } = new() { Name = "Frame" };
    public CAD_Component Bed { get; set; } = new() { Name = "Bed" };
    public CAD_Component Ram { get; set; } = new() { Name = "Ram" };
    public CAD_Component Punch { get; set; } = new() { Name = "Punch" };
    public CAD_Component Die { get; set; } = new() { Name = "Die" };
    public CAD_Component BackGauge { get; set; } = new() { Name = "Back Gauge" };
    public CAD_Component Actuator { get; set; } = new() { Name = "Actuator" };
    public CAD_Component PowerUnit { get; set; } = new() { Name = "Power Unit" };
    public CAD_Component WorkSupports { get; set; } = new() { Name = "Work Supports" };
    public CAD_Component PositionEncoder { get; set; } = new() { Name = "Position Encoder" };
    public CAD_Component ControlPanel { get; set; } = new() { Name = "Control Panel" };
    public CAD_Component SafetyGuard { get; set; } = new() { Name = "Safety Guard" };
}
