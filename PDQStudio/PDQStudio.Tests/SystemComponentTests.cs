using Microsoft.Data.Sqlite;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Tests;
public sealed class SystemComponentTests : IDisposable
{
    readonly string folder=Path.Combine(Path.GetTempPath(),"component-tests-"+Guid.NewGuid());
    readonly SystemsLibraryStore store;
    public SystemComponentTests(){Directory.CreateDirectory(folder);store=new SystemsLibraryStore(Path.Combine(folder,"test.db"));}
    SE_System System(string project,string name){var system=new SE_System { Name=name };store.SaveNew(system,project);return system;}
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LibraryComponentPreservesTypeAndCanBeAttachedLater(bool legacyTable)
    {
        var parent = System("p", "Parent");
        if (legacyTable)
        {
            using var db = new SqliteConnection("Data Source=" + store.DatabasePath);
            db.Open();
            using var command = db.CreateCommand();
            command.CommandText = "CREATE TABLE Spar(TemplateItemId TEXT PRIMARY KEY,StabilizerId TEXT NOT NULL,ListName TEXT NOT NULL,JsonPath TEXT NOT NULL)";
            command.ExecuteNonQuery();
        }

        var id = store.CreateLibraryComponent("p", new Structures.Spar { Name = "Spar", HasIntegralFuelCell = true });
        Assert.Equal(id, Assert.Single(store.LoadComponents("p", available: true)).Id);
        var component = Assert.IsType<Structures.Spar>(store.LoadComponent("p", id));
        Assert.Null(component.MySystem);
        Assert.True(component.HasIntegralFuelCell);
        store.SaveComponent("p", parent, component);
        Assert.Equal(parent.ID, store.LoadComponent("p", id).MySystem?.ID);
        Assert.Empty(store.LoadComponents("p", available: true));

        var childId = store.CreateLibraryComponent("p", new Structures.Spar { Name = "Attached Spar" }, parent);
        Assert.Contains(store.LoadComponents("p", parent.ID), row => row.Id == childId);
        Assert.Empty(store.LoadSubsystems(parent.ID!));
    }

    [Fact]
    public void IndependentLibraryClassSavesAsComponentWithoutLosingItsModel()
    {
        var parent = System("p", "Parent");
        var type = new SystemLibraryType("ElectricalLibrary", typeof(Electrical.Resistor));
        var id = store.CreateLibraryComponent("p", type, new Electrical.Resistor { IsVariable = true },
            "Trim resistor", "Library component", parent);

        var saved = Assert.IsType<SE_Component>(store.LoadComponent("p", id));
        Assert.Equal("Trim resistor", saved.Name);
        Assert.Equal("Library component", saved.Description);
        Assert.Equal(id, Assert.Single(store.LoadComponents("p", parent.ID)).Id);
        Assert.Empty(store.LoadSubsystems(parent.ID!));
        Assert.Equal(type.Type.FullName, saved.LibraryModel!.TypeName);
        var payload = Assert.IsType<Electrical.Resistor>(ObjectPropertyColumns.DeserializeObject(saved.LibraryModel.DataJson, type.Type));
        Assert.True(payload.IsVariable);

        payload.IsVariable = false;
        saved.LibraryModel = saved.LibraryModel with { DataJson = ObjectPropertyColumns.SerializeObject(payload) };
        store.SaveComponent("p", parent, saved);
        var reopened = store.LoadComponent("p", id);
        Assert.False(Assert.IsType<Electrical.Resistor>(
            ObjectPropertyColumns.DeserializeObject(reopened.LibraryModel!.DataJson, type.Type)).IsVariable);
    }

    [Fact]
    public void SystemClassCannotBeSavedAsAComponent()
    {
        var parent = System("p", "Parent");
        var type = new SystemLibraryType("Systems", typeof(SE_System));
        Assert.False(SystemsLibraryStore.CanUseLibraryComponent(type.Type));
        Assert.Throws<ArgumentException>(() =>
            store.CreateLibraryComponent("p", type, new SE_System(), "Item", "", parent));
        Assert.Empty(store.LoadComponents("p", parent.ID));
    }

    [Fact] public void NewEditDetachAndReusePersistOwnershipAndJson()
    {
        var a=System("p","First");var b=System("p","Second");var part=new SE_Component { Name="Component A",Description="Initial" };
        store.SaveComponent("p",a,part,true);
        Assert.Equal(a.ID,store.LoadComponent("p",part.ID!).MySystem!.ID);
        Assert.Equal(part.ID,Assert.Single(store.Load("p").Single(s=>s.ID==a.ID).Components).ID);
        Assert.Empty(store.LoadComponents("p",available:true));
        var edit=store.LoadComponent("p",part.ID!);edit.Name="Renamed";edit.Description="Changed";store.SaveComponent("p",a,edit);
        Assert.Equal("Renamed",Assert.Single(store.LoadComponents("p",a.ID)).Name);
        Assert.Throws<InvalidOperationException>(()=>store.SaveComponent("p",b,edit));
        store.SaveComponent("p",a,edit,detach:true);
        Assert.Empty(store.LoadComponents("p",a.ID));Assert.Single(store.LoadComponents("p",available:true));
        Assert.Null(store.LoadComponent("p",part.ID!).MySystem);
        store.SaveComponent("p",b,store.LoadComponent("p",part.ID!));
        Assert.Equal(b.ID,store.LoadComponent("p",part.ID!).MySystem!.ID);
        Assert.Empty(store.Load("p").Single(s=>s.ID==a.ID).Components);
        Assert.Single(store.Load("p").Single(s=>s.ID==b.ID).Components);
        Assert.Contains("Renamed",File.ReadAllText(store.GetJsonPath(b.ID!)));
        Assert.Contains("Changed",File.ReadAllText(Path.Combine(folder,"Components",part.ID+".json")));
    }
    [Fact] public void StructuralSubtypeAndPropertiesSurviveEdit()
    {
        var system=System("p","Airframe");var spar=new Structures.Spar { Name="Main spar",HasIntegralFuelCell=true };
        store.SaveComponent("p",system,spar,true);
        var loaded=Assert.IsType<Structures.Spar>(store.LoadComponent("p",spar.ID!));Assert.True(loaded.HasIntegralFuelCell);
        loaded.UsesBuiltUpCaps=true;store.SaveComponent("p",system,loaded);
        Assert.True(Assert.IsType<Structures.Spar>(store.LoadComponent("p",spar.ID!)).UsesBuiltUpCaps);
        using var db=new SqliteConnection("Data Source="+store.DatabasePath);db.Open();using var cmd=db.CreateCommand();cmd.CommandText="SELECT Name FROM Spar WHERE ComponentId=$id";cmd.Parameters.AddWithValue("$id",spar.ID);
        Assert.Equal("Main spar",cmd.ExecuteScalar());
    }
    [Fact] public void OtherProjectsCannotReadOrAttachComponent()
    {
        var a=System("a","First");var b=System("b","Second");var item=new SE_Component { Name="Private" };store.SaveComponent("a",a,item,true);store.SaveComponent("a",a,item,detach:true);
        Assert.Empty(store.LoadComponents("b",available:true));Assert.Throws<InvalidOperationException>(()=>store.LoadComponent("b",item.ID!));
        Assert.Throws<InvalidOperationException>(()=>store.SaveComponent("b",b,item));
    }
    [Fact] public void ExistingTemplateTableRemainsCompatible()
    {
        var system=System("p","Stabilizer");
        using(var db=new SqliteConnection("Data Source="+store.DatabasePath)){db.Open();using var cmd=db.CreateCommand();cmd.CommandText="CREATE TABLE Spar(TemplateItemId TEXT PRIMARY KEY,StabilizerId TEXT NOT NULL,ListName TEXT NOT NULL,JsonPath TEXT NOT NULL)";cmd.ExecuteNonQuery();}
        var spar=new Structures.Spar { Name="Spar template" };store.SaveComponent("p",system,spar,true);
        spar.UsesBuiltUpCaps=true;store.SaveComponent("p",system,spar);
        Assert.True(Assert.IsType<Structures.Spar>(store.LoadComponent("p",spar.ID!)).UsesBuiltUpCaps);
        using var check=new SqliteConnection("Data Source="+store.DatabasePath);check.Open();using var query=check.CreateCommand();query.CommandText="SELECT count(*) FROM Spar WHERE TemplateItemId=$id";query.Parameters.AddWithValue("$id",spar.ID);Assert.Equal(1L,query.ExecuteScalar());
    }
    [Fact] public void ExistingOwnerListsAreBackfilledWithoutChangingComponentIdentity()
    {
        var system=System("p","Owner");var component=new SE_Component { Name="Existing" };store.SaveComponent("p",system,component,true);
        using(var db=new SqliteConnection("Data Source="+store.DatabasePath)){db.Open();using var cmd=db.CreateCommand();cmd.CommandText="UPDATE SE_System SET ComponentsJson=NULL";cmd.ExecuteNonQuery();}
        Assert.Equal(1,store.InitializeComponentLists());Assert.Equal(0,store.InitializeComponentLists());
        Assert.Equal(component.ID,Assert.Single(store.Load("p").Single().Components).ID);
        Assert.Contains(component.ID!,File.ReadAllText(store.GetJsonPath(system.ID!)));
    }
    [Fact] public void JsonPublicationFailureRollsBackComponentAndSystemRows()
    {
        var system=System("p","System");var item=new SE_Component { Name="Kept" };store.SaveComponent("p",system,item,true);
        var before=File.ReadAllText(store.GetJsonPath(system.ID!));var blocker=Path.Combine(folder,"blocker");File.WriteAllText(blocker,"file");
        using(var db=new SqliteConnection("Data Source="+store.DatabasePath)){db.Open();using var cmd=db.CreateCommand();cmd.CommandText="UPDATE SE_Component SET JsonPath=$path WHERE ID=$id";cmd.Parameters.AddWithValue("$path",Path.Combine(blocker,"impossible.json"));cmd.Parameters.AddWithValue("$id",item.ID);cmd.ExecuteNonQuery();}
        item.Name="Must roll back";Assert.ThrowsAny<IOException>(()=>store.SaveComponent("p",system,item));
        Assert.Equal("Kept",store.LoadComponent("p",item.ID!).Name);Assert.Equal(before,File.ReadAllText(store.GetJsonPath(system.ID!)));
    }
    [Fact] public void SavingSparDimensionDoesNotLoadUnrelatedSystemGraphs()
    {
        var parent=System("p","Aircraft");var owner=System("p","Stabilizer");var unrelated=System("other","Unrelated heavy model");
        owner.SystemType=SE_System.SystemTypeEnum.Subsystem;store.Update("p",owner);
        store.AddSubsystem("p",parent.ID!,owner.ID!);
        var spar=new Structures.Spar { Name="Spar1",Span=new CAD.CAD_Dimension(3.5) { DimensionUpperLimitValue=3.6,DimensionLowerLimitValue=3.4,EngineeringUnit=new UnitOfMeasure { Name="meters",SymbolName="m" } } };
        // An unrelated unreadable payload proves the save never hydrates the full library.
        using(var db=new SqliteConnection("Data Source="+store.DatabasePath))
        {
            db.Open();using var cmd=db.CreateCommand();cmd.CommandText="UPDATE SE_System SET MyAssemblyJson='not JSON' WHERE ID=$id";cmd.Parameters.AddWithValue("$id",unrelated.ID);cmd.ExecuteNonQuery();
        }
        store.SaveComponent("p",owner,spar,true);
        var edit=Assert.IsType<Structures.Spar>(store.LoadComponent("p",spar.ID!));edit.Span!.DimensionNominalValue=3.55;store.SaveComponent("p",owner,edit);
        var saved=Assert.IsType<Structures.Spar>(store.LoadComponent("p",spar.ID!));
        Assert.Equal(3.55,saved.Span!.DimensionNominalValue);Assert.Equal(3.6,saved.Span.DimensionUpperLimitValue);Assert.Equal("meters",saved.Span.EngineeringUnit.Name);
        Assert.Equal(parent.ID,Assert.Single(store.LoadParentSystems(owner.ID!)).ID);
        Assert.Equal(owner.ID,Assert.Single(store.LoadSubsystems(parent.ID!)).ID);
        Assert.True(new FileInfo(store.GetJsonPath(owner.ID!)).Length<100_000);
    }
    public void Dispose(){SqliteConnection.ClearAllPools();Directory.Delete(folder,true);}
}
