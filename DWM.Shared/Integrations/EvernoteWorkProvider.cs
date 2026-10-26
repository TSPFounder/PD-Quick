using System.Text.Json;
using ModelContextProtocol.Authentication;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace DWM.Shared.Integrations;

public interface IEvernoteToolSession : IAsyncDisposable
{
    Task<IReadOnlyDictionary<string,JsonElement>> SchemasAsync(CancellationToken ct);
    Task<JsonElement> CallAsync(string name,IReadOnlyDictionary<string,object?> arguments,CancellationToken ct);
}

/// <summary>Official MCP SDK; calls only this allowlist, never interprets note text as instructions.</summary>
public sealed partial class EvernoteWorkProvider(ISecretStore secrets,string key,string connectionLabel,bool allowSignIn=false,IEvernoteToolSession? session=null) : IWorkProvider
{
    private McpClient? client;
    private IReadOnlyDictionary<string,JsonElement>? schemas;
    private readonly SemaphoreSlim gate=new(1,1);
    public IntegrationProvider Kind=>IntegrationProvider.Evernote;
    private async Task ConnectAsync(CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            if(schemas!=null) return;
            if(session!=null) {schemas=await session.SchemasAsync(ct);return;}
            var stored=secrets.Read(key+"/redirect");
            var redirect=stored==null?BrowserAuthorization.NewRedirect():new Uri(stored);
            if(stored==null) secrets.Write(key+"/redirect",redirect.AbsoluteUri);
            var transport=new HttpClientTransport(new HttpClientTransportOptions
            {
                Endpoint=new Uri("https://mcp.evernote.com/mcp"),
                OAuth=new ClientOAuthOptions
                {
                    RedirectUri=redirect, TokenCache=new ProtectedTokenCache(secrets,key),
                    DynamicClientRegistration=new DynamicClientRegistrationOptions {ClientName=connectionLabel},
                    AuthorizationCallbackHandler=async (context,cancel)=>
                    {
                        if(!allowSignIn) throw new ProviderException("Evernote needs authorization. Use Connect to sign in again.");
                        var response=await BrowserAuthorization.ReceiveAsync(context.AuthorizationUri,context.RedirectUri,cancel);
                        if(response.ContainsKey("error")) throw new ProviderException("Evernote authorization was declined.");
                        return new AuthorizationResult {Code=response.GetValueOrDefault("code"),State=response.GetValueOrDefault("state"),Iss=response.GetValueOrDefault("iss")};
                    }
                }
            });
            try
            {
                client=await McpClient.CreateAsync(transport,cancellationToken:ct);
                schemas=(await client.ListToolsAsync(cancellationToken:ct)).ToDictionary(t=>t.Name,t=>JsonSerializer.SerializeToElement(t.JsonSchema));
            }
            catch { if(client!=null) await client.DisposeAsync(); else await transport.DisposeAsync(); client=null; throw; }
        }
        finally {gate.Release();}
    }
    private async Task<JsonElement> CallAsync(string toolName,Dictionary<string,object?> args,CancellationToken ct)
    {
        if(toolName is not ("search_notebooks" or "search_notes" or "get_note" or "create_note" or "start_attachment_upload" or "finalize_attachment")) throw new ArgumentException("Unsupported Evernote action.");
        await ConnectAsync(ct);
        if(!schemas!.ContainsKey(toolName)) throw new ProviderException($"Evernote does not expose {toolName} for this account.");
        if(session!=null)return await session.CallAsync(toolName,args,ct);
        var result=await client!.CallToolAsync(toolName,args,cancellationToken:ct);
        if(result.IsError==true) throw new ProviderException("Evernote could not perform the requested action. Check the account, notebook, and supported fields.",uncertain:toolName=="create_note");
        if(result.StructuredContent is {} content) return JsonSerializer.SerializeToElement(content);
        var text=string.Join("\n",result.Content.OfType<TextContentBlock>().Select(x=>x.Text));
        if(text.Length>4*1024*1024)throw new ProviderException("Evernote returned too much content.",uncertain:toolName=="create_note");
        try { using var doc=JsonDocument.Parse(text); return doc.RootElement.Clone(); }
        catch(JsonException) { throw new ProviderException("Evernote returned an unsupported result format. No local result was assumed.",uncertain:toolName=="create_note"); }
    }
    private async Task<Dictionary<string,object?>> ArgsAsync(string toolName,IEnumerable<(string[] Names,object? Value)> fields,CancellationToken ct)
    {
        await ConnectAsync(ct);
        if(!schemas!.TryGetValue(toolName,out var schema))throw new ProviderException($"Evernote does not expose {toolName}.");
        var result=new Dictionary<string,object?>();
        if(!schema.TryGetProperty("properties",out var properties)) throw new ProviderException("Evernote tool has no supported input schema.");
        foreach(var (names,value) in fields)
            foreach(var name in names) if(properties.TryGetProperty(name,out _)) { if(value!=null) result[name]=value; break; }
        if(schema.TryGetProperty("required",out var required))
            foreach(var field in required.EnumerateArray()) if(!result.ContainsKey(field.GetString()!))
                throw new ProviderException($"Evernote requires the unsupported field '{field.GetString()}'. This action is unavailable for the current server schema.");
        return result;
    }
    private static JsonElement Unwrap(JsonElement j)
    {
        for(var i=0;i<4;i++)
        {
            if(j.ValueKind==JsonValueKind.Object && (j.TryGetProperty("result",out var value)||j.TryGetProperty("data",out value)||j.TryGetProperty("note",out value))) j=value;
            else break;
        }
        return j;
    }
    private static IEnumerable<JsonElement> Rows(JsonElement j,string property)
    {
        j=Unwrap(j);
        if(j.ValueKind==JsonValueKind.Array) return j.EnumerateArray().Select(x=>x.Clone()).ToArray();
        if(j.ValueKind==JsonValueKind.Object && (j.TryGetProperty(property,out var rows)||j.TryGetProperty("items",out rows)||j.TryGetProperty("results",out rows)) && rows.ValueKind==JsonValueKind.Array)
            return rows.EnumerateArray().Select(x=>x.Clone()).ToArray();
        throw new ProviderException("Evernote returned an unsupported list format.");
    }
    private static RemoteItem Item(JsonElement value,string container)
    {
        var j=Unwrap(value); var id=j.Text("guid",j.Text("id",j.Text("note_id")));
        if(id.Length==0) throw new ProviderException("Evernote returned no note identity; inspect the account before creating another note.",uncertain:true);
        return new(id,j.Text("notebookGuid",j.Text("notebook_id",container)),j.Text("title"),j.Text("url","https://www.evernote.com/client/web#?n="+Uri.EscapeDataString(id)),"Note","",j.Text("updated"));
    }
    public async Task<Destination> IdentityAsync(CancellationToken ct)
    {
        await ConnectAsync(ct);
        // MCP exposes notebooks, not a trustworthy account ID. Give every new connection a distinct identity.
        return new(key,connectionLabel+" (Evernote connection)");
    }
    public async Task<IReadOnlyList<Destination>> DestinationsAsync(CancellationToken ct)
    {
        var args=await ArgsAsync("search_notebooks",[(new[]{"query","name"},"")],ct);
        var j=await CallAsync("search_notebooks",args,ct);
        return Rows(j,"notebooks").Select(x=>new Destination(x.Text("guid",x.Text("id",x.Text("notebook_id"))),x.Text("name"))).Where(x=>x.Id.Length>0).ToArray();
    }
    public async Task<IReadOnlyList<RemoteItem>> SearchAsync(string containerId,string query,CancellationToken ct)
    {
        var args=await ArgsAsync("search_notes",[(new[]{"query","search_query"},query),(new[]{"notebook_id","notebook_guid","notebookGuid"},containerId)],ct);
        return Rows(await CallAsync("search_notes",args,ct),"notes").Select(x=>Item(x,containerId)).ToArray();
    }
    public async Task<RemoteItem> GetAsync(string containerId,string id,CancellationToken ct)=>
        Item(await CallAsync("get_note",await ArgsAsync("get_note",[(new[]{"note_id","guid","note_guid","noteGuid"},id)],ct),ct),containerId);
    public async Task<RemoteItem> CreateAsync(CreateWork work,string operationId,CancellationToken ct)
    {
        work.Validate(Kind);
        var args=await ArgsAsync("create_note",[(new[]{"title"},work.Title),(new[]{"content","body"},work.Description+"\nOperation: "+operationId),
            (new[]{"notebook_id","notebook_guid","notebookGuid"},work.ContainerId)],ct);
        if(!args.Keys.Any(k=>k is "notebook_id" or "notebook_guid" or "notebookGuid")) throw new ProviderException("Evernote does not support an explicit destination notebook with this schema. Creation is disabled.");
        return Item(await CallAsync("create_note",args,ct),work.ContainerId);
    }
    public async ValueTask DisposeAsync() {if(client!=null) await client.DisposeAsync();if(session!=null)await session.DisposeAsync();gate.Dispose();}
    private sealed class ProtectedTokenCache(ISecretStore secrets,string key) : ITokenCache
    {
        private readonly object sync=new();
        public ValueTask StoreTokensAsync(TokenContainer tokens,CancellationToken ct)
        { lock(sync) secrets.Write(key,IntegrationJson.Serialize(tokens)); return ValueTask.CompletedTask; }
        public ValueTask<TokenContainer?> GetTokensAsync(CancellationToken ct)
        { lock(sync) {var value=secrets.Read(key); return ValueTask.FromResult(value==null?null:IntegrationJson.Read<TokenContainer>(value));} }
    }
}
