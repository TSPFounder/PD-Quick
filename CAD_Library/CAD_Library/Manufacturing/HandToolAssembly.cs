#nullable enable
namespace CAD;

/// <summary>Typical hand tool component definitions; geometry and dimensions are supplied by the design.</summary>
public class HandToolAssembly : CAD_Assembly
{
    public HandToolAssembly() => Name = "Hand Tool";
    public ManufacturingTool.ToolTypeEnum ToolType => ManufacturingTool.ToolTypeEnum.HandTool;

    public CAD_Component Handle { get; set; } = new() { Name = "Handle" };
    public CAD_Component Grip { get; set; } = new() { Name = "Grip" };
    public CAD_Component ToolBody { get; set; } = new() { Name = "Tool Body" };
    public CAD_Component WorkingHead { get; set; } = new() { Name = "Working Head" };
    public CAD_Component HeadAttachment { get; set; } = new() { Name = "Head Attachment" };
    public CAD_Component ProtectiveGuard { get; set; } = new() { Name = "Protective Guard" };
}
