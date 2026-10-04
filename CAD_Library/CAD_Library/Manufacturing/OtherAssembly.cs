#nullable enable
namespace CAD;

/// <summary>Typical other tool component definitions; geometry and dimensions are supplied by the design.</summary>
public class OtherAssembly : CAD_Assembly
{
    public OtherAssembly() => Name = "Other Tool";
    public ManufacturingTool.ToolTypeEnum ToolType => ManufacturingTool.ToolTypeEnum.Other;

    public CAD_Component Frame { get; set; } = new() { Name = "Frame" };
    public CAD_Component PowerSupply { get; set; } = new() { Name = "Power Supply" };
    public CAD_Component ControlPanel { get; set; } = new() { Name = "Control Panel" };
    public CAD_Component WorkholdingFixture { get; set; } = new() { Name = "Workholding Fixture" };
}
