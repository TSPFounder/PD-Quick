using Microsoft.Data.Sqlite;
using PDQStudio.Services;
using SE_Library;
namespace PDQStudio.Tests;
public sealed class SubsystemRemovalTests : IDisposable
{
    private readonly string folder=Path.Combine(Path.GetTempPath(),"SubsystemRemoval-"+Guid.NewGuid());
    private readonly SystemsLibraryStore store;
    public SubsystemRemovalTests(){Directory.CreateDirectory(folder);store=new SystemsLibraryStore(Path.Combine(folder,"test.db"));}
    private SE_System New(string name,string project="p"){var item=new SE_System { Name=name,SystemType=SE_System.SystemTypeEnum.Subsystem,WBS_Level=3 };store.SaveNew(item,project);return item;}
    [Fact] public void DetachingRetainsProjectObjectSiblingAndOtherParent()
    {
        var parent=New("Airframe");var other=New("Other parent");var child=New("Left Horizontal Stabilizer");var sibling=New("Right Horizontal Stabilizer");
        store.AddSubsystem("p",parent.ID!,child.ID!);store.AddSubsystem("p",parent.ID!,sibling.ID!);store.AddSubsystem("p",other.ID!,child.ID!);
        store.RemoveSubsystem("p",parent,child.ID!);
        Assert.Equal(sibling.ID,Assert.Single(store.LoadSubsystems(parent.ID!)).ID);
        Assert.Equal(other.ID,Assert.Single(store.LoadParentSystems(child.ID!)).ID);
        Assert.Contains(store.Load("p"),s=>s.ID==child.ID);
        Assert.Contains("Other parent",File.ReadAllText(store.GetJsonPath(child.ID!)));
        Assert.DoesNotContain("Left Horizontal Stabilizer",File.ReadAllText(store.GetJsonPath(parent.ID!)));
        store.Update("p",parent);Assert.Equal(sibling.ID,Assert.Single(store.LoadSubsystems(parent.ID!)).ID);
    }
    [Fact] public void DetachingOnlyParentClearsChildJsonButKeepsDatabaseRecord()
    {
        var parent=New("Airframe");var child=New("Stabilizer");store.AddSubsystem("p",parent.ID!,child.ID!);
        store.RemoveSubsystem("p",parent,child.ID!);
        Assert.Empty(store.LoadSubsystems(parent.ID!));Assert.Empty(store.LoadParentSystems(child.ID!));
        Assert.Equal(3,store.Load("p").Single(s=>s.ID==child.ID).WBS_Level);
        Assert.Equal(Newtonsoft.Json.Linq.JTokenType.Null,Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(store.GetJsonPath(child.ID!)))["ParentSystem"]!.Type);
        Assert.Throws<InvalidOperationException>(()=>store.RemoveSubsystem("p",parent,child.ID!));
    }
    [Fact] public void FailedExportRollsBackRelationshipAndOtherProjectsCannotDetach()
    {
        var parent=New("Airframe");var child=New("Stabilizer");store.AddSubsystem("p",parent.ID!,child.ID!);
        Assert.Throws<InvalidOperationException>(()=>store.RemoveSubsystem("other",parent,child.ID!));
        File.Move(store.GetJsonPath(child.ID!),store.GetJsonPath(child.ID!)+".original");
        Directory.CreateDirectory(store.GetJsonPath(child.ID!));
        Assert.ThrowsAny<IOException>(()=>store.RemoveSubsystem("p",parent,child.ID!));
        Assert.Equal(child.ID,Assert.Single(store.LoadSubsystems(parent.ID!)).ID);
        Assert.Equal(parent.ID,Assert.Single(store.LoadParentSystems(child.ID!)).ID);
    }
    public void Dispose(){SqliteConnection.ClearAllPools();Directory.Delete(folder,true);}
}
