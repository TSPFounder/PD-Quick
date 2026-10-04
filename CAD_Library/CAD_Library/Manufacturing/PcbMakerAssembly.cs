#nullable enable
namespace CAD;

/// <summary>Typical PCB milling machine component definitions; geometry and dimensions are supplied by the design.</summary>
public class PcbMakerAssembly : CAD_Assembly
{
    public PcbMakerAssembly() => Name = "PCB Maker";
    public ManufacturingTool.ToolTypeEnum ToolType => ManufacturingTool.ToolTypeEnum.PcbMaker;

    public CAD_Component Frame { get; set; } = new() { Name = "Frame" };
    public CAD_Component WorkTable { get; set; } = new() { Name = "Work Table" };
    public CAD_Component Spindle { get; set; } = new() { Name = "Spindle" };
    public CAD_Component MillingBit { get; set; } = new() { Name = "Milling Bit" };
    public CAD_Component XAxisDrive { get; set; } = new() { Name = "XAxis Drive" };
    public CAD_Component YAxisDrive { get; set; } = new() { Name = "YAxis Drive" };
    public CAD_Component ZAxisDrive { get; set; } = new() { Name = "ZAxis Drive" };
    public CAD_Component BoardFixture { get; set; } = new() { Name = "Board Fixture" };
    public CAD_Component ToolHeightProbe { get; set; } = new() { Name = "Tool Height Probe" };
    public CAD_Component DustExtractionPort { get; set; } = new() { Name = "Dust Extraction Port" };
    public CAD_Component Controller { get; set; } = new() { Name = "Controller" };
    public CAD_Component SafetyEnclosure { get; set; } = new() { Name = "Safety Enclosure" };
}
