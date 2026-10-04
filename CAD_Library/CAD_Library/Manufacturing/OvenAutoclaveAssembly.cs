#nullable enable
namespace CAD;

/// <summary>Typical oven/autoclave component definitions; geometry and dimensions are supplied by the design.</summary>
public class OvenAutoclaveAssembly : CAD_Assembly
{
    public OvenAutoclaveAssembly() => Name = "Oven/Autoclave";
    public ManufacturingTool.ToolTypeEnum ToolType => ManufacturingTool.ToolTypeEnum.OvenAutoclave;

    public CAD_Component Chamber { get; set; } = new() { Name = "Chamber" };
    public CAD_Component Door { get; set; } = new() { Name = "Door" };
    public CAD_Component DoorSeal { get; set; } = new() { Name = "Door Seal" };
    public CAD_Component DoorLock { get; set; } = new() { Name = "Door Lock" };
    public CAD_Component Insulation { get; set; } = new() { Name = "Insulation" };
    public CAD_Component HeatingElement { get; set; } = new() { Name = "Heating Element" };
    public CAD_Component CirculationFan { get; set; } = new() { Name = "Circulation Fan" };
    public CAD_Component WorkRack { get; set; } = new() { Name = "Work Rack" };
    public CAD_Component TemperatureSensor { get; set; } = new() { Name = "Temperature Sensor" };
    public CAD_Component PressureSensor { get; set; } = new() { Name = "Pressure Sensor" };
    public CAD_Component PressureReliefValve { get; set; } = new() { Name = "Pressure Relief Valve" };
    public CAD_Component VacuumConnection { get; set; } = new() { Name = "Vacuum Connection" };
    public CAD_Component PressureConnection { get; set; } = new() { Name = "Pressure Connection" };
    public CAD_Component Controller { get; set; } = new() { Name = "Controller" };
}
