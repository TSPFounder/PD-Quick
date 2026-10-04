#nullable enable
namespace CAD;

/// <summary>Typical drill press component definitions; geometry and dimensions are supplied by the design.</summary>
public class DrillPressAssembly : CAD_Assembly
{
    public DrillPressAssembly() => Name = "Drill Press";
    public ManufacturingTool.ToolTypeEnum ToolType => ManufacturingTool.ToolTypeEnum.DrillPress;

    public CAD_Component Base { get; set; } = new() { Name = "Base" };
    public CAD_Component Column { get; set; } = new() { Name = "Column" };
    public CAD_Component WorkTable { get; set; } = new() { Name = "Work Table" };
    public CAD_Component Head { get; set; } = new() { Name = "Head" };
    public CAD_Component Spindle { get; set; } = new() { Name = "Spindle" };
    public CAD_Component Chuck { get; set; } = new() { Name = "Chuck" };
    public CAD_Component Quill { get; set; } = new() { Name = "Quill" };
    public CAD_Component FeedHandle { get; set; } = new() { Name = "Feed Handle" };
    public CAD_Component DriveMotor { get; set; } = new() { Name = "Drive Motor" };
    public CAD_Component BeltDrive { get; set; } = new() { Name = "Belt Drive" };
    public CAD_Component Guard { get; set; } = new() { Name = "Guard" };
}
