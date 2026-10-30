using CAD;
using CAD.Scripting;
using Microsoft.Data.Sqlite;
using PDQStudio.Services;
using System.Text.Json;

namespace PDQStudio.Tests;
public sealed class FusionDesignPlacementTests : IDisposable
{
    private readonly string dir=Path.Combine(Path.GetTempPath(),"fusion-placement-"+Guid.NewGuid().ToString("N"));
    public FusionDesignPlacementTests()=>Directory.CreateDirectory(dir);
    private sealed class Runner : ICADScriptRunner
    {
        public ScriptLanguage Language=>ScriptLanguage.Python;
        public GeneratedPackage? Package;
        public ScriptResult Result=new() {Success=true,Output="""{"designId":"child","name":"Wing","existing":false}"""};
        public Task<ScriptResult> ExecuteAsync(GeneratedPackage package,CancellationToken ct=default){Package=package;return Task.FromResult(Result);}
    }
    [Fact] public async Task EncodesParentAndRequiresConfirmedReceipt()
    {
        var runner=new Runner();var placement=new FusionDesignPlacement("child","Wing","Part","parent","Airframe",true);
        var result=await new FusionDesignPlacementService(runner).AddAsync("project",placement);
        Assert.Contains("Added to Fusion",result);
        var script=runner.Package!.EntrySource;
        using var payload=JsonDocument.Parse(Convert.FromBase64String(script.Split("b64decode('")[1].Split("'")[0]));
        Assert.Equal("parent",payload.RootElement.GetProperty("parentId").GetString());
        Assert.Contains("Add the parent first",script);
        Assert.Contains("parent.occurrences.addNewComponent",script);
        Assert.Contains("doc.dataFile.parentProject",script);
        Assert.Contains("project_id != r['projectId']",script);
        Assert.Contains("finish saving and syncing",script);
        runner.Result=new() {Success=false,Error="Parent assembly missing. Add the parent first."};
        Assert.Contains("Add the parent first",(await Assert.ThrowsAsync<InvalidOperationException>(()=>new FusionDesignPlacementService(runner).AddAsync("project",placement))).Message);
        runner.Result=new() {Success=false,Error="Traceback\nRuntimeError: PDQ_HYBRID_REQUIRED: Select Hybrid Design.\n"};
        Assert.Equal("Select Hybrid Design.",(await Assert.ThrowsAsync<InvalidOperationException>(()=>new FusionDesignPlacementService(runner).AddAsync("project",placement))).Message);
        runner.Result=new() {Success=true,Output="{}"};
        await Assert.ThrowsAsync<InvalidOperationException>(()=>new FusionDesignPlacementService(runner).AddAsync("project",placement));
    }
    [Fact] public void LoadsAssignedParentWithoutReadingUnrelatedObjects()
    {
        var path=Path.Combine(dir,"test.db");using(var db=new SqliteConnection("Data Source="+path+";Pooling=False"))
        {
            db.Open();using var c=db.CreateCommand();c.CommandText="""
                CREATE TABLE CAD_Assembly(RecordId TEXT,ProjectId TEXT,DesignId TEXT,DisplayName TEXT,DataJson TEXT);
                CREATE TABLE CAD_Part(RecordId TEXT,ProjectId TEXT,DesignId TEXT,DisplayName TEXT,DataJson TEXT);
                INSERT INTO CAD_Assembly VALUES('p1','world','parent','Airframe','{}');
                INSERT INTO CAD_Part VALUES('c1','world','child','Wing','{"MyAssembly":{"AssemblyId":"p1","Name":"Airframe"}}');
                """;c.ExecuteNonQuery();
        }
        var store=new FusionDesignPlacementStore(path);
        var item=store.Load("world",new ProjectDesign("child",new CAD_Model {Name="Wing",ModelType=CAD_Model.CAD_ModelTypeEnum.Component}));
        Assert.True(item.HasParent);Assert.Equal("parent",item.ParentDesignId);Assert.Equal("Airframe",item.ParentName);
        var root=store.Load("world",new ProjectDesign("parent",new CAD_Model {Name="Airframe",ModelType=CAD_Model.CAD_ModelTypeEnum.Assembly}));
        Assert.False(root.HasParent);
        Assert.Throws<InvalidOperationException>(()=>store.Load("other",new ProjectDesign("child",new CAD_Model {Name="Wing",ModelType=CAD_Model.CAD_ModelTypeEnum.Component})));
    }
    public void Dispose()=>Directory.Delete(dir,true);
}
