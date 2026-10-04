#nullable enable
using System;

namespace CAD;

/// <summary>Physical equipment used to fabricate or assemble a component.</summary>
public class ManufacturingTool
{
    public enum ToolTypeEnum
    {
        Other = 0,
        ThreeDPrinter = 1,
        CncMill = 2,
        Lathe = 3,
        LaserCutter = 4,
        WaterjetCutter = 5,
        DrillPress = 6,
        Saw = 7,
        Grinder = 8,
        Welder = 9,
        Press = 10,
        InjectionMoldingMachine = 11,
        Furnace = 12,
        HandTool = 13,
        AssemblyFixture = 14,
        CncRouter = 15,
        TableSaw = 16,
        CncLathe = 17,
        CncLaserCutter = 18,
        BandSaw = 19,
        Sander = 20,
        BrakePress = 21,
        Foundry = 22,
        OvenAutoclave = 23,
        PcbMaker = 24,
        SolderingIron = 25,
        ThreeDScanner = 26,
        IrThermometer = 27,
        TensileTester = 28
    }

    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public ToolTypeEnum ToolType { get; set; } = ToolTypeEnum.Other;
    public string Manufacturer { get; set; } = "";
    public string Model { get; set; } = "";
    public string SerialNumber { get; set; } = "";
    public string Location { get; set; } = "";
    public string Notes { get; set; } = "";
}
