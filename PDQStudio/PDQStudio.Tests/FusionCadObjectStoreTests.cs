using PDQStudio.Services;
using Newtonsoft.Json.Linq;
namespace PDQStudio.Tests;
public sealed class FusionCadObjectStoreTests : IDisposable
{
    private readonly string _dir=Path.Combine(Path.GetTempPath(),"fusion-object-tests-"+Guid.NewGuid());
    [Fact]
    public void SubassembliesPersistInTypedColumnsAndJsonAndCanBeRemoved()
    {
        var database=Path.Combine(_dir,"subassemblies.sqlite");
        var store=new FusionCadObjectStore(database);
        var project=new SavedFusionProject("p","fusion","UAV","","","now");
        var model=new CAD.CAD_Assembly {Name="UAV Assembly"};
        model.MyComponents.Add(new CAD.CAD_Component {Name="Existing component"});
        model.MySubassemblies.Add(new CAD.CAD_Assembly {Name="Airframe",IsSubAssembly=true});
        model.MySubassemblies.Add(new CAD.CAD_Assembly {Name="Propulsion",IsSubAssembly=true});
        var saved=store.Save(project,"Assembly",model,designId:"uav");
        var loaded=(CAD.CAD_Assembly)store.LoadForDesign(project,"uav")!.Model;
        Assert.Equal(new[]{"Airframe","Propulsion"},loaded.MySubassemblies.Select(s=>s.Name));
        Assert.Single(loaded.MyComponents);
        using(var db=new Microsoft.Data.Sqlite.SqliteConnection("Data Source="+database+";Pooling=False"))
        {
            db.Open();using var cmd=db.CreateCommand();cmd.CommandText="SELECT MySubassembliesJson FROM CAD_Assembly WHERE RecordId=$id";cmd.Parameters.AddWithValue("$id",saved.Id);Assert.Contains("Propulsion",(string)cmd.ExecuteScalar()!);
        }
        Assert.Contains("MySubassemblies",File.ReadAllText(saved.JsonPath));
        loaded.MySubassemblies.RemoveAt(0);loaded.MySubassemblies[0].Description="Edited child";store.Save(project,"Assembly",loaded,saved.Id,"uav");
        var reopened=(CAD.CAD_Assembly)store.LoadForDesign(project,"uav")!.Model;
        Assert.Equal("Propulsion",Assert.Single(reopened.MySubassemblies).Name);Assert.Equal("Edited child",reopened.MySubassemblies[0].Description);
    }
    [Fact]
    public void ParentAssignmentUpdatesBothAssembliesAndReparentingAndRemoval()
    {
        var store=new FusionCadObjectStore(Path.Combine(_dir,"parents.sqlite"));var project=new SavedFusionProject("p","fusion","UAV","","","now");
        var parent=new CAD.CAD_Assembly{Name="Empennage"};var parentRow=store.Save(project,"Assembly",parent,designId:"tail");
        var other=new CAD.CAD_Assembly{Name="Other"};var otherRow=store.Save(project,"Assembly",other,designId:"other");
        var child=new CAD.CAD_Assembly{Name="Left Horizontal Stabilizer",MyParentAssembly=parent};var childRow=store.Save(project,"Assembly",child,designId:"left");
        var tail=(CAD.CAD_Assembly)store.LoadForDesign(project,"tail")!.Model;
        Assert.Equal(childRow.Id,Assert.Single(tail.MySubassemblies).AssemblyId);Assert.Contains("Left Horizontal Stabilizer",File.ReadAllText(parentRow.JsonPath));
        child.MyParentAssembly=other;store.Save(project,"Assembly",child,childRow.Id,"left");
        Assert.Empty(((CAD.CAD_Assembly)store.LoadForDesign(project,"tail")!.Model).MySubassemblies);
        var newParent=(CAD.CAD_Assembly)store.LoadForDesign(project,"other")!.Model;Assert.Single(newParent.MySubassemblies);
        newParent.MySubassemblies.Clear();store.Save(project,"Assembly",newParent,otherRow.Id,"other");
        Assert.Null(((CAD.CAD_Assembly)store.LoadForDesign(project,"left")!.Model).MyParentAssembly);
    }
    [Fact]
    public void LegacyParentNamePopulatesSubassembliesAndGainsStableIdentityOnSave()
    {
        var path=Path.Combine(_dir,"legacy-parent.sqlite");var store=new FusionCadObjectStore(path);var project=new SavedFusionProject("p","fusion","UAV","","","now");
        var parentRow=store.Save(project,"Assembly",new CAD.CAD_Assembly{Name="Empennage"},designId:"tail");
        var childRow=store.Save(project,"Assembly",new CAD.CAD_Assembly{Name="Left Horizontal Stabilizer"},designId:"left");
        using(var db=new Microsoft.Data.Sqlite.SqliteConnection("Data Source="+path+";Pooling=False"))
        {
            db.Open();using var cmd=db.CreateCommand();cmd.CommandText="""UPDATE CAD_Assembly SET DataJson=json_set(DataJson,'$.MyParentAssembly',json('{"Name":"Empennage","Version":"0.1"}')) WHERE RecordId=$id""";cmd.Parameters.AddWithValue("$id",childRow.Id);cmd.ExecuteNonQuery();
        }
        var model=(CAD.CAD_Assembly)store.LoadForDesign(project,"tail")!.Model;Assert.Equal("Left Horizontal Stabilizer",Assert.Single(model.MySubassemblies).Name);
        store.Save(project,"Assembly",model,parentRow.Id,"tail");
        Assert.Equal(parentRow.Id,((CAD.CAD_Assembly)store.LoadForDesign(project,"left")!.Model).MyParentAssembly!.AssemblyId);
    }
    [Fact]
    public void ExistingManufacturingToolKeepsIdentityWhenSavedWithDesign()
    {
        var database=Path.Combine(_dir,"existing-tool.sqlite");var tools=new ManufacturingToolStore(database);
        var tool=new CAD.ManufacturingTool{Name="CNC Router",ToolType=CAD.ManufacturingTool.ToolTypeEnum.CncRouter,Manufacturer="Workshop",Model="TinyG"};
        tools.Save("p",tool);var selected=Assert.Single(tools.Load("p"));
        var assembly=new CAD.CAD_Assembly{Name="Empennage"};assembly.ManufacturingTools.Add(selected);
        var store=new FusionCadObjectStore(database);var project=new SavedFusionProject("p","fusion","UAV","","","now");var saved=store.Save(project,"Assembly",assembly,designId:"tail");
        var reopened=(CAD.CAD_Assembly)store.LoadForDesign(project,"tail")!.Model;var assigned=Assert.Single(reopened.ManufacturingTools);
        Assert.Equal(tool.Id,assigned.Id);Assert.Equal("CNC Router",assigned.Name);Assert.Equal(tool.ToolType,assigned.ToolType);
        Assert.Equal(tool.Id,Assert.Single(tools.Load("p")).Id);Assert.Empty(tools.Load("other-project"));
        Assert.Contains("CNC Router",File.ReadAllText(saved.JsonPath));
    }
    [Theory]
    [InlineData("Assembly")]
    [InlineData("Part")]
    public void InlineManufacturingToolIsReusableAndEditsUpdateTheSameRecord(string kind)
    {
        var database=Path.Combine(_dir,"inline-tool.sqlite");
        var store=new FusionCadObjectStore(database);var tools=new ManufacturingToolStore(database);
        var project=new SavedFusionProject("p","fusion","UAV","","","now");
        var model=Activator.CreateInstance(FusionCadObjectStore.ObjectTypes[kind])!;
        model.GetType().GetProperty("Name")!.SetValue(model,"Empennage");
        var list=(List<CAD.ManufacturingTool>)model.GetType().GetProperty("ManufacturingTools")!.GetValue(model)!;
        var tool=new CAD.ManufacturingTool{Name="CReality Laser Cutter",ToolType=CAD.ManufacturingTool.ToolTypeEnum.LaserCutter};
        list.Add(tool);
        var saved=store.Save(project,kind,model,designId:"tail");
        var reusable=Assert.Single(tools.Load("p"));
        Assert.Equal(tool.Id,reusable.Id);Assert.Equal(tool.Name,reusable.Name);
        Assert.Equal(tool.ToolType,reusable.ToolType);Assert.Empty(tools.Load("another-project"));
        Assert.Contains(tool.Name,File.ReadAllText(tools.GetJsonPath("p",tool.Id)));
        var reopened=store.LoadForDesign(project,"tail")!.Model;
        var assigned=Assert.Single((List<CAD.ManufacturingTool>)reopened.GetType().GetProperty("ManufacturingTools")!.GetValue(reopened)!);
        assigned.Name="Workshop Laser";assigned.Location="Garage";
        store.Save(project,kind,reopened,saved.Id,"tail");
        reusable=Assert.Single(tools.Load("p"));
        Assert.Equal(tool.Id,reusable.Id);Assert.Equal("Workshop Laser",reusable.Name);Assert.Equal("Garage",reusable.Location);
        Assert.Contains("Workshop Laser",File.ReadAllText(saved.JsonPath));
    }
    [Fact]
    public void FailedDesignExportRollsBackEquipmentTableAndJson()
    {
        var database=Path.Combine(_dir,"tool-rollback.sqlite");
        var store=new FusionCadObjectStore(database);var tools=new ManufacturingToolStore(database);
        var project=new SavedFusionProject("p","fusion","UAV","","","now");
        var model=new CAD.CAD_Assembly{Name="Tail"};
        var existing=new CAD.ManufacturingTool{Name="Original"};tools.Save("p",existing);
        var record=store.Save(project,"Assembly",model);
        var original=File.ReadAllText(tools.GetJsonPath("p",existing.Id));
        existing.Name="Edited";model.ManufacturingTools.Add(existing);
        var added=new CAD.ManufacturingTool{Name="New Laser"};model.ManufacturingTools.Add(added);
        File.Delete(record.JsonPath);Directory.CreateDirectory(record.JsonPath);
        var error=Record.Exception(()=>store.Save(project,"Assembly",model,record.Id));
        Assert.True(error is IOException or UnauthorizedAccessException);
        Assert.Equal("Original",Assert.Single(tools.Load("p")).Name);
        Assert.Equal(original,File.ReadAllText(tools.GetJsonPath("p",existing.Id)));
        Assert.False(File.Exists(tools.GetJsonPath("p",added.Id)));
        Assert.Empty(((CAD.CAD_Assembly)Assert.Single(store.Load(project)).Model).ManufacturingTools);
    }
    [Fact]
    public void UnnamedEquipmentCannotSilentlySaveAnIncompleteDesign()
    {
        var database=Path.Combine(_dir,"unnamed-tool.sqlite");var store=new FusionCadObjectStore(database);
        var model=new CAD.CAD_Assembly{Name="Tail"};model.ManufacturingTools.Add(new CAD.ManufacturingTool());
        var project=new SavedFusionProject("p","fusion","UAV","","","now");
        Assert.Contains("tool name",Assert.Throws<ArgumentException>(()=>store.Save(project,"Assembly",model)).Message);
        Assert.Empty(store.Load(project));Assert.Empty(new ManufacturingToolStore(database).Load("p"));
    }
    [Theory]
    [InlineData("Part")][InlineData("Assembly")][InlineData("Drawing")][InlineData("Hybrid")][InlineData("Electronics")][InlineData("Electronics Library")]
    public void SavesPropertiesReopensAndUpdatesWithoutDuplicates(string kind)
    {
        var store=new FusionCadObjectStore(Path.Combine(_dir,"db.sqlite"));
        var project=new SavedFusionProject("parent","fusion","Project","","Hub","now");
        var type=FusionCadObjectStore.ObjectTypes[kind];var model=Activator.CreateInstance(type)!;
        var name=type.GetProperty("Name")??type.GetProperty("Title")!;name.SetValue(model,"First");
        var record=store.Save(project,kind,model);
        Assert.Equal("First",(string?)JObject.Parse(File.ReadAllText(record.JsonPath))[name.Name]);
        var saved=Assert.Single(store.Load(project)); Assert.Equal(type,saved.Model.GetType());
        name.SetValue(saved.Model,"Changed");store.Save(project,kind,saved.Model,saved.Id);
        Assert.Equal("Changed",Assert.Single(store.Load(project)).Name);
        Assert.Empty(store.Load(project with { FusionId="other" }));
        Assert.Throws<InvalidOperationException>(()=>store.Save(project with { ProjectId="other" },kind,saved.Model,saved.Id));
    }
    [Fact]
    public void InitializeCreatesAllFiveTablesAndProjectIndexesWithoutObjects()
    {
        var path = Path.Combine(_dir, "db.sqlite");
        var store = new FusionCadObjectStore(path);
        store.Initialize();
        store.Initialize();
        using var db = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={path};Pooling=False");
        db.Open();
        foreach (var table in new[] { "CAD_Part", "CAD_Assembly", "CAD_Drawing", "CAD_Model", "CAD_Library" })
        {
            using var cmd = db.CreateCommand();
            cmd.CommandText = $"SELECT COUNT(*) FROM [{table}]";
            Assert.Equal(0L, cmd.ExecuteScalar());
            cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='index' AND name=$name";
            cmd.Parameters.AddWithValue("$name", $"IX_{table}_ProjectId_FusionProjectId");
            Assert.Equal(1L, cmd.ExecuteScalar());
            cmd.Parameters["$name"].Value=$"IX_{table}_ProjectId_DesignId";
            Assert.Equal(1L,cmd.ExecuteScalar());
        }
    }
    [Fact]
    public void AssociatesSavedCadObjectWithSelectedDesign()
    {
        var store=new FusionCadObjectStore(Path.Combine(_dir,"design.sqlite"));
        var project=new SavedFusionProject("project","fusion","Project","","Hub","now");
        var saved=store.Save(project,"Part",new CAD.CAD_Part { Name="Wing" },designId:"design-1");
        Assert.Equal("design-1",saved.DesignId);
        Assert.Equal(saved.Id,store.LoadForDesign(project,"design-1")?.Id);
        Assert.Null(store.LoadForDesign(project,"another-design"));
        var changed=store.Save(project,"Assembly",new CAD.CAD_Assembly { Name="Wing Assembly" },designId:"design-1");
        Assert.Equal(changed.Id,store.LoadForDesign(project,"design-1")?.Id);
        Assert.Null(store.Load(project).Single(x=>x.Id==saved.Id).DesignId);
        var local=project with { FusionId="local-design:design-2" };
        var localObject=store.Save(local,"Part",new CAD.CAD_Part { Name="Local" },designId:"design-2");
        var linked=project with { FusionId="real-fusion-project" };
        Assert.Equal(localObject.Id,store.LoadForDesign(linked,"design-2")?.Id);
        store.Save(linked,"Part",localObject.Model,localObject.Id,"design-2");
        Assert.Equal(localObject.Id,Assert.Single(store.Load(linked)).Id);
    }
    [Fact]
    public void LoadsAssembliesAcrossFusionProjectsForTheOwningProject()
    {
        var store=new FusionCadObjectStore(Path.Combine(_dir,"assemblies.sqlite"));
        var first=new SavedFusionProject("project","fusion-1","First","","Hub","now");
        var second=first with { FusionId="fusion-2",Name="Second" };
        store.Save(first,"Assembly",new CAD.CAD_Assembly { Name="Wing" },designId:"wing-design");
        store.Save(second,"Assembly",new CAD.CAD_Assembly { Name="Airframe" },designId:"airframe-design");
        store.Save(first,"Part",new CAD.CAD_Part { Name="Rib" },designId:"rib-design");
        store.Save(first with { ProjectId="other" },"Assembly",new CAD.CAD_Assembly { Name="Other" });

        var assemblies=store.LoadForProject("project","Assembly");

        Assert.Equal(new[] { "Airframe", "Wing" },assemblies.Select(x=>x.Name));
        Assert.All(assemblies,x=>Assert.IsType<CAD.CAD_Assembly>(x.Model));
    }
    public void Dispose() { if(Directory.Exists(_dir))Directory.Delete(_dir,true); }
}
