using Microsoft.Data.Sqlite;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Tests;
public sealed class ProjectSystemSummaryTests : IDisposable
{
    private readonly string dir=Path.Combine(Path.GetTempPath(),"system-summary-"+Guid.NewGuid().ToString("N"));
    public ProjectSystemSummaryTests()=>Directory.CreateDirectory(dir);
    [Fact]
    public void ProjectListAndSingleEditorDoNotDeserializeOtherSystems()
    {
        var path=Path.Combine(dir,"test.db"); var store=new SystemsLibraryStore(path);
        var parent=new SE_System { Name="Parent",SystemType=SE_System.SystemTypeEnum.SoI,WBS_Level=2 };
        var child=new SE_System { Name="Child",SystemType=SE_System.SystemTypeEnum.Subsystem,WBS_Level=3 };
        var other=new SE_System { Name="Other" };
        store.SaveNew(parent,"p");store.SaveNew(child,"p");store.SaveNew(other,"p");store.AddSubsystem("p",parent.ID!,child.ID!);
        using(var db=new SqliteConnection("Data Source="+path+";Pooling=False"))
        {
            db.Open();using var cmd=db.CreateCommand();
            cmd.CommandText="UPDATE SE_System SET MyAssemblyJson='not valid JSON' WHERE ID=$id";cmd.Parameters.AddWithValue("$id",other.ID!);cmd.ExecuteNonQuery();
        }
        var rows=store.LoadProjectSummaries("p");
        var p=Assert.Single(rows,s=>s.ID==parent.ID);var c=Assert.Single(rows,s=>s.ID==child.ID);
        Assert.Equal(2,p.WBS_Level);Assert.Equal(3,c.WBS_Level);Assert.Equal(parent.ID,c.ParentSystem?.ID);Assert.Contains(p.Subsystems,s=>s.ID==child.ID);
        var full=store.LoadProjectSystem("p",child.ID!);Assert.Equal("Child",full.Name);Assert.Equal(parent.ID,full.ParentSystem?.ID);
        Assert.Throws<InvalidOperationException>(()=>store.LoadProjectSystem("other-project",child.ID!));
    }
    public void Dispose()=>Directory.Delete(dir,true);
}
