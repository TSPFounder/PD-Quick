#nullable enable
namespace CAD;

/// <summary>Typical saw component definitions; geometry and dimensions are supplied by the design.</summary>
public class SawAssembly : CAD_Assembly
{
    public SawAssembly() => Name = "Saw";
    public ManufacturingTool.ToolTypeEnum ToolType => ManufacturingTool.ToolTypeEnum.Saw;

    public CAD_Component Frame { get; set; } = new() { Name = "Frame" };
    public CAD_Component WorkTable { get; set; } = new() { Name = "Work Table" };
    public CAD_Component Blade { get; set; } = new() { Name = "Blade" };
    public CAD_Component BladeMount { get; set; } = new() { Name = "Blade Mount" };
    public CAD_Component DriveMotor { get; set; } = new() { Name = "Drive Motor" };
    public CAD_Component BladeGuard { get; set; } = new() { Name = "Blade Guard" };
    public CAD_Component WorkholdingFixture { get; set; } = new() { Name = "Workholding Fixture" };
    public CAD_Component FeedMechanism { get; set; } = new() { Name = "Feed Mechanism" };
    public CAD_Component DustCollectionPort { get; set; } = new() { Name = "Dust Collection Port" };
    public CAD_Component ControlSwitch { get; set; } = new() { Name = "Control Switch" };
}
