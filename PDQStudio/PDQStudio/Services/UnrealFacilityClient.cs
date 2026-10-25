using System.Text.Json;
using DWM.Shared.Tooling.Cad;

namespace PDQStudio.Services;

/// <summary>Calls the bundled, versioned facility tool through Epic's MCP server.</summary>
public sealed class UnrealFacilityClient : IDisposable
{
    private readonly IJsonRpcChannel channel;
    private bool searchMode;
    private string directName = "";
    public UnrealFacilityClient(string endpoint, TimeSpan? timeout = null) : this(CreateChannel(endpoint, timeout)) { }
    public UnrealFacilityClient(IJsonRpcChannel channel) => this.channel = channel;
    private static IJsonRpcChannel CreateChannel(string endpoint, TimeSpan? timeout)
    {
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || !uri.IsLoopback || uri.Scheme != "http") throw new ArgumentException("Use a local HTTP MCP endpoint.");
        return new HttpJsonRpcChannel(uri, timeout: timeout ?? TimeSpan.FromSeconds(60));
    }
    public async Task ConnectAsync()
    {
        await channel.SendAsync("initialize",new { protocolVersion="2024-11-05",capabilities=new {},clientInfo=new {name="PDQuick",version="1.0"}},default);
        await channel.NotifyAsync("notifications/initialized",new {},default);
        string? cursor = null;
        do
        {
            var list=await channel.SendAsync("tools/list", cursor is null ? new {} : (object)new {cursor},default);
            foreach (var tool in list.GetProperty("tools").EnumerateArray())
            {
                var name=tool.GetProperty("name").GetString()!;
                if(name=="call_tool") searchMode=true;
                if(name.Contains("PDQuickFacilityTools",StringComparison.OrdinalIgnoreCase) && name.EndsWith("execute",StringComparison.OrdinalIgnoreCase)) directName=name;
            }
            cursor=list.TryGetProperty("nextCursor",out var next) ? next.GetString() : null;
        } while (!string.IsNullOrEmpty(cursor));
        if (!searchMode && directName.Length==0) throw new InvalidOperationException("PD Quick Facility tool is not available. Install the plugin, restart Unreal, and start Unreal MCP.");
        if (searchMode) Check(await channel.SendAsync("tools/call",new {name="describe_toolset",arguments=new {toolset_name="pdquick_facility.PDQuickFacilityTools"}},default));
    }
    public async Task<JsonElement> ExecuteAsync(string operation, object layout)
    {
        return await ExecuteRequestAsync(new { Operation=operation, Layout=layout });
    }
    public Task<JsonElement> ExecuteProjectAsync(string operation, object arguments)
    {
        if (operation is not ("project_asset_packs" or "project_create")) throw new ArgumentException("Unsupported project operation.");
        var request = JsonSerializer.SerializeToNode(arguments)!.AsObject();
        request["Operation"] = operation;
        return ExecuteRequestAsync(request);
    }
    private async Task<JsonElement> ExecuteRequestAsync(object payload)
    {
        var request = JsonSerializer.Serialize(payload);
        object args = searchMode
            ? new {name="call_tool",arguments=new {toolset_name="pdquick_facility.PDQuickFacilityTools",tool_name="execute",arguments=new {request_json=request}}}
            : new {name=directName,arguments=new {request_json=request}};
        var result=await channel.SendAsync("tools/call",args,default);
        Check(result);
        // UE may wrap primitive return values in {result: ...}; unwrap both JSON and text forms.
        JsonElement value=result.TryGetProperty("structuredContent",out var structured) ? structured : default;
        if(value.ValueKind==JsonValueKind.Undefined && result.TryGetProperty("content",out var content))
            foreach(var part in content.EnumerateArray()) if(part.TryGetProperty("text",out var text)) { value=JsonSerializer.SerializeToElement(text.GetString()); break; }
        for(var i=0;i<5;i++)
        {
            if(value.ValueKind==JsonValueKind.String) { using var doc=JsonDocument.Parse(value.GetString()!); value=doc.RootElement.Clone(); }
            else if(value.ValueKind==JsonValueKind.Object && value.TryGetProperty("result",out var nested)) value=nested;
            else if(value.ValueKind==JsonValueKind.Object && value.TryGetProperty("returnValue",out var returned)) value=returned;
            else break;
        }
        if(value.ValueKind!=JsonValueKind.Object || !value.TryGetProperty("Ok",out var ok) || !ok.GetBoolean())
            throw new InvalidOperationException(value.ToString());
        return value.Clone();
    }
    private static void Check(JsonElement result)
    {
        if(result.TryGetProperty("isError",out var error) && error.GetBoolean()) throw new InvalidOperationException("Unreal: "+result);
    }
    public void Dispose()=>channel.Dispose();
}
