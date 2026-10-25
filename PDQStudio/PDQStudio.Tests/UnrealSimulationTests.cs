using System.Text.Json;
using DWM.Shared.Tooling.Cad;
using Microsoft.Data.Sqlite;
using PDQStudio.Services;

public sealed class UnrealSimulationTests
{
    [Fact]
    public void EditMigratesLegacyDatabaseAndPreservesProjectScopeAndPackSelection()
    {
        var folder=Path.Combine(Path.GetTempPath(),"simulation-edit-"+Guid.NewGuid());Directory.CreateDirectory(folder);
        try
        {
            var database=Path.Combine(folder,"test.db");
            using(var db=new SqliteConnection("Data Source="+database+";Pooling=False"))
            {
                db.Open();using var cmd=db.CreateCommand();
                cmd.CommandText="CREATE TABLE Simulations(Id TEXT PRIMARY KEY,ProjectId TEXT NOT NULL,Name TEXT NOT NULL,Description TEXT NOT NULL,UnrealProjectPath TEXT NOT NULL); INSERT INTO Simulations VALUES('sim','project','Original','','');";
                cmd.ExecuteNonQuery();
            }
            var store=new SimulationsStore(database);var record=Assert.Single(store.Load("project"));
            Assert.Empty(record.AssetPackPaths);Assert.Equal(UnrealSimulationSetup.DefaultEndpoint,record.McpEndpoint);
            var projectFile=Path.Combine(folder,"UAV.uproject");
            var pack=Path.Combine(folder,"Factory","Content");
            store.Update(record with{Name="Edited",UnrealProjectPath=projectFile,AssetPackPaths=new[]{pack},McpEndpoint="http://localhost:8001/mcp"});
            var loaded=Assert.Single(new SimulationsStore(database).Load("project"));
            Assert.Equal("Edited",loaded.Name);Assert.Equal(projectFile,loaded.UnrealProjectPath);Assert.Equal(pack,Assert.Single(loaded.AssetPackPaths));
            Assert.Equal("http://localhost:8001/mcp",loaded.McpEndpoint);
            Assert.Throws<InvalidOperationException>(()=>store.Update(loaded with{ProjectId="other"}));
            Assert.Throws<ArgumentException>(()=>store.Update(loaded with{UnrealProjectPath="relative.uproject"}));
            Assert.Throws<ArgumentException>(()=>store.Update(loaded with{McpEndpoint="https://example.com/mcp"}));
            Assert.Equal("Edited",Assert.Single(store.Load("project")).Name);
        }
        finally{Directory.Delete(folder,true);}
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task McpCreationSendsSelectedPacksAndChecksBridgeErrors(bool search)
    {
        using var channel=new Channel(search);using var client=new UnrealFacilityClient(channel);
        await client.ConnectAsync();
        var packs=new[]{@"F:\Packs\Aircraft\Content",@"F:\Packs\Factory\Content"};
        await client.ExecuteProjectAsync("project_create",new{ProjectId="p",SimulationId="s",ProjectName="UAV",Destination=@"F:\New UAV",AssetPackPaths=packs});
        using var outer=JsonDocument.Parse(channel.Last);
        var args=outer.RootElement.GetProperty("arguments");if(search)args=args.GetProperty("arguments");
        using var request=JsonDocument.Parse(args.GetProperty("request_json").GetString()!);
        Assert.Equal("project_create",request.RootElement.GetProperty("Operation").GetString());
        Assert.Equal(packs,request.RootElement.GetProperty("AssetPackPaths").EnumerateArray().Select(p=>p.GetString()));
        channel.Fail=true;
        await Assert.ThrowsAsync<InvalidOperationException>(()=>client.ExecuteProjectAsync("project_create",new{}));
        await Assert.ThrowsAsync<ArgumentException>(async()=>await client.ExecuteProjectAsync("arbitrary_script",new{}));
    }
    private sealed class Channel(bool search):IJsonRpcChannel
    {
        public string Last="";public bool Fail;
        public Task NotifyAsync(string method,object? p,CancellationToken ct)=>Task.CompletedTask;
        public Task<JsonElement> SendAsync(string method,object? p,CancellationToken ct)
        {
            Last=JsonSerializer.Serialize(p);
            var result=method=="initialize"?"{}":method=="tools/list"?
                JsonSerializer.Serialize(new{tools=new[]{new{name=search?"call_tool":"pdquick_facility.PDQuickFacilityTools.execute"}}}):
                JsonSerializer.Serialize(new{content=new[]{new{type="text",text=JsonSerializer.Serialize(new{Ok=!Fail,Error=Fail?"Pack conflict":"",UnrealProjectPath=@"F:\New UAV\UAV.uproject"})}}});
            return Task.FromResult(JsonDocument.Parse(result).RootElement.Clone());
        }
        public void Dispose(){}
    }
}
