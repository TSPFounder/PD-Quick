using CAD;
using PDQStudio.Services;
using SE_Library;
namespace PDQStudio.Tests;
public sealed class ManufacturingToolTests
{
    [Theory]
    [InlineData("Part")]
    [InlineData("Assembly")]
    public void EquipmentSurvivesDatabaseAndJson(string kind)
    {
        var folder = Path.Combine(Path.GetTempPath(), "equipment-" + Guid.NewGuid());
        try
        {
            var type = FusionCadObjectStore.ObjectTypes[kind];
            var model = Activator.CreateInstance(type)!;
            type.GetProperty("Name")!.SetValue(model, "Bracket");
            var property = type.GetProperty("ManufacturingTools")!;
            var tools = (List<ManufacturingTool>)property.GetValue(model)!;
            var printer = new ManufacturingTool { Name = "Shop printer", ToolType = ManufacturingTool.ToolTypeEnum.ThreeDPrinter, Model = "Printer A", Location = "Workshop" };
            tools.Add(printer);
            var store = new FusionCadObjectStore(Path.Combine(folder, "test.db"));
            var project = new SavedFusionProject("project", "fusion", "Test", "", "hub", "now");
            var saved = store.Save(project, kind, model);
            var reopened = Assert.Single(store.Load(project));
            var restored = Assert.Single((List<ManufacturingTool>)property.GetValue(reopened.Model)!);
            Assert.Equal(printer.Id, restored.Id);
            Assert.Equal(ManufacturingTool.ToolTypeEnum.ThreeDPrinter, restored.ToolType);
            restored.Location = "Lab";
            store.Save(project, kind, reopened.Model, saved.Id);
            var jsonModel = ObjectPropertyColumns.DeserializeObject(File.ReadAllText(saved.JsonPath), type);
            Assert.Equal("Lab", Assert.Single((List<ManufacturingTool>)property.GetValue(jsonModel)!).Location);
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }
    [Fact]
    public void ComponentEquipmentListsAreIndependentAndSerializable()
    {
        var component = new CAD_Component();
        component.ManufacturingTools.Add(new ManufacturingTool { Name = "Mill" });
        Assert.Empty(new CAD_Component().ManufacturingTools);
        var physical = new PhysicalComponent("Bracket");
        physical.ManufacturingTools.Add(component.ManufacturingTools[0]);
        var restored = (PhysicalComponent)ObjectPropertyColumns.DeserializeObject(ObjectPropertyColumns.SerializeObject(physical), typeof(PhysicalComponent));
        Assert.Equal("Mill", Assert.Single(restored.ManufacturingTools).Name);
    }
}
