#nullable enable
namespace CAD;

/// <summary>Typical ir thermometer component definitions; geometry and dimensions are supplied by the design.</summary>
public class IrThermometerAssembly : CAD_Assembly
{
    public IrThermometerAssembly() => Name = "IR Thermometer";
    public ManufacturingTool.ToolTypeEnum ToolType => ManufacturingTool.ToolTypeEnum.IrThermometer;

    public CAD_Component Housing { get; set; } = new() { Name = "Housing" };
    public CAD_Component InfraredLens { get; set; } = new() { Name = "Infrared Lens" };
    public CAD_Component InfraredDetector { get; set; } = new() { Name = "Infrared Detector" };
    public CAD_Component SignalConditioningBoard { get; set; } = new() { Name = "Signal Conditioning Board" };
    public CAD_Component Processor { get; set; } = new() { Name = "Processor" };
    public CAD_Component Display { get; set; } = new() { Name = "Display" };
    public CAD_Component Trigger { get; set; } = new() { Name = "Trigger" };
    public CAD_Component Battery { get; set; } = new() { Name = "Battery" };
    public CAD_Component BatteryCover { get; set; } = new() { Name = "Battery Cover" };
    public CAD_Component AimingLaser { get; set; } = new() { Name = "Aiming Laser" };
}
