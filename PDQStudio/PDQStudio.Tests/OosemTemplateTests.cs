using SysML;
using PDQStudio.Services;
using System.Text.Json;

public sealed class OosemTemplateTests : IDisposable
{
    readonly string root=Path.Combine(Path.GetTempPath(),"oosem-representation-"+Guid.NewGuid());
    readonly OosemDiagramStore store;
    public OosemTemplateTests(){Directory.CreateDirectory(root);store=new(Path.Combine(root,"test.db"));store.Initialize(Path.Combine(AppContext.BaseDirectory,"OOSEM","catalog.json"));}
    public void Dispose()=>Directory.Delete(root,true);
    [Fact] public void Every_native_catalog_row_has_elements_and_valid_relationship_endpoints()
    {
        foreach(var row in store.LoadTemplates().Where(r=>!OosemDiagramStore.UsesExcel(r)))
        {
            var values=row.Tokens.ToDictionary(x=>x,x=>"Example "+x);
            var kind=SysmlDiagramCreator.Kinds.Single(k=>k.Label==row.DiagramType.Trim());
            var plan=OosemDiagramTemplate.Build(kind.Label,OosemDiagramStore.Resolve(row.Step,values),OosemDiagramStore.Resolve(row.Name,values),row.OOSEMCategory,values);
            Assert.NotEmpty(plan.Nodes);Assert.NotEmpty(plan.Links);
            Assert.Equal(plan.Nodes.Count,plan.Nodes.Select(n=>n.Id).Distinct().Count());
            foreach(var link in plan.Links){Assert.Contains(plan.Nodes,n=>n.Id==link.Source);Assert.Contains(plan.Nodes,n=>n.Id==link.Target);}
            Assert.DoesNotContain(plan.Nodes,n=>n.Name.Contains('<') || n.Name.Contains('>'));
        }
    }
    [Fact] public void Domain_and_decomposition_steps_get_different_structure()
    {
        var values=new Dictionary<string,string>{{"SoI","Aircraft"}};
        var domain=OosemDiagramTemplate.Build("Block Definition","Define To-Be Domain","Structure","",values);
        var decomposition=OosemDiagramTemplate.Build("Block Definition","Define Logical Decomposition","Logical Architecture","",values);
        Assert.Contains(domain.Nodes,n=>n.Name=="Aircraft");Assert.All(domain.Links,l=>Assert.Equal("Association",l.Kind));
        Assert.All(decomposition.Links,l=>Assert.Equal("Composition",l.Kind));
    }
    [Fact] public void Representation_is_saved_in_database_snapshot_and_json()
    {
        var row=store.LoadTemplates().First(r=>r.DiagramType=="Requirements");
        var path=Path.Combine(root,"model.ump");File.WriteAllText(path,"test");
        var target=new SysMlProject("model","project","Model","",path);
        var values=row.Tokens.ToDictionary(x=>x,x=>"Aircraft");
        var plan=OosemDiagramTemplate.Build("Requirements",row.Step,row.Name,row.OOSEMCategory,values);
        var record=store.Create("project",target,row,"Requirements","Mission requirements",values,s=>s,plan);
        using var json=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"OOSEM","Created",record.Id+".json")));
        Assert.Equal(plan.Nodes.Count,json.RootElement.GetProperty("Representation").GetProperty("Nodes").GetArrayLength());
        using var db=new Microsoft.Data.Sqlite.SqliteConnection("Data Source="+store.DatabasePath+";Pooling=False");db.Open();using var cmd=db.CreateCommand();
        cmd.CommandText="SELECT SnapshotJson FROM OOSEMCreatedDiagrams WHERE Id=$id";cmd.Parameters.AddWithValue("$id",record.Id);
        Assert.Contains("Representation",(string)cmd.ExecuteScalar()!);
    }
}
