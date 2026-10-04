#nullable enable
namespace CAD;

/// <summary>Typical injection molding machine component definitions; geometry and dimensions are supplied by the design.</summary>
public class InjectionMoldingMachineAssembly : CAD_Assembly
{
    public InjectionMoldingMachineAssembly() => Name = "Injection Molding Machine";
    public ManufacturingTool.ToolTypeEnum ToolType => ManufacturingTool.ToolTypeEnum.InjectionMoldingMachine;

    public CAD_Component MachineBase { get; set; } = new() { Name = "Machine Base" };
    public CAD_Component Hopper { get; set; } = new() { Name = "Hopper" };
    public CAD_Component HeatedBarrel { get; set; } = new() { Name = "Heated Barrel" };
    public CAD_Component ReciprocatingScrew { get; set; } = new() { Name = "Reciprocating Screw" };
    public CAD_Component InjectionNozzle { get; set; } = new() { Name = "Injection Nozzle" };
    public CAD_Component FixedPlaten { get; set; } = new() { Name = "Fixed Platen" };
    public CAD_Component MovingPlaten { get; set; } = new() { Name = "Moving Platen" };
    public CAD_Component TieBars { get; set; } = new() { Name = "Tie Bars" };
    public CAD_Component ClampingUnit { get; set; } = new() { Name = "Clamping Unit" };
    public CAD_Component EjectorUnit { get; set; } = new() { Name = "Ejector Unit" };
    public CAD_Component Mold { get; set; } = new() { Name = "Mold" };
    public CAD_Component CoolingManifold { get; set; } = new() { Name = "Cooling Manifold" };
    public CAD_Component PowerUnit { get; set; } = new() { Name = "Power Unit" };
    public CAD_Component Controller { get; set; } = new() { Name = "Controller" };
}
