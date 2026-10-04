#nullable enable
namespace CAD;

/// <summary>Typical belt sander component definitions; geometry and dimensions are supplied by the design.</summary>
public class SanderAssembly : CAD_Assembly
{
    public SanderAssembly() => Name = "Sander";
    public ManufacturingTool.ToolTypeEnum ToolType => ManufacturingTool.ToolTypeEnum.Sander;

    public CAD_Component Frame { get; set; } = new() { Name = "Frame" };
    public CAD_Component DriveMotor { get; set; } = new() { Name = "Drive Motor" };
    public CAD_Component DriveRoller { get; set; } = new() { Name = "Drive Roller" };
    public CAD_Component IdlerRoller { get; set; } = new() { Name = "Idler Roller" };
    public CAD_Component AbrasiveBelt { get; set; } = new() { Name = "Abrasive Belt" };
    public CAD_Component BeltTensioner { get; set; } = new() { Name = "Belt Tensioner" };
    public CAD_Component BeltTrackingMechanism { get; set; } = new() { Name = "Belt Tracking Mechanism" };
    public CAD_Component Platen { get; set; } = new() { Name = "Platen" };
    public CAD_Component WorkTable { get; set; } = new() { Name = "Work Table" };
    public CAD_Component DustCollectionPort { get; set; } = new() { Name = "Dust Collection Port" };
    public CAD_Component Guard { get; set; } = new() { Name = "Guard" };
    public CAD_Component ControlSwitch { get; set; } = new() { Name = "Control Switch" };
}
