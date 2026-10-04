#nullable enable
namespace CAD;

/// <summary>Typical lathe component definitions; geometry and dimensions are supplied by the design.</summary>
public class LatheAssembly : CAD_Assembly
{
    public LatheAssembly() => Name = "Lathe";
    public ManufacturingTool.ToolTypeEnum ToolType => ManufacturingTool.ToolTypeEnum.Lathe;

    public CAD_Component Bed { get; set; } = new() { Name = "Bed" };
    public CAD_Component Headstock { get; set; } = new() { Name = "Headstock" };
    public CAD_Component Spindle { get; set; } = new() { Name = "Spindle" };
    public CAD_Component Chuck { get; set; } = new() { Name = "Chuck" };
    public CAD_Component Tailstock { get; set; } = new() { Name = "Tailstock" };
    public CAD_Component Carriage { get; set; } = new() { Name = "Carriage" };
    public CAD_Component CrossSlide { get; set; } = new() { Name = "Cross Slide" };
    public CAD_Component ToolPost { get; set; } = new() { Name = "Tool Post" };
    public CAD_Component LeadScrew { get; set; } = new() { Name = "Lead Screw" };
    public CAD_Component DriveMotor { get; set; } = new() { Name = "Drive Motor" };
    public CAD_Component ControlPanel { get; set; } = new() { Name = "Control Panel" };
}
