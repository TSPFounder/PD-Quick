using CAD;
using PDQStudio.Services;
using Newtonsoft.Json.Linq;
namespace PDQStudio.Tests;
public sealed class ManufacturingToolStoreTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "tool-store-" + Guid.NewGuid());
    private ManufacturingToolStore Store => new(Path.Combine(folder, "test.db"));
    [Fact]
    public void SavesAllPropertiesAndUpdatesJsonWithoutDuplicates()
    {
        var tool = new ManufacturingTool { Name="Printer", Description="FDM", ToolType=ManufacturingTool.ToolTypeEnum.ThreeDPrinter,
            Manufacturer="Vendor", Model="Model A", SerialNumber="123", Location="Lab", Notes="Test" };
        var path=Store.Save("project-a", tool);
        var saved=Assert.Single(Store.Load("project-a"));
        Assert.Equal(JObject.FromObject(tool).ToString(), JObject.FromObject(saved).ToString());
        saved.Location="Shop";
        Store.Save("project-a", saved);
        Assert.Equal("Shop", Assert.Single(Store.Load("project-a")).Location);
        var json=JObject.Parse(File.ReadAllText(path));
        Assert.Equal("project-a", (string?)json["ProjectId"]);
        Assert.Equal("Shop", (string?)json["Tool"]!["Location"]);
        Assert.Empty(Store.Load("project-b"));
        Store.Save("project-b", tool);
        Assert.NotEqual(path, Store.GetJsonPath("project-b", tool.Id));
        Assert.Equal("Shop", Assert.Single(Store.Load("project-a")).Location);
    }
    [Fact]
    public void FileFailureRollsBackAndInvalidInputIsRejected()
    {
        var store=Store; store.Initialize(); store.Initialize();
        var tool=new ManufacturingTool { Name="Mill" };
        Directory.CreateDirectory(store.GetJsonPath("a",tool.Id));
        Assert.ThrowsAny<IOException>(()=>store.Save("a",tool));
        Assert.Empty(store.Load("a"));
        Assert.Throws<ArgumentException>(()=>store.Save("a",new ManufacturingTool()));
        Assert.Throws<ArgumentException>(()=>store.Save("a",new ManufacturingTool {Name="Invalid",ToolType=(ManufacturingTool.ToolTypeEnum)999}));
    }
    public void Dispose() { if(Directory.Exists(folder)) Directory.Delete(folder,true); }
}
