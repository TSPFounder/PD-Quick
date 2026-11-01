using PDQStudio.Services;
using SE_Library;
using Newtonsoft.Json.Linq;
namespace PDQStudio.Tests;
public sealed class WbsElementStoreTests : IDisposable
{
    private readonly string _dir=Path.Combine(Path.GetTempPath(),"wbs-element-tests-"+Guid.NewGuid());
    [Fact]
    public void CreateEditReopenAndDeletePersistInBothStores()
    {
        var db=Path.Combine(_dir,"test.db");
        var wbs=new WbsStore(db).Create("p","Test","1",3,new WBS_Manager());
        var store=new WbsElementStore(db);
        var element=new WBS_Element { WbsId=wbs.Id,Name="Wing",Code="1.1" };
        store.Save("p",element,true);
        Assert.Equal("Wing",Assert.Single(new WbsElementStore(db).Load("p",wbs.Id)).Name);
        element.Name="Updated wing"; element.Description="Test";
        store.Save("p",element,false);
        Assert.Equal("Updated wing",Assert.Single(store.Load("p",wbs.Id)).Name);
        Assert.Equal("Updated wing",(string?)JObject.Parse(File.ReadAllText(store.JsonPath(element.Id)))["Name"]);
        store.Remove("p",element);
        Assert.Empty(store.Load("p",wbs.Id)); Assert.False(File.Exists(store.JsonPath(element.Id)));
    }
    [Fact]
    public void RejectsWrongOwnerAndDuplicateCodeWithoutExtraFiles()
    {
        var db=Path.Combine(_dir,"test.db"); var wbs=new WbsStore(db).Create("p","Test","1",3,new WBS_Manager());
        var store=new WbsElementStore(db); var element=new WBS_Element { WbsId=wbs.Id,Name="One",Code="1" };
        Assert.Throws<InvalidOperationException>(()=>store.Save("other",element,true));
        Assert.False(File.Exists(store.JsonPath(element.Id))); store.Save("p",element,true);
        var duplicate=new WBS_Element { WbsId=wbs.Id,Name="Two",Code="1" };
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(()=>store.Save("p",duplicate,true));
        Assert.Single(store.Load("p",wbs.Id)); Assert.False(File.Exists(store.JsonPath(duplicate.Id)));
        Assert.Throws<InvalidOperationException>(()=>store.Remove("other",element));
        Assert.True(File.Exists(store.JsonPath(element.Id)));
    }
    [Fact]
    public void FailedFileWriteRollsBackDatabaseInsert()
    {
        var db=Path.Combine(_dir,"test.db"); var wbs=new WbsStore(db).Create("p","Test","1",3,new WBS_Manager());
        var store=new WbsElementStore(db); var element=new WBS_Element { WbsId=wbs.Id,Name="One",Code="1" };
        Directory.CreateDirectory(store.JsonPath(element.Id));
        Assert.Throws<UnauthorizedAccessException>(()=>store.Save("p",element,true));
        Assert.Empty(store.Load("p",wbs.Id));
    }
    [Fact]
    public void ProjectElementChoicesIncludeWbsNameAndSupportLevelFiltering()
    {
        var db=Path.Combine(_dir,"test.db");
        var projectWbs=new WbsStore(db).Create("p","Vehicle WBS","1",3,new WBS_Manager());
        var otherWbs=new WbsStore(db).Create("other","Other WBS","1",3,new WBS_Manager());
        var store=new WbsElementStore(db);
        store.Save("p",new WBS_Element { WbsId=projectWbs.Id,Name="Flight Controls",Description="Controls the vehicle",Code="1.1.1",ElementType=MissionElement.ElementTypeEnum.Subsystem },true);
        store.Save("p",new WBS_Element { WbsId=projectWbs.Id,Name="Air Vehicle",Code="1.1",ElementType=MissionElement.ElementTypeEnum.SoI },true);
        store.Save("other",new WBS_Element { WbsId=otherWbs.Id,Name="Foreign",Code="1.1.1" },true);

        var choices=store.LoadProjectElements("p");

        Assert.Equal(2,choices.Count);
        var levelThree=Assert.Single(choices.Where(choice=>choice.Element.Level==3));
        Assert.Equal("Vehicle WBS",levelThree.WbsName);
        Assert.Equal("Flight Controls",levelThree.Element.Name);
        Assert.DoesNotContain(choices,choice=>choice.Element.Name=="Foreign");
    }
    [Fact]
    public void WorkItemsAreScopedAndPersistWithElementAndJson()
    {
        var db=Path.Combine(_dir,"test.db"); var wbs=new WbsStore(db).Create("p","Test","1",3,new WBS_Manager());
        using(var connection=new Microsoft.Data.Sqlite.SqliteConnection("Data Source="+db+";Pooling=False"))
        {
            connection.Open(); using var command=connection.CreateCommand();
            command.CommandText="CREATE TABLE Designs(Id TEXT,ProjectId TEXT,Name TEXT); INSERT INTO Designs VALUES('d','p','Wing'),('foreign','other','Foreign');"; command.ExecuteNonQuery();
        }
        var store=new WbsElementStore(db); var item=Assert.Single(store.AvailableWorkItems("p"));
        var element=new WBS_Element { WbsId=wbs.Id,Name="Element",Code="1" };
        store.Save("p",element,true,new[]{item});
        Assert.Equal(item,Assert.Single(store.LoadWorkItems("p",wbs.Id,element.Id)));
        Assert.Equal("d",(string?)JObject.Parse(File.ReadAllText(store.JsonPath(element.Id)))["WorkItems"]?[0]?["Id"]);
        store.Save("p",element,false); Assert.Single(store.LoadWorkItems("p",wbs.Id,element.Id));
        Assert.Throws<InvalidOperationException>(()=>store.Save("p",element,false,new[]{new WbsWorkItem("Design","foreign","Foreign")}));
        Assert.Single(store.LoadWorkItems("p",wbs.Id,element.Id));
        store.Save("p",element,false,Array.Empty<WbsWorkItem>()); Assert.Empty(store.LoadWorkItems("p",wbs.Id,element.Id));
    }
    [Fact]
    public void ComponentTypeRoundTripsWithoutChangingExistingTypeValues()
    {
        Assert.Equal(11, (int)MissionElement.ElementTypeEnum.Other);
        Assert.Equal(12, (int)MissionElement.ElementTypeEnum.Component);
        var db=Path.Combine(_dir,"test.db"); var wbs=new WbsStore(db).Create("p","Test","1",3,new WBS_Manager());
        var store=new WbsElementStore(db);
        var element=new WBS_Element { WbsId=wbs.Id,Name="Grain",Code="1.1",ElementType=MissionElement.ElementTypeEnum.Component };
        store.Save("p",element,true);
        Assert.Equal(MissionElement.ElementTypeEnum.Component,Assert.Single(store.Load("p",wbs.Id)).ElementType);
        Assert.Equal(12,(int?)JObject.Parse(File.ReadAllText(store.JsonPath(element.Id)))["ElementType"]);
    }
    public void Dispose() { if(Directory.Exists(_dir)) Directory.Delete(_dir,true); }
}
