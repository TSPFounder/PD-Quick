using Microsoft.Data.Sqlite;
using PDQStudio.Services;

public sealed class OosemDiagramStoreTests : IDisposable
{
    readonly string root=Path.Combine(Path.GetTempPath(),"oosem-test-"+Guid.NewGuid());
    readonly OosemDiagramStore store;
    public OosemDiagramStoreTests()
    {
        Directory.CreateDirectory(root);store=new(Path.Combine(root,"app.db"));
        store.Initialize(Path.Combine(AppContext.BaseDirectory,"OOSEM","catalog.json"));
    }
    public void Dispose()=>Directory.Delete(root,true);
    SysMlProject Target(string project="a") {var path=Path.Combine(root,"model.ump");File.WriteAllText(path,"test");return new("ump",project,"Model","",path);}
    [Fact] public void Catalog_preserves_all_rows_and_tokens()
    {
        var rows=store.LoadTemplates();Assert.Equal(53,rows.Count);
        Assert.Equal(47,rows.Select(r=>(r.Step,r.Name)).Distinct().Count());
        Assert.Contains(rows,r=>r.Tokens.Contains("SoI"));
        store.Initialize(Path.Combine(AppContext.BaseDirectory,"OOSEM","catalog.json"));
        Assert.Equal(53,store.LoadTemplates().Count);
        Assert.Equal("Spacecraft BDD",OosemDiagramStore.Resolve("<SoI> BDD",new Dictionary<string,string>{{"SoI","Spacecraft"}}));
        Assert.Throws<ArgumentException>(()=>OosemDiagramStore.Resolve("<SoI>",new Dictionary<string,string>()));
    }
    [Fact] public void Created_record_uses_native_name_and_project_scoped_values()
    {
        var template=store.LoadTemplates().First(t=>t.SourceRow==25);
        var record=store.Create("a",Target(),template,"Block Definition","Spacecraft BDD",new(){{"SoI","Spacecraft"}},_=>"Spacecraft BDD 2");
        Assert.Equal("Created",record.Status);Assert.Equal("Spacecraft BDD 2",record.Title);
        Assert.Contains("Spacecraft",store.Values("a","SoI",template));Assert.Empty(store.Values("b","SoI",template));
        var json=File.ReadAllText(Path.Combine(root,"OOSEM","Created",record.Id+".json"));
        Assert.Contains("Spacecraft BDD 2",json);
        using var db=new SqliteConnection("Data Source="+store.DatabasePath+";Pooling=False");db.Open();using var cmd=db.CreateCommand();
        cmd.CommandText="SELECT Status FROM OOSEMCreatedDiagrams";Assert.Equal("Created",cmd.ExecuteScalar());
    }
    [Fact] public void Wrong_project_and_missing_values_do_not_call_native()
    {
        bool called=false;var template=store.LoadTemplates().First(t=>t.SourceRow==25);
        Assert.Throws<ArgumentException>(()=>store.Create("b",Target(),template,"Block Definition","X",new(){{"SoI","X"}},s=>{called=true;return s;}));
        Assert.Throws<ArgumentException>(()=>store.Create("a",Target(),template,"Block Definition","X",new(),s=>{called=true;return s;}));
        Assert.False(called);
    }
    [Fact] public void Native_error_is_tracked_for_review()
    {
        var template=store.LoadTemplates().First(t=>t.SourceRow==2);
        Assert.Throws<InvalidOperationException>(()=>store.Create("a",Target(),template,"Activity","Setup",new(),_=>throw new IOException("Test native failure")));
        using var db=new SqliteConnection("Data Source="+store.DatabasePath+";Pooling=False");db.Open();using var cmd=db.CreateCommand();
        cmd.CommandText="SELECT Status FROM OOSEMCreatedDiagrams";Assert.Equal("NeedsReview",cmd.ExecuteScalar());
        Assert.Contains("NeedsReview",File.ReadAllText(Directory.GetFiles(Path.Combine(root,"OOSEM","Created")).Single()));
    }
    [Fact] public void File_failure_prevents_native_creation_and_rolls_back_record()
    {
        var folder=Path.Combine(root,"OOSEM");Directory.CreateDirectory(folder);File.WriteAllText(Path.Combine(folder,"Created"),"blocked");
        bool called=false;var template=store.LoadTemplates().First(t=>t.SourceRow==2);
        Assert.Throws<IOException>(()=>store.Create("a",Target(),template,"Activity","Setup",new(),s=>{called=true;return s;}));
        Assert.False(called);
        using var db=new SqliteConnection("Data Source="+store.DatabasePath+";Pooling=False");db.Open();using var cmd=db.CreateCommand();
        cmd.CommandText="SELECT COUNT(*) FROM OOSEMCreatedDiagrams";Assert.Equal(0L,cmd.ExecuteScalar());
    }
    [Theory]
    [InlineData("Tables")]
    [InlineData("Fishbone")]
    public void Excel_records_do_not_require_a_umodel_project(string type)
    {
        var template=store.LoadTemplates().First(t=>t.DiagramType==type);
        Assert.True(OosemDiagramStore.UsesExcel(template));
        var record=store.CreateExcel("project",template,"Workbook",new(),p=>File.WriteAllText(p,"fake workbook for persistence test"));
        Assert.Equal("Excel",record.TargetApplication);Assert.Equal("Created",record.Status);
        Assert.Empty(record.UModelProjectPath);Assert.EndsWith(".xlsx",record.ArtifactPath);
        using var db=new SqliteConnection("Data Source="+store.DatabasePath+";Pooling=False");db.Open();using var cmd=db.CreateCommand();
        cmd.CommandText="SELECT ArtifactPath FROM OOSEMCreatedDiagrams";Assert.Equal(record.ArtifactPath,cmd.ExecuteScalar());
    }
}
