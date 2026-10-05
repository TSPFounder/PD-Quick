using System.Text.Json;
using DWM.Shared.Tooling.Cad;
using Microsoft.Data.Sqlite;
using PDQStudio.Services;

public sealed class UnrealFacilityTests
{
    [Fact]
    public void Layout_roundtrips_rows_json_and_project_isolation()
    {
        var dir=Path.Combine(Path.GetTempPath(),"facility-test-"+Guid.NewGuid());Directory.CreateDirectory(dir);
        try
        {
            var store=new UnrealFacilityStore(Path.Combine(dir,"app.db"));
            var a=new FacilityLayout{ProjectId=Guid.NewGuid().ToString(),Placements=new(){new(){ToolId=Guid.NewGuid().ToString(),Name="Lathe",X=3.2}}};
            var b=new FacilityLayout{ProjectId=Guid.NewGuid().ToString()};
            var path=store.Save(a);store.Save(b);a.Placements[0].X=9;store.Save(a);
            Assert.Equal(9,store.Load(a.ProjectId).Placements.Single().X);
            Assert.Empty(store.Load(b.ProjectId).Placements);
            Assert.Equal(9,JsonSerializer.Deserialize<FacilityLayout>(File.ReadAllText(path))!.Placements.Single().X);
            using var db=new SqliteConnection("Data Source="+store.DatabasePath+";Pooling=False");db.Open();
            foreach(var table in new[]{"EquipmentPlacements","UnrealAssetMappings"})
            {using var cmd=db.CreateCommand();cmd.CommandText="SELECT COUNT(*) FROM "+table;Assert.Equal(1L,cmd.ExecuteScalar());}
            a.Placements[0].X=double.NaN;Assert.Throws<ArgumentException>(()=>store.Save(a));
            Assert.Equal(9,store.Load(a.ProjectId).Placements.Single().X);
            // A filesystem failure must roll the SQL transaction back.
            a.Placements[0].X=5;File.Delete(path);Directory.CreateDirectory(path);
            Assert.ThrowsAny<IOException>(()=>store.Save(a));Assert.Equal(9,store.Load(a.ProjectId).Placements.Single().X);
        }
        finally{Directory.Delete(dir,true);}
    }
    [Fact]
    public void Arrangement_preserves_height_angles_and_validates_spacing()
    {
        var rows=Enumerable.Range(0,4).Select(_=>new EquipmentPlacement{Z=2,Yaw=30}).ToList();
        UnrealFacilityStore.ArrangeRows(rows,2,3);
        Assert.Equal(3,rows[3].X);Assert.Equal(3,rows[3].Y);Assert.Equal(2,rows[3].Z);Assert.Equal(30,rows[3].Yaw);
        Assert.Throws<ArgumentException>(()=>UnrealFacilityStore.ArrangeRows(rows,0,3));
    }
    [Fact]
    public async Task Mcp_search_dispatch_and_wrapped_json_results()
    {
        using var channel=new FakeChannel();using var client=new UnrealFacilityClient(channel);
        await client.ConnectAsync();var result=await client.ExecuteAsync("inspect",new());
        Assert.True(result.GetProperty("Ok").GetBoolean());Assert.True(channel.Initialized);
        Assert.Contains("toolset_name",channel.Last);Assert.Contains("request_json",channel.Last);
        channel.Fail=true;await Assert.ThrowsAsync<InvalidOperationException>(()=>client.ExecuteAsync("apply",new()));
    }
    [Fact]
    public void Rejects_remote_endpoint()=>Assert.Throws<ArgumentException>(()=>new UnrealFacilityClient("http://example.com/mcp"));
    private sealed class FakeChannel:IJsonRpcChannel
    {
        public bool Initialized,Fail;public string Last="";
        public Task NotifyAsync(string method,object? p,CancellationToken ct){Initialized=true;return Task.CompletedTask;}
        public Task<JsonElement> SendAsync(string method,object? p,CancellationToken ct)
        {
            Last=JsonSerializer.Serialize(p);
            var json=method=="tools/list"?"{\"tools\":[{\"name\":\"call_tool\"}]}":
                method=="initialize"?"{}":Fail?"{\"isError\":true,\"content\":[]}":
                JsonSerializer.Serialize(new{content=new[]{new{type="text",text=JsonSerializer.Serialize(new{returnValue=JsonSerializer.Serialize(new{Ok=true,Placements=Array.Empty<object>()})})}}});
            return Task.FromResult(JsonDocument.Parse(json).RootElement.Clone());
        }
        public void Dispose(){}
    }
}
