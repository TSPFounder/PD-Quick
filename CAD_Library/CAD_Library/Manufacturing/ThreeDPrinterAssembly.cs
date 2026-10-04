#nullable enable
namespace CAD;

/// <summary>Typical 3d printer component definitions; geometry and dimensions are supplied by the design.</summary>
public class ThreeDPrinterAssembly : CAD_Assembly
{
    public ThreeDPrinterAssembly() => Name = "3D Printer";
    public ManufacturingTool.ToolTypeEnum ToolType => ManufacturingTool.ToolTypeEnum.ThreeDPrinter;

    public CAD_Component Frame { get; set; } = new() { Name = "Frame" };
    public CAD_Component BuildPlate { get; set; } = new() { Name = "Build Plate" };
    public CAD_Component PrintHead { get; set; } = new() { Name = "Print Head" };
    public CAD_Component Extruder { get; set; } = new() { Name = "Extruder" };
    public CAD_Component FilamentSpoolHolder { get; set; } = new() { Name = "Filament Spool Holder" };
    public CAD_Component XAxisDrive { get; set; } = new() { Name = "XAxis Drive" };
    public CAD_Component YAxisDrive { get; set; } = new() { Name = "YAxis Drive" };
    public CAD_Component ZAxisDrive { get; set; } = new() { Name = "ZAxis Drive" };
    public CAD_Component Controller { get; set; } = new() { Name = "Controller" };
    public CAD_Component PowerSupply { get; set; } = new() { Name = "Power Supply" };
    public CAD_Component CoolingFan { get; set; } = new() { Name = "Cooling Fan" };
}
