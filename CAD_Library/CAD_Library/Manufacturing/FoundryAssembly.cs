#nullable enable
namespace CAD;

/// <summary>Typical foundry equipment set component definitions; geometry and dimensions are supplied by the design.</summary>
public class FoundryAssembly : CAD_Assembly
{
    public FoundryAssembly() => Name = "Foundry";
    public ManufacturingTool.ToolTypeEnum ToolType => ManufacturingTool.ToolTypeEnum.Foundry;

    public CAD_Component MeltingFurnace { get; set; } = new() { Name = "Melting Furnace" };
    public CAD_Component Crucible { get; set; } = new() { Name = "Crucible" };
    public CAD_Component FurnaceLining { get; set; } = new() { Name = "Furnace Lining" };
    public CAD_Component HeatingUnit { get; set; } = new() { Name = "Heating Unit" };
    public CAD_Component PouringLadle { get; set; } = new() { Name = "Pouring Ladle" };
    public CAD_Component MoldFlask { get; set; } = new() { Name = "Mold Flask" };
    public CAD_Component Mold { get; set; } = new() { Name = "Mold" };
    public CAD_Component Core { get; set; } = new() { Name = "Core" };
    public CAD_Component SandMixer { get; set; } = new() { Name = "Sand Mixer" };
    public CAD_Component ShakeoutTable { get; set; } = new() { Name = "Shakeout Table" };
    public CAD_Component ExhaustSystem { get; set; } = new() { Name = "Exhaust System" };
    public CAD_Component ControlPanel { get; set; } = new() { Name = "Control Panel" };
}
