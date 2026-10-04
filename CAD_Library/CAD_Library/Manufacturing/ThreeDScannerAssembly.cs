#nullable enable
namespace CAD;

/// <summary>Typical 3d scanner component definitions; geometry and dimensions are supplied by the design.</summary>
public class ThreeDScannerAssembly : CAD_Assembly
{
    public ThreeDScannerAssembly() => Name = "3D Scanner";
    public ManufacturingTool.ToolTypeEnum ToolType => ManufacturingTool.ToolTypeEnum.ThreeDScanner;

    public CAD_Component Housing { get; set; } = new() { Name = "Housing" };
    public CAD_Component LightProjector { get; set; } = new() { Name = "Light Projector" };
    public CAD_Component Camera { get; set; } = new() { Name = "Camera" };
    public CAD_Component Lens { get; set; } = new() { Name = "Lens" };
    public CAD_Component MountingBracket { get; set; } = new() { Name = "Mounting Bracket" };
    public CAD_Component CalibrationTarget { get; set; } = new() { Name = "Calibration Target" };
    public CAD_Component Turntable { get; set; } = new() { Name = "Turntable" };
    public CAD_Component ProcessingBoard { get; set; } = new() { Name = "Processing Board" };
    public CAD_Component PowerSupply { get; set; } = new() { Name = "Power Supply" };
    public CAD_Component DataInterface { get; set; } = new() { Name = "Data Interface" };
}
