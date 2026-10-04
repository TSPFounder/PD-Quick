#nullable enable
namespace CAD;

/// <summary>Typical soldering iron component definitions; geometry and dimensions are supplied by the design.</summary>
public class SolderingIronAssembly : CAD_Assembly
{
    public SolderingIronAssembly() => Name = "Soldering Iron";
    public ManufacturingTool.ToolTypeEnum ToolType => ManufacturingTool.ToolTypeEnum.SolderingIron;

    public CAD_Component Handle { get; set; } = new() { Name = "Handle" };
    public CAD_Component Grip { get; set; } = new() { Name = "Grip" };
    public CAD_Component Heater { get; set; } = new() { Name = "Heater" };
    public CAD_Component SolderingTip { get; set; } = new() { Name = "Soldering Tip" };
    public CAD_Component TipRetainer { get; set; } = new() { Name = "Tip Retainer" };
    public CAD_Component TemperatureSensor { get; set; } = new() { Name = "Temperature Sensor" };
    public CAD_Component PowerCable { get; set; } = new() { Name = "Power Cable" };
    public CAD_Component PowerSupply { get; set; } = new() { Name = "Power Supply" };
    public CAD_Component TemperatureController { get; set; } = new() { Name = "Temperature Controller" };
    public CAD_Component Stand { get; set; } = new() { Name = "Stand" };
    public CAD_Component TipCleaner { get; set; } = new() { Name = "Tip Cleaner" };
}
