#nullable enable
namespace CAD;

/// <summary>Typical assembly fixture component definitions; geometry and dimensions are supplied by the design.</summary>
public class AssemblyFixtureAssembly : CAD_Assembly
{
    public AssemblyFixtureAssembly() => Name = "Assembly Fixture";
    public ManufacturingTool.ToolTypeEnum ToolType => ManufacturingTool.ToolTypeEnum.AssemblyFixture;

    public CAD_Component BasePlate { get; set; } = new() { Name = "Base Plate" };
    public CAD_Component SupportFrame { get; set; } = new() { Name = "Support Frame" };
    public CAD_Component LocatingPins { get; set; } = new() { Name = "Locating Pins" };
    public CAD_Component WorkSupports { get; set; } = new() { Name = "Work Supports" };
    public CAD_Component Clamps { get; set; } = new() { Name = "Clamps" };
    public CAD_Component AdjustableStops { get; set; } = new() { Name = "Adjustable Stops" };
    public CAD_Component MountingHardware { get; set; } = new() { Name = "Mounting Hardware" };
    public CAD_Component AlignmentGuides { get; set; } = new() { Name = "Alignment Guides" };
}
