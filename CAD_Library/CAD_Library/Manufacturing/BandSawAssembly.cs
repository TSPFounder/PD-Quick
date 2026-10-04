#nullable enable
namespace CAD;

/// <summary>Typical band saw component definitions; geometry and dimensions are supplied by the design.</summary>
public class BandSawAssembly : CAD_Assembly
{
    public BandSawAssembly() => Name = "Band Saw";
    public ManufacturingTool.ToolTypeEnum ToolType => ManufacturingTool.ToolTypeEnum.BandSaw;

    public CAD_Component Frame { get; set; } = new() { Name = "Frame" };
    public CAD_Component WorkTable { get; set; } = new() { Name = "Work Table" };
    public CAD_Component UpperWheel { get; set; } = new() { Name = "Upper Wheel" };
    public CAD_Component LowerWheel { get; set; } = new() { Name = "Lower Wheel" };
    public CAD_Component BandBlade { get; set; } = new() { Name = "Band Blade" };
    public CAD_Component DriveMotor { get; set; } = new() { Name = "Drive Motor" };
    public CAD_Component BladeTensioner { get; set; } = new() { Name = "Blade Tensioner" };
    public CAD_Component UpperBladeGuide { get; set; } = new() { Name = "Upper Blade Guide" };
    public CAD_Component LowerBladeGuide { get; set; } = new() { Name = "Lower Blade Guide" };
    public CAD_Component BladeGuard { get; set; } = new() { Name = "Blade Guard" };
    public CAD_Component Fence { get; set; } = new() { Name = "Fence" };
    public CAD_Component DustCollectionPort { get; set; } = new() { Name = "Dust Collection Port" };
    public CAD_Component ControlSwitch { get; set; } = new() { Name = "Control Switch" };
}
