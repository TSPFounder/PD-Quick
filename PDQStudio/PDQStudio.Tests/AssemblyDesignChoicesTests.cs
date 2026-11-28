using CAD;
using Microsoft.Data.Sqlite;
using PDQStudio.Services;

namespace PDQStudio.Tests;
public sealed class AssemblyDesignChoicesTests : IDisposable
{
    private readonly string dir=Path.Combine(Path.GetTempPath(),"assembly-design-"+Guid.NewGuid().ToString("N"));
    public AssemblyDesignChoicesTests()=>Directory.CreateDirectory(dir);
    [Fact] public void UnsavedParentDesignCanBeSelectedAndSavedWithBidirectionalLink()
    {
        var database=Path.Combine(dir,"test.db");var designs=new DesignsStore(database);
        var parent=designs.Create("p",new CAD_Model{Name="First Stage Assembly",ModelType=CAD_Model.CAD_ModelTypeEnum.Assembly});
        var child=designs.Create("p",new CAD_Model{Name="First Stage Loaded Case Assembly",ModelType=CAD_Model.CAD_ModelTypeEnum.Assembly});
        var store=new FusionCadObjectStore(database);var project=new SavedFusionProject("p","local-design:"+child.Id,"First Stage","","","now");
        var choice=Assert.Single(store.AssemblyDesignChoices("p",child.Id));
        Assert.Equal(parent.Id,choice.DesignId);Assert.StartsWith("design:",((CAD_Assembly)choice.Model).AssemblyId);
        using(var db=new SqliteConnection("Data Source="+database+";Pooling=False")) {db.Open();using var c=db.CreateCommand();c.CommandText="SELECT count(*) FROM sqlite_master WHERE name='CAD_Assembly'";Assert.Equal(0L,c.ExecuteScalar());}
        var childModel=new CAD_Assembly{Name=child.Model.Name,MyParentAssembly=(CAD_Assembly)choice.Model};
        var childSaved=store.Save(project,"Assembly",childModel,designId:child.Id);
        var parentSaved=store.LoadForDesign(project,parent.Id)!;
        Assert.Equal(parentSaved.Id,((CAD_Assembly)store.LoadForDesign(project,child.Id)!.Model).MyParentAssembly!.AssemblyId);
        Assert.Contains(((CAD_Assembly)parentSaved.Model).MySubassemblies,s=>s.AssemblyId==childSaved.Id);
        Assert.True(File.Exists(parentSaved.JsonPath));Assert.True(File.Exists(childSaved.JsonPath));
        Assert.Equal(parentSaved.Id,((CAD_Assembly)Assert.Single(store.AssemblyDesignChoices("p",child.Id)).Model).AssemblyId);
    }
    [Fact] public void ComponentCanReferenceAnAssemblyDesignWithoutSavedCadObject()
    {
        var database=Path.Combine(dir,"part.db");var designs=new DesignsStore(database);
        var parent=designs.Create("p",new CAD_Model{Name="Parent",ModelType=CAD_Model.CAD_ModelTypeEnum.Assembly});
        var part=designs.Create("p",new CAD_Model{Name="Part",ModelType=CAD_Model.CAD_ModelTypeEnum.Component});
        var store=new FusionCadObjectStore(database);var project=new SavedFusionProject("p","fusion","P","","","now");
        var reference=(CAD_Assembly)Assert.Single(store.AssemblyDesignChoices("p",part.Id)).Model;
        store.Save(project,"Part",new CAD_Part{Name="Part",MyAssembly=reference},designId:part.Id);
        var savedParent=store.LoadForDesign(project,parent.Id)!;
        Assert.Equal(savedParent.Id,((CAD_Part)store.LoadForDesign(project,part.Id)!.Model).MyAssembly!.AssemblyId);
    }
    [Fact] public void FailedSaveRollsBackNewParentAndKeepsSelectionRetryable()
    {
        var database=Path.Combine(dir,"rollback.db");var designs=new DesignsStore(database);
        var parent=designs.Create("p",new CAD_Model{Name="Parent",ModelType=CAD_Model.CAD_ModelTypeEnum.Assembly});
        var child=designs.Create("p",new CAD_Model{Name="Child",ModelType=CAD_Model.CAD_ModelTypeEnum.Assembly});
        var store=new FusionCadObjectStore(database);var project=new SavedFusionProject("p","fusion","P","","","now");
        var reference=(CAD_Assembly)Assert.Single(store.AssemblyDesignChoices("p",child.Id)).Model;
        var model=new CAD_Assembly{Name="Child",MyParentAssembly=reference};model.MySubassemblies.Add(model);
        Assert.Throws<InvalidOperationException>(()=>store.Save(project,"Assembly",model,designId:child.Id));
        Assert.Equal("design:"+parent.Id,reference.AssemblyId);
        using var db=new SqliteConnection("Data Source="+database+";Pooling=False");db.Open();using var c=db.CreateCommand();
        c.CommandText="SELECT count(*) FROM CAD_Assembly";Assert.Equal(0L,c.ExecuteScalar());
        model.MySubassemblies.Clear();store.Save(project,"Assembly",model,designId:child.Id);
        Assert.NotNull(store.LoadForDesign(project,parent.Id));
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SubassemblyPickerIncludesProjectConfigurationItemsAndPersistsTheirIdentity(bool linkedAssembly)
    {
        var database = Path.Combine(dir, "configuration.db");
        var designs = new DesignsStore(database);
        var parentDesign = designs.Create("p", new CAD_Model { Name = "Parent", ModelType = CAD_Model.CAD_ModelTypeEnum.Assembly });
        var systems = new SystemsLibraryStore(database);
        var configuration = new SE_Library.SE_System
        {
            Name = "Configuration", Description = "Existing item",
            SystemType = SE_Library.SE_System.SystemTypeEnum.ConfigurationItem
        };
        systems.SaveNew(configuration, "p");
        systems.SaveNew(new SE_Library.SE_System { Name = "Other role" }, "p");
        systems.SaveNew(new SE_Library.SE_System { Name = "Other project", SystemType = configuration.SystemType }, "other");
        if (linkedAssembly)
        {
            configuration.MyAssembly = new CAD_Assembly { Name = "Existing linked assembly" };
            systems.Update("p", configuration);
        }

        var store = new FusionCadObjectStore(database);
        var project = new SavedFusionProject("p", "local-design:" + parentDesign.Id, "Project", "", "", "now");
        var choice = Assert.Single(store.SubassemblyChoices("p", parentDesign.Id).Where(row => row.Kind == "Configuration Item"));
        var reference = Assert.IsType<CAD_Assembly>(choice.Model);
        Assert.Equal(configuration.ID, reference.ConfigurationItemId);
        Assert.Equal("Configuration", reference.Name);
        if (linkedAssembly)
            Assert.Equal(Assert.Single(designs.LoadSystemDesigns("p", configuration.ID!)).CadObjectId, reference.AssemblyId);
        else
        {
            Assert.StartsWith("configuration-item:", reference.AssemblyId);
            Assert.Empty(store.LoadForProject("p", "Assembly"));
        }

        var parent = new CAD_Assembly { Name = "Parent", MySubassemblies = [reference] };
        var saved = store.Save(project, "Assembly", parent, designId: parentDesign.Id);
        var reopened = Assert.IsType<CAD_Assembly>(store.LoadForDesign(project, parentDesign.Id)!.Model);
        var child = Assert.Single(reopened.MySubassemblies);
        Assert.Equal(configuration.ID, child.ConfigurationItemId);
        Assert.True(child.IsConfigurationItem);
        var actual = Assert.IsType<CAD_Assembly>(Assert.Single(store.LoadForProject("p", "Assembly").Where(row => row.Id == child.AssemblyId)).Model);
        Assert.Equal(saved.Id, actual.MyParentAssembly!.AssemblyId);
        Assert.Equal(child.AssemblyId, Assert.Single(store.SubassemblyChoices("p", parentDesign.Id).Where(row => row.Kind == "Configuration Item")).Id);
    }

    public void Dispose()=>Directory.Delete(dir,true);
}
