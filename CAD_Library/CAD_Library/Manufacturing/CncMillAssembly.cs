#nullable enable
namespace CAD;

/// <summary>Typical cnc mill component definitions; geometry and dimensions are supplied by the design.</summary>
public class CncMillAssembly : CAD_Assembly
{
    public CncMillAssembly() => Name = "CNC Mill";
    public ManufacturingTool.ToolTypeEnum ToolType => ManufacturingTool.ToolTypeEnum.CncMill;

    public CAD_Component Base { get; set; } = new() { Name = "Base" };
    public CAD_Component Column { get; set; } = new() { Name = "Column" };
    public CAD_Component WorkTable { get; set; } = new() { Name = "Work Table" };
    public CAD_Component Spindle { get; set; } = new() { Name = "Spindle" };
    public CAD_Component SpindleMotor { get; set; } = new() { Name = "Spindle Motor" };
    public CAD_Component XAxisDrive { get; set; } = new() { Name = "XAxis Drive" };
    public CAD_Component YAxisDrive { get; set; } = new() { Name = "YAxis Drive" };
    public CAD_Component ZAxisDrive { get; set; } = new() { Name = "ZAxis Drive" };
    public CAD_Component ToolChanger { get; set; } = new() { Name = "Tool Changer" };
    public CAD_Component CoolantPump { get; set; } = new() { Name = "Coolant Pump" };
    public CAD_Component Controller { get; set; } = new() { Name = "Controller" };
    public CAD_Component SafetyEnclosure { get; set; } = new() { Name = "Safety Enclosure" };
}
