using CAD;
using Microsoft.Data.Sqlite;
using PDQStudio.Services;
using SE_Library;
namespace PDQStudio.Tests;
public sealed class SystemAssemblyDesignTests : IDisposable
{
    private readonly string folder=Path.Combine(Path.GetTempPath(),"AssemblyDesign-"+Guid.NewGuid());
    private readonly SystemsLibraryStore store;
    public SystemAssemblyDesignTests(){Directory.CreateDirectory(folder);store=new SystemsLibraryStore(Path.Combine(folder,"test.db"));}
    [Fact] public void InlineAssemblyGetsDesignTypedRecordAndJsonAndRepeatedEditsReuseIdentity()
    {
        var system=new SE_System { Name="Airframe" };store.SaveNew(system,"p");
        system.MyAssembly=new CAD_Assembly { Name="Airframe",Version="0.1",Description="Assembly CAD model" };
        store.Update("p",system);
        var designs=new DesignsStore(store.DatabasePath);var design=Assert.Single(designs.Load("p"));Assert.Equal(CAD_Model.CAD_ModelTypeEnum.Assembly,design.Model.ModelType);
        Assert.Equal(system.ID,design.Model.MySystem!.ID);
        var row=Assert.Single(new FusionCadObjectStore(store.DatabasePath).LoadForProject("p","Assembly"));Assert.Equal(design.Id,row.DesignId);Assert.Equal("Airframe",row.Name);
        Assert.Equal(system.ID,Assert.IsType<CAD_Assembly>(row.Model).MyModel!.MySystem!.ID);
        Assert.Equal("CAD_Assembly",Assert.Single(designs.LoadSystemDesigns("p",system.ID!)).DesignType);
        Assert.True(File.Exists(row.JsonPath));Assert.True(File.Exists(Path.Combine(folder,"Designs",design.Id+".json")));
        system.MyAssembly.Name="Airframe revised";store.Update("p",system);
        Assert.Equal(design.Id,Assert.Single(designs.Load("p")).Id);Assert.Equal(row.Id,Assert.Single(new FusionCadObjectStore(store.DatabasePath).LoadForProject("p","Assembly")).Id);
        Assert.Equal("Airframe revised",Assert.Single(designs.Load("p")).Model.Name);
        Assert.Equal("Airframe revised",store.Load("p").Single().MyAssembly!.Name);
        Assert.Empty(designs.Load("other"));
    }
    [Fact] public void FailedSystemJsonPublicationRollsBackAssemblyAndDesignTogether()
    {
        var system=new SE_System { Name="Airframe" };store.SaveNew(system,"p");system.MyAssembly=new CAD_Assembly { Name="New assembly" };
        Directory.CreateDirectory(store.GetJsonPath(system.ID!));
        Assert.ThrowsAny<IOException>(()=>store.Update("p",system));
        Assert.Empty(new DesignsStore(store.DatabasePath).Load("p"));Assert.Empty(new FusionCadObjectStore(store.DatabasePath).LoadForProject("p","Assembly"));
        Assert.Null(store.Load("p").Single().MyAssembly);
    }
    [Fact] public void ExistingAssemblySystemDesignKeepsItsDesignIdentity()
    {
        var system=new SE_System { Name="Airframe" };store.SaveNew(system,"p");
        var designs=new DesignsStore(store.DatabasePath);var design=designs.Create("p",new CAD_Model { Name="Airframe",ModelType=CAD_Model.CAD_ModelTypeEnum.Assembly });
        var objects=new FusionCadObjectStore(store.DatabasePath);
        var assembly=new CAD_Assembly { Name="Airframe" };
        var row=objects.Save(new SavedFusionProject("p","fusion","Project","Hub","",""),"Assembly",assembly);
        designs.LinkToSystem("p",system.ID!,design.Id,"CAD_Assembly",row.Id);
        system.MyAssembly=assembly;store.Update("p",system);
        Assert.Equal(design.Id,Assert.Single(designs.Load("p")).Id);
        Assert.Equal(design.Id,Assert.Single(objects.LoadForProject("p","Assembly")).DesignId);
        Assert.Equal(row.Id,Assert.Single(objects.LoadForProject("p","Assembly")).Id);
    }
    public void Dispose(){SqliteConnection.ClearAllPools();Directory.Delete(folder,true);}
}
