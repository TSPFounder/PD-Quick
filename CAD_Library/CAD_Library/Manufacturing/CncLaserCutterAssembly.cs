#nullable enable
namespace CAD;

/// <summary>Typical cnc laser cutter component definitions; geometry and dimensions are supplied by the design.</summary>
public class CncLaserCutterAssembly : CAD_Assembly
{
    public CncLaserCutterAssembly() => Name = "CNC Laser Cutter";
    public ManufacturingTool.ToolTypeEnum ToolType => ManufacturingTool.ToolTypeEnum.CncLaserCutter;

    public CAD_Component Frame { get; set; } = new() { Name = "Frame" };
    public CAD_Component LaserSource { get; set; } = new() { Name = "Laser Source" };
    public CAD_Component OpticalAssembly { get; set; } = new() { Name = "Optical Assembly" };
    public CAD_Component CuttingHead { get; set; } = new() { Name = "Cutting Head" };
    public CAD_Component WorkTable { get; set; } = new() { Name = "Work Table" };
    public CAD_Component Gantry { get; set; } = new() { Name = "Gantry" };
    public CAD_Component XAxisDrive { get; set; } = new() { Name = "XAxis Drive" };
    public CAD_Component YAxisDrive { get; set; } = new() { Name = "YAxis Drive" };
    public CAD_Component ZAxisDrive { get; set; } = new() { Name = "ZAxis Drive" };
    public CAD_Component AssistGasSystem { get; set; } = new() { Name = "Assist Gas System" };
    public CAD_Component CoolingUnit { get; set; } = new() { Name = "Cooling Unit" };
    public CAD_Component ExhaustSystem { get; set; } = new() { Name = "Exhaust System" };
    public CAD_Component Controller { get; set; } = new() { Name = "Controller" };
    public CAD_Component SafetyEnclosure { get; set; } = new() { Name = "Safety Enclosure" };
}
