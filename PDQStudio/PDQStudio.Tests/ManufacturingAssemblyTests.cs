using CAD;
using PDQStudio.Services;
namespace PDQStudio.Tests;
public sealed class ManufacturingAssemblyTests
{
    public static IEnumerable<object[]> Types => new Type[] { typeof(OtherAssembly), typeof(ThreeDPrinterAssembly), typeof(CncMillAssembly), typeof(LatheAssembly), typeof(LaserCutterAssembly), typeof(WaterjetCutterAssembly), typeof(DrillPressAssembly), typeof(SawAssembly), typeof(GrinderAssembly), typeof(WelderAssembly), typeof(PressAssembly), typeof(InjectionMoldingMachineAssembly), typeof(FurnaceAssembly), typeof(HandToolAssembly), typeof(AssemblyFixtureAssembly), typeof(CncRouterAssembly), typeof(TableSawAssembly), typeof(CncLatheAssembly), typeof(CncLaserCutterAssembly), typeof(BandSawAssembly), typeof(SanderAssembly), typeof(BrakePressAssembly), typeof(FoundryAssembly), typeof(OvenAutoclaveAssembly), typeof(PcbMakerAssembly), typeof(SolderingIronAssembly), typeof(ThreeDScannerAssembly), typeof(IrThermometerAssembly), typeof(TensileTesterAssembly) }.Select((t,i)=>new object[] {t,i});
    [Theory]
    [MemberData(nameof(Types))]
    public void AssembliesHaveIndependentNamedComponentsAndRoundTrip(Type type, int enumValue)
    {
        var first = (CAD_Assembly)Activator.CreateInstance(type)!;
        var second = (CAD_Assembly)Activator.CreateInstance(type)!;
        Assert.Equal(enumValue, (int)(ManufacturingTool.ToolTypeEnum)type.GetProperty("ToolType")!.GetValue(first)!);
        var parts = type.GetProperties().Where(p=>p.DeclaringType==type && p.PropertyType==typeof(CAD_Component)).ToArray();
        Assert.NotEmpty(parts);
        foreach (var property in parts)
        {
            var part = Assert.IsType<CAD_Component>(property.GetValue(first));
            Assert.False(string.IsNullOrWhiteSpace(part.Name));
            Assert.NotSame(part, property.GetValue(second));
        }
        var edited = (CAD_Component)parts[0].GetValue(first)!;
        edited.PartNumber = "PART-001";
        edited.Description = "Custom component";
        var restored = ObjectPropertyColumns.DeserializeObject(ObjectPropertyColumns.SerializeObject(first),type);
        var restoredPart = (CAD_Component)parts[0].GetValue(restored)!;
        Assert.Equal("PART-001", restoredPart.PartNumber);
        Assert.Equal("Custom component", restoredPart.Description);
    }
}
