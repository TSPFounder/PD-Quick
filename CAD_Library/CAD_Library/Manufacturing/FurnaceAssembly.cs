#nullable enable
namespace CAD;

/// <summary>Typical furnace component definitions; geometry and dimensions are supplied by the design.</summary>
public class FurnaceAssembly : CAD_Assembly
{
    public FurnaceAssembly() => Name = "Furnace";
    public ManufacturingTool.ToolTypeEnum ToolType => ManufacturingTool.ToolTypeEnum.Furnace;

    public CAD_Component OuterShell { get; set; } = new() { Name = "Outer Shell" };
    public CAD_Component RefractoryLining { get; set; } = new() { Name = "Refractory Lining" };
    public CAD_Component HeatingChamber { get; set; } = new() { Name = "Heating Chamber" };
    public CAD_Component HeatingElement { get; set; } = new() { Name = "Heating Element" };
    public CAD_Component Door { get; set; } = new() { Name = "Door" };
    public CAD_Component DoorSeal { get; set; } = new() { Name = "Door Seal" };
    public CAD_Component WorkSupport { get; set; } = new() { Name = "Work Support" };
    public CAD_Component Thermocouple { get; set; } = new() { Name = "Thermocouple" };
    public CAD_Component TemperatureController { get; set; } = new() { Name = "Temperature Controller" };
    public CAD_Component ExhaustVent { get; set; } = new() { Name = "Exhaust Vent" };
    public CAD_Component PowerConnection { get; set; } = new() { Name = "Power Connection" };
}
