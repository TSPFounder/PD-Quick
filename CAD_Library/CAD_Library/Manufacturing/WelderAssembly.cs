#nullable enable
namespace CAD;

/// <summary>Typical welder component definitions; geometry and dimensions are supplied by the design.</summary>
public class WelderAssembly : CAD_Assembly
{
    public WelderAssembly() => Name = "Welder";
    public ManufacturingTool.ToolTypeEnum ToolType => ManufacturingTool.ToolTypeEnum.Welder;

    public CAD_Component PowerSource { get; set; } = new() { Name = "Power Source" };
    public CAD_Component WeldingTorch { get; set; } = new() { Name = "Welding Torch" };
    public CAD_Component ElectrodeHolder { get; set; } = new() { Name = "Electrode Holder" };
    public CAD_Component WorkClamp { get; set; } = new() { Name = "Work Clamp" };
    public CAD_Component WeldingLeads { get; set; } = new() { Name = "Welding Leads" };
    public CAD_Component WireFeeder { get; set; } = new() { Name = "Wire Feeder" };
    public CAD_Component ShieldingGasRegulator { get; set; } = new() { Name = "Shielding Gas Regulator" };
    public CAD_Component CoolingUnit { get; set; } = new() { Name = "Cooling Unit" };
    public CAD_Component ControlPanel { get; set; } = new() { Name = "Control Panel" };
    public CAD_Component Chassis { get; set; } = new() { Name = "Chassis" };
}
