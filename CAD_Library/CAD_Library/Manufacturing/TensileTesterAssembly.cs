#nullable enable
namespace CAD;

/// <summary>Typical tensile tester component definitions; geometry and dimensions are supplied by the design.</summary>
public class TensileTesterAssembly : CAD_Assembly
{
    public TensileTesterAssembly() => Name = "Tensile Tester";
    public ManufacturingTool.ToolTypeEnum ToolType => ManufacturingTool.ToolTypeEnum.TensileTester;

    public CAD_Component LoadFrame { get; set; } = new() { Name = "Load Frame" };
    public CAD_Component Base { get; set; } = new() { Name = "Base" };
    public CAD_Component FixedCrosshead { get; set; } = new() { Name = "Fixed Crosshead" };
    public CAD_Component MovingCrosshead { get; set; } = new() { Name = "Moving Crosshead" };
    public CAD_Component UpperGrip { get; set; } = new() { Name = "Upper Grip" };
    public CAD_Component LowerGrip { get; set; } = new() { Name = "Lower Grip" };
    public CAD_Component LoadCell { get; set; } = new() { Name = "Load Cell" };
    public CAD_Component Extensometer { get; set; } = new() { Name = "Extensometer" };
    public CAD_Component DriveMotor { get; set; } = new() { Name = "Drive Motor" };
    public CAD_Component LeadScrew { get; set; } = new() { Name = "Lead Screw" };
    public CAD_Component PositionEncoder { get; set; } = new() { Name = "Position Encoder" };
    public CAD_Component Controller { get; set; } = new() { Name = "Controller" };
    public CAD_Component SafetyEnclosure { get; set; } = new() { Name = "Safety Enclosure" };
}
