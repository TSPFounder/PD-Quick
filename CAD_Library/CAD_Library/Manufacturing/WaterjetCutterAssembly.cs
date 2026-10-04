#nullable enable
namespace CAD;

/// <summary>Typical waterjet cutter component definitions; geometry and dimensions are supplied by the design.</summary>
public class WaterjetCutterAssembly : CAD_Assembly
{
    public WaterjetCutterAssembly() => Name = "Waterjet Cutter";
    public ManufacturingTool.ToolTypeEnum ToolType => ManufacturingTool.ToolTypeEnum.WaterjetCutter;

    public CAD_Component Frame { get; set; } = new() { Name = "Frame" };
    public CAD_Component CuttingTable { get; set; } = new() { Name = "Cutting Table" };
    public CAD_Component HighPressurePump { get; set; } = new() { Name = "High Pressure Pump" };
    public CAD_Component HighPressurePlumbing { get; set; } = new() { Name = "High Pressure Plumbing" };
    public CAD_Component CuttingHead { get; set; } = new() { Name = "Cutting Head" };
    public CAD_Component Nozzle { get; set; } = new() { Name = "Nozzle" };
    public CAD_Component AbrasiveHopper { get; set; } = new() { Name = "Abrasive Hopper" };
    public CAD_Component AbrasiveFeedSystem { get; set; } = new() { Name = "Abrasive Feed System" };
    public CAD_Component Gantry { get; set; } = new() { Name = "Gantry" };
    public CAD_Component CatchTank { get; set; } = new() { Name = "Catch Tank" };
    public CAD_Component Controller { get; set; } = new() { Name = "Controller" };
}
