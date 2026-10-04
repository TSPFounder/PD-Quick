#nullable enable
namespace CAD;

/// <summary>Typical cnc router component definitions; geometry and dimensions are supplied by the design.</summary>
public class CncRouterAssembly : CAD_Assembly
{
    public CncRouterAssembly() => Name = "CNC Router";
    public ManufacturingTool.ToolTypeEnum ToolType => ManufacturingTool.ToolTypeEnum.CncRouter;

    public CAD_Component MachineBed { get; set; } = new() { Name = "Machine Bed" };
    public CAD_Component Gantry { get; set; } = new() { Name = "Gantry" };
    public CAD_Component WorkTable { get; set; } = new() { Name = "Work Table" };
    public CAD_Component Spindle { get; set; } = new() { Name = "Spindle" };
    public CAD_Component SpindleMount { get; set; } = new() { Name = "Spindle Mount" };
    public CAD_Component XAxisDrive { get; set; } = new() { Name = "XAxis Drive" };
    public CAD_Component YAxisDrive { get; set; } = new() { Name = "YAxis Drive" };
    public CAD_Component ZAxisDrive { get; set; } = new() { Name = "ZAxis Drive" };
    public CAD_Component Controller { get; set; } = new() { Name = "Controller" };
    public CAD_Component LimitSwitches { get; set; } = new() { Name = "Limit Switches" };
    public CAD_Component DustShoe { get; set; } = new() { Name = "Dust Shoe" };
    public CAD_Component WorkholdingFixture { get; set; } = new() { Name = "Workholding Fixture" };
}
