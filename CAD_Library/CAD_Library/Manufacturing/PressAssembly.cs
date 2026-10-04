#nullable enable
namespace CAD;

/// <summary>Typical press component definitions; geometry and dimensions are supplied by the design.</summary>
public class PressAssembly : CAD_Assembly
{
    public PressAssembly() => Name = "Press";
    public ManufacturingTool.ToolTypeEnum ToolType => ManufacturingTool.ToolTypeEnum.Press;

    public CAD_Component Frame { get; set; } = new() { Name = "Frame" };
    public CAD_Component Bed { get; set; } = new() { Name = "Bed" };
    public CAD_Component BolsterPlate { get; set; } = new() { Name = "Bolster Plate" };
    public CAD_Component Ram { get; set; } = new() { Name = "Ram" };
    public CAD_Component Actuator { get; set; } = new() { Name = "Actuator" };
    public CAD_Component PowerUnit { get; set; } = new() { Name = "Power Unit" };
    public CAD_Component ToolHolder { get; set; } = new() { Name = "Tool Holder" };
    public CAD_Component WorkholdingFixture { get; set; } = new() { Name = "Workholding Fixture" };
    public CAD_Component ControlPanel { get; set; } = new() { Name = "Control Panel" };
    public CAD_Component SafetyGuard { get; set; } = new() { Name = "Safety Guard" };
}
