#nullable enable
namespace CAD;

/// <summary>Typical cnc lathe component definitions; geometry and dimensions are supplied by the design.</summary>
public class CncLatheAssembly : CAD_Assembly
{
    public CncLatheAssembly() => Name = "CNC Lathe";
    public ManufacturingTool.ToolTypeEnum ToolType => ManufacturingTool.ToolTypeEnum.CncLathe;

    public CAD_Component Bed { get; set; } = new() { Name = "Bed" };
    public CAD_Component Headstock { get; set; } = new() { Name = "Headstock" };
    public CAD_Component Spindle { get; set; } = new() { Name = "Spindle" };
    public CAD_Component Chuck { get; set; } = new() { Name = "Chuck" };
    public CAD_Component Tailstock { get; set; } = new() { Name = "Tailstock" };
    public CAD_Component ToolTurret { get; set; } = new() { Name = "Tool Turret" };
    public CAD_Component XAxisDrive { get; set; } = new() { Name = "XAxis Drive" };
    public CAD_Component ZAxisDrive { get; set; } = new() { Name = "ZAxis Drive" };
    public CAD_Component SpindleMotor { get; set; } = new() { Name = "Spindle Motor" };
    public CAD_Component CoolantPump { get; set; } = new() { Name = "Coolant Pump" };
    public CAD_Component ChipConveyor { get; set; } = new() { Name = "Chip Conveyor" };
    public CAD_Component Controller { get; set; } = new() { Name = "Controller" };
    public CAD_Component SafetyEnclosure { get; set; } = new() { Name = "Safety Enclosure" };
}
