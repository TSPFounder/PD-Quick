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
    public void Dispose() { if(Directory.Exists(_dir)) Directory.Delete(_dir,true); }
}
