using Microsoft.Data.Sqlite;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Tests;

public sealed class SystemLibraryHierarchyTests : IDisposable
{
    private readonly string folder=Path.Combine(Path.GetTempPath(),"LibraryHierarchy-"+Guid.NewGuid());
    private readonly SystemsLibraryStore store;
    public SystemLibraryHierarchyTests(){Directory.CreateDirectory(folder);store=new(Path.Combine(folder,"test.db"));}
    [Fact]
    public void SavesLibraryHierarchyUnderSelectedSystem()
    {
        var parent = new SE_System { Name = "Parent", Description = "Keep parent properties" };
        store.SaveNew(parent, "project");
        var root = Draft();

        store.SaveLibraryHierarchy("project", root, parentSystem: parent);

        var linkedRoot = Assert.Single(store.LoadSubsystems(parent.ID!));
        Assert.Equal(root.System.ID, linkedRoot.ID);
        var saved = store.LoadProjectSystem("project", root.System.ID!);
        Assert.Equal(parent.ID, saved.ParentSystem?.ID);
        Assert.Single(saved.Subsystems);
        Assert.Equal("Keep parent properties", store.LoadProjectSystem("project", parent.ID!).Description);
    }

    [Fact]
    public void CannotSaveHierarchyUnderParentOutsideProject()
    {
        var parent = new SE_System { Name = "Other project parent" };
        store.SaveNew(parent, "other project");
        var root = Draft();

        Assert.Throws<InvalidOperationException>(() => store.SaveLibraryHierarchy("project", root, parentSystem: parent));

        Assert.Empty(store.Load("project"));
        Assert.Empty(store.LoadSubsystems(parent.ID!));
    }

    [Theory]
    [InlineData(false, SE_System.SystemTypeEnum.ConfigurationItem)]
    [InlineData(true, SE_System.SystemTypeEnum.Subsystem)]
    public void CreatesSingleLibrarySystemWithItsOriginalObject(bool attach, SE_System.SystemTypeEnum role)
    {
        var parent = new SE_System { Name = "Selected parent" };
        store.SaveNew(parent, "p");
        var library = new SystemLibraryType("ElectricalLibrary", typeof(Electrical.Resistor));
        var id = store.CreateLibrarySystem("p", library, new Electrical.Resistor { IsVariable = true },
            "Trim resistor", "Selected library object", role, attach ? parent : null);

        var saved = store.LoadProjectSystem("p", id);
        Assert.Equal("Trim resistor", saved.Name);
        Assert.Equal("Selected library object", saved.Description);
        Assert.Equal(role, saved.SystemType);
        Assert.Equal(attach ? parent.ID : null, saved.ParentSystem?.ID);
        Assert.Equal(2, store.LoadProjectSummaries("p").Count);
        var reference = Assert.Single(saved.LibraryObjects);
        Assert.Equal(typeof(Electrical.Resistor).FullName, reference.TypeName);
        var original = Assert.IsType<Electrical.Resistor>(ObjectPropertyColumns.DeserializeObject(File.ReadAllText(reference.JsonPath), library.Type));
        Assert.True(original.IsVariable);
    }

    private static SystemLibraryNode Draft()
    {
        var root=new SystemLibraryNode("Avionics",SE_System.SystemTypeEnum.SoI);
        var ci=new SystemLibraryNode("Flight Computer",SE_System.SystemTypeEnum.ConfigurationItem);root.Children.Add(ci);
        ci.Children.Add(new SystemLibraryNode("R1",SE_System.SystemTypeEnum.Subsystem,
            new("ElectricalLibrary",typeof(Electrical.Resistor)),new Electrical.Resistor{IsVariable=true}));
        ci.Children.Add(new SystemLibraryNode("Spar1",SE_System.SystemTypeEnum.Subsystem,
            new("StructuresLibrary",typeof(Structures.Spar)),new Structures.Spar()));
        return root;
    }
    private long Count(string table)
    {
        using var db=new SqliteConnection("Data Source="+store.DatabasePath);db.Open();using var cmd=db.CreateCommand();cmd.CommandText=$"SELECT COUNT(*) FROM [{table}]";return (long)cmd.ExecuteScalar()!;
    }
    [Fact] public void CreatesHierarchyTypedObjectsComponentsAndJson()
    {
        var root=Draft();store.SaveLibraryHierarchy("uav",root);
        var systems=store.Load("uav");Assert.Equal(4,systems.Count);
        var soi=systems.Single(s=>s.ID==root.System.ID);var ci=Assert.Single(soi.Subsystems);
        Assert.Equal(1,soi.WBS_Level);Assert.Equal(2,ci.WBS_Level);Assert.Equal(2,ci.Subsystems.Count);
        Assert.All(ci.Subsystems,s=>{Assert.Equal(ci.ID,s.ParentSystem!.ID);Assert.Equal(3,s.WBS_Level);});
        Assert.Equal(2,Count("SystemLibraryObjects"));Assert.Equal(3,Count("SystemSubsystem"));
        var component=Assert.Single(store.LoadComponents("uav",ci.ID));
        Assert.Equal("Spar",component.TypeName);Assert.Equal("Spar1",store.LoadComponent("uav",component.Id).Name);
        var resistor=systems.Single(s=>s.Name=="R1");var objectRef=Assert.Single(resistor.LibraryObjects);
        Assert.Contains("Electrical.Resistor",objectRef.TypeName);Assert.True(File.Exists(objectRef.JsonPath));
        using var db=new SqliteConnection("Data Source="+store.DatabasePath);db.Open();using var cmd=db.CreateCommand();cmd.CommandText=$"SELECT IsVariable FROM [{objectRef.ObjectTable}]";Assert.Equal(1L,cmd.ExecuteScalar());
        Assert.Contains("Flight Computer",File.ReadAllText(store.GetJsonPath(resistor.ID!)));
        store.Update("uav",resistor);Assert.Single(store.Load("uav").Single(s=>s.ID==resistor.ID).LibraryObjects);
    }
    [Fact] public void ExportFailureRollsBackEveryRowAndRetryDoesNotDuplicateReferences()
    {
        var root=Draft();var blocked=store.GetJsonPath(root.System.ID!);Directory.CreateDirectory(blocked);
        var error=Assert.ThrowsAny<Exception>(()=>store.SaveLibraryHierarchy("uav",root));Assert.True(error is IOException or UnauthorizedAccessException,error.ToString());
        foreach(var table in new[]{"SE_System","ProjectSystem","SystemSubsystem","SystemLibraryObjects","SE_Component"})Assert.Equal(0,Count(table));
        Assert.Empty(Directory.GetFiles(folder,"*.json",SearchOption.AllDirectories));Directory.Delete(blocked);
        store.SaveLibraryHierarchy("uav",root);Assert.Equal(4,Count("SE_System"));
        Assert.Single(root.Children[0].Children[0].System.LibraryObjects);
    }
    [Fact] public void IndependentSavesOfTheSameClassUseDifferentIdentities()
    {
        var first=Draft();var second=Draft();store.SaveLibraryHierarchy("one",first);store.SaveLibraryHierarchy("two",second);
        Assert.Equal(4,store.Load("one").Count);Assert.Equal(4,store.Load("two").Count);Assert.Equal(4,Count("SystemLibraryObjects"));
        Assert.NotEqual(first.System.ID,second.System.ID);
        Assert.Throws<SqliteException>(()=>store.SaveLibraryHierarchy("one",first));Assert.Equal(8,Count("SE_System"));
    }
    [Fact] public void RejectsCyclesWrongLevelsAndBlankNamesBeforeSaving()
    {
        var root=Draft();root.Children[0].Children.Add(root);Assert.Throws<ArgumentException>(()=>store.SaveLibraryHierarchy("p",root));
        root=Draft();root.Children[0].System.SystemType=SE_System.SystemTypeEnum.Subsystem;Assert.Throws<ArgumentException>(()=>SystemLibraryNode.Validate(root));
        root=Draft();root.System.Name=" ";Assert.Throws<ArgumentException>(()=>SystemLibraryNode.Validate(root));
    }
    [Fact] public void CatalogOffersRealResistorAndAircraftClasses()
    {
        Assert.Contains(SystemLibraryCatalog.Types(new("ElectricalLibrary","ElectricalLibrary")),x=>x.Type==typeof(Electrical.Resistor));
        Assert.Contains(SystemLibraryCatalog.Types(new("AircraftLibrary","AircraftLibrary")),x=>x.Name=="HorizontalStabilizer");
        Assert.False(SystemLibraryCatalog.IsObjectType(typeof(string)));
    }
    [Fact] public void SavesSystemDerivedClassesAndTheirUniqueProperties()
    {
        var root=new SystemLibraryNode("Control System",SE_System.SystemTypeEnum.SoI);
        var ci=new SystemLibraryNode("Airframe",SE_System.SystemTypeEnum.ConfigurationItem);root.Children.Add(ci);
        var plant=new Plant();ci.Children.Add(new SystemLibraryNode("Plant1",SE_System.SystemTypeEnum.Subsystem,new("SystemsEngineeringLibrary",typeof(Plant)),plant));
        store.SaveLibraryHierarchy("p",root);Assert.Equal(3,store.Load("p").Count);Assert.Equal(1,Count("SystemLibraryObjects"));
        Assert.Equal(ci.System.ID,store.Load("p").Single(s=>s.Name=="Plant1").ParentSystem!.ID);
    }
    [Fact] public void SupportsBaseComponentAndPreviouslyCreatedStructuralTemplateTables()
    {
        store.EnsureSchema();using(var db=new SqliteConnection("Data Source="+store.DatabasePath))
        {
            db.Open();using var cmd=db.CreateCommand();cmd.CommandText="CREATE TABLE Spar(TemplateItemId TEXT PRIMARY KEY,StabilizerId TEXT NOT NULL,ListName TEXT NOT NULL,JsonPath TEXT NOT NULL)";cmd.ExecuteNonQuery();
        }
        var root=Draft();var ci=root.Children[0];ci.Children.Add(new SystemLibraryNode("Component1",SE_System.SystemTypeEnum.Subsystem,new("SystemsEngineeringLibrary",typeof(SE_Component)),new SE_Component()));
        store.SaveLibraryHierarchy("p",root);Assert.Equal(2,store.LoadComponents("p",ci.System.ID).Count);Assert.Equal(1,Count("Spar"));
    }
    [Fact] public void SavesResistorAndWingFromDifferentLibrariesUnderOneSoi()
    {
        var root=new SystemLibraryNode("UAV",SE_System.SystemTypeEnum.SoI);
        root.Children.Add(new SystemLibraryNode("R1",SE_System.SystemTypeEnum.ConfigurationItem,new("ElectricalLibrary",typeof(Electrical.Resistor)),new Electrical.Resistor()));
        root.Children.Add(new SystemLibraryNode("Left Wing",SE_System.SystemTypeEnum.ConfigurationItem,new("AircraftLibrary",typeof(AircraftObjects.Wing)),new AircraftObjects.Wing {Span=3.5}));
        store.SaveLibraryHierarchy("uav",root);
        var soi=store.Load("uav").Single(s=>s.ID==root.System.ID);Assert.Equal(2,soi.Subsystems.Count);
        Assert.All(soi.Subsystems,child=>Assert.Equal(soi.ID,child.ParentSystem!.ID));
        Assert.Equal(2,Count("SystemLibraryObjects"));
        Assert.All(soi.Subsystems,child=>Assert.True(File.Exists(Assert.Single(child.LibraryObjects).JsonPath)));
        var wing=Assert.Single(soi.Subsystems.Single(s=>s.Name=="Left Wing").LibraryObjects);
        Assert.Contains("3.5",File.ReadAllText(wing.JsonPath));
    }
    [Fact] public void ExistingBranchKeepsIdentityPropertiesAndRelationships()
    {
        var existing=new SE_System{Name="Airframe",Description="Keep these properties",SystemType=SE_System.SystemTypeEnum.Subsystem,WBS_Level=3,IsPurchasedPart=true};store.SaveNew(existing,"p");store.Update("p",existing);
        var child=new SE_System{Name="Stabilizer",SystemType=SE_System.SystemTypeEnum.Subsystem,WBS_Level=4};store.SaveNew(child,"p");store.AddSubsystem("p",existing.ID!,child.ID!);
        var root=new SystemLibraryNode("New Aircraft",SE_System.SystemTypeEnum.SoI);root.Children.Add(store.LoadLibraryExistingSystem("p",existing.ID!));
        store.SaveLibraryHierarchy("p",root);
        Assert.Equal(3,Count("SE_System"));var saved=store.Load("p").Single(s=>s.ID==existing.ID);
        Assert.True(saved.IsPurchasedPart);Assert.Equal(3,saved.WBS_Level);Assert.Equal("Keep these properties",saved.Description);
        Assert.Equal(child.ID,Assert.Single(saved.Subsystems).ID);Assert.Equal(root.System.ID,Assert.Single(store.LoadParentSystems(existing.ID!)).ID);
        Assert.Contains("New Aircraft",File.ReadAllText(store.GetJsonPath(existing.ID!)));
        Assert.Throws<InvalidOperationException>(()=>store.LoadLibraryExistingSystem("other",existing.ID!));
    }
    [Fact] public void ExistingJsonAndRelationsAreRestoredOnExportFailure()
    {
        var existing=new SE_System{Name="Existing",SystemType=SE_System.SystemTypeEnum.ConfigurationItem};store.SaveNew(existing,"p");store.Update("p",existing);
        var previous=File.ReadAllText(store.GetJsonPath(existing.ID!));
        var root=new SystemLibraryNode("Root",SE_System.SystemTypeEnum.SoI);var branch=store.LoadLibraryExistingSystem("p",existing.ID!);root.Children.Add(branch);
        var child=new SystemLibraryNode("Child",SE_System.SystemTypeEnum.Subsystem);branch.Children.Add(child);
        Directory.CreateDirectory(store.GetJsonPath(child.System.ID!));var failure=Assert.ThrowsAny<Exception>(()=>store.SaveLibraryHierarchy("p",root));Assert.True(failure is IOException or UnauthorizedAccessException);
        Assert.Equal(1,Count("SE_System"));Assert.Equal(0,Count("SystemSubsystem"));Assert.Equal(previous,File.ReadAllText(store.GetJsonPath(existing.ID!)));
    }
    [Fact] public void RejectsExistingSystemCyclesWithoutSavingNewRoot()
    {
        var a=new SE_System{Name="A",SystemType=SE_System.SystemTypeEnum.Subsystem};var b=new SE_System{Name="B",SystemType=SE_System.SystemTypeEnum.Subsystem};store.SaveNew(a,"p");store.SaveNew(b,"p");store.AddSubsystem("p",b.ID!,a.ID!);
        var root=new SystemLibraryNode("Root",SE_System.SystemTypeEnum.SoI);var branch=new SystemLibraryNode(a);root.Children.Add(branch);branch.Children.Add(new SystemLibraryNode(b));
        Assert.Throws<InvalidOperationException>(()=>store.SaveLibraryHierarchy("p",root));Assert.Equal(2,Count("SE_System"));Assert.Equal(1,Count("SystemSubsystem"));
    }
    [Fact] public void OptionalJsonExportStillSavesAllObjectProperties()
    {
        var root=Draft();store.SaveLibraryHierarchy("p",root,false);
        Assert.Equal(4,Count("SE_System"));Assert.Equal(2,Count("SystemLibraryObjects"));Assert.Empty(Directory.GetFiles(folder,"*.json",SearchOption.AllDirectories));
        Assert.Equal("Spar1",store.LoadComponent("p",Assert.Single(store.LoadComponents("p",root.Children[0].System.ID)).Id).Name);
    }
    [Fact] public void UnchangedExistingDescendantsAreNotHydratedOrExported()
    {
        var existing=new SE_System{Name="Parent",SystemType=SE_System.SystemTypeEnum.ConfigurationItem};store.SaveNew(existing,"p");
        var child=new SE_System{Name="Untouched child",SystemType=SE_System.SystemTypeEnum.Subsystem};store.SaveNew(child,"p");store.AddSubsystem("p",existing.ID!,child.ID!);
        var original=File.ReadAllText(store.GetJsonPath(child.ID!));
        using(var db=new SqliteConnection("Data Source="+store.DatabasePath)){db.Open();using var cmd=db.CreateCommand();cmd.CommandText="UPDATE SE_System SET MyAssemblyJson='invalid JSON must not be hydrated' WHERE ID=$id";cmd.Parameters.AddWithValue("$id",child.ID!);cmd.ExecuteNonQuery();}
        var root=new SystemLibraryNode("Root",SE_System.SystemTypeEnum.SoI);root.Children.Add(store.LoadLibraryExistingSystem("p",existing.ID!));store.SaveLibraryHierarchy("p",root);
        Assert.Equal(original,File.ReadAllText(store.GetJsonPath(child.ID!)));Assert.Equal(3,Count("SE_System"));
    }
    public void Dispose(){SqliteConnection.ClearAllPools();Directory.Delete(folder,true);}
}
