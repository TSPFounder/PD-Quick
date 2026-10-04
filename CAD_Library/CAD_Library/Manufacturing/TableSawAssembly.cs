#nullable enable
namespace CAD;

/// <summary>Typical table saw component definitions; geometry and dimensions are supplied by the design.</summary>
public class TableSawAssembly : CAD_Assembly
{
    public TableSawAssembly() => Name = "Table Saw";
    public ManufacturingTool.ToolTypeEnum ToolType => ManufacturingTool.ToolTypeEnum.TableSaw;

    public CAD_Component BaseCabinet { get; set; } = new() { Name = "Base Cabinet" };
    public CAD_Component TableTop { get; set; } = new() { Name = "Table Top" };
    public CAD_Component SawBlade { get; set; } = new() { Name = "Saw Blade" };
    public CAD_Component Arbor { get; set; } = new() { Name = "Arbor" };
    public CAD_Component DriveMotor { get; set; } = new() { Name = "Drive Motor" };
    public CAD_Component RipFence { get; set; } = new() { Name = "Rip Fence" };
    public CAD_Component MiterGauge { get; set; } = new() { Name = "Miter Gauge" };
    public CAD_Component BladeGuard { get; set; } = new() { Name = "Blade Guard" };
    public CAD_Component RivingKnife { get; set; } = new() { Name = "Riving Knife" };
    public CAD_Component BladeElevationMechanism { get; set; } = new() { Name = "Blade Elevation Mechanism" };
    public CAD_Component BladeTiltMechanism { get; set; } = new() { Name = "Blade Tilt Mechanism" };
    public CAD_Component DustCollectionPort { get; set; } = new() { Name = "Dust Collection Port" };
    public CAD_Component ControlSwitch { get; set; } = new() { Name = "Control Switch" };
}
