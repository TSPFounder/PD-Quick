using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace DWM.Shared.Integrations;

public abstract class RestWorkProvider(HttpClient http) : IWorkProvider
{
    protected HttpClient Http {get;}=http;
    public abstract IntegrationProvider Kind {get;}
    protected abstract Task<string> TokenAsync(CancellationToken ct);
    protected async Task<JsonElement> RequestAsync(HttpMethod method,string url,object? body,CancellationToken ct,string? requestId=null,IReadOnlyDictionary<string,string>? headers=null)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(60));ct=timeout.Token;
        using var request=new HttpRequestMessage(method,url);
        request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",await TokenAsync(ct));
        if(requestId!=null) request.Headers.Add("X-Request-Id",requestId);
        if(headers!=null)foreach(var header in headers)request.Headers.Add(header.Key,header.Value);
        if(body!=null) request.Content=body is HttpContent content ? content : JsonContent.Create(body);
        using var response=await Http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,ct);
        if(response.StatusCode==HttpStatusCode.NotFound) throw new ProviderException("The linked item was deleted or is no longer accessible.",statusCode:404);
        if(response.StatusCode==HttpStatusCode.Unauthorized || response.StatusCode==HttpStatusCode.Forbidden) throw new ProviderException("Access expired or permission was denied. Reconnect the account and check destination permissions.",statusCode:(int)response.StatusCode);
        if((int)response.StatusCode==429)
        {
            var delay=response.Headers.RetryAfter?.Delta ?? (response.Headers.RetryAfter?.Date is {} date?date-DateTimeOffset.UtcNow:TimeSpan.FromMinutes(1));
            if(delay<TimeSpan.FromSeconds(1))delay=TimeSpan.FromSeconds(1);
            throw new ProviderException("The service is rate limiting requests. Wait before retrying.",retryable:true,retryAfter:delay);
        }
        if(!response.IsSuccessStatusCode) throw new ProviderException($"{Kind} returned HTTP {(int)response.StatusCode}.",uncertain:method==HttpMethod.Post && (int)response.StatusCode>=500,statusCode:(int)response.StatusCode);
        const int maximumBytes=4*1024*1024;
        if(response.Content.Headers.ContentLength>maximumBytes)throw new ProviderException("The service response is too large.",uncertain:method==HttpMethod.Post);
        await using var stream=await response.Content.ReadAsStreamAsync(ct);using var buffer=new MemoryStream();var block=new byte[8192];int read;
        while((read=await stream.ReadAsync(block,ct))>0)
        {if(buffer.Length+read>maximumBytes)throw new ProviderException("The service response is too large.",uncertain:method==HttpMethod.Post);buffer.Write(block,0,read);}
        using var doc=JsonDocument.Parse(buffer.ToArray()); return doc.RootElement.Clone();
    }
    public abstract Task<Destination> IdentityAsync(CancellationToken ct);
    public abstract Task<IReadOnlyList<Destination>> DestinationsAsync(CancellationToken ct);
    public abstract Task<IReadOnlyList<RemoteItem>> SearchAsync(string containerId,string query,CancellationToken ct);
    public abstract Task<RemoteItem> GetAsync(string containerId,string id,CancellationToken ct);
    public abstract Task<RemoteItem> CreateAsync(CreateWork work,string operationId,CancellationToken ct);
    public virtual ValueTask DisposeAsync()=>ValueTask.CompletedTask;
    protected static string E(string value)=>Uri.EscapeDataString(value);
}
public sealed class TodoistWorkProvider(HttpClient http,string token) : RestWorkProvider(http)
{
    public override IntegrationProvider Kind=>IntegrationProvider.Todoist;
    protected override Task<string> TokenAsync(CancellationToken ct)=>Task.FromResult(token);
    private const string Root="https://api.todoist.com/api/v1/";
    public override async Task<Destination> IdentityAsync(CancellationToken ct)
    { var j=await RequestAsync(HttpMethod.Get,Root+"user",null,ct); return new(j.Text("id"),j.Text("email",j.Text("full_name"))); }
    private async Task<List<JsonElement>> PagesAsync(string path,CancellationToken ct)
    {
        var result=new List<JsonElement>(); string? cursor=null;
        do
        {
            var j=await RequestAsync(HttpMethod.Get,Root+path+(path.Contains('?')?"&":"?")+"limit=200"+(cursor==null?"":"&cursor="+E(cursor)),null,ct);
            result.AddRange((j.ValueKind==JsonValueKind.Array?j:j.GetProperty("results")).EnumerateArray().Select(x=>x.Clone()));
            cursor=j.ValueKind==JsonValueKind.Object?j.Text("next_cursor"):"";
            if(result.Count>10000) throw new ProviderException("Too many results. Select a smaller project.");
        }while(!string.IsNullOrEmpty(cursor)); return result;
    }
    public override async Task<IReadOnlyList<Destination>> DestinationsAsync(CancellationToken ct)=>
        (await PagesAsync("projects",ct)).Select(j=>new Destination(j.Text("id"),j.Text("name"))).ToArray();
    private static RemoteItem Item(JsonElement j)=>new(j.Text("id"),j.Text("project_id"),j.Text("content"),j.Text("url","https://app.todoist.com/app/task/"+j.Text("id")),
        j.Text("checked").Equals("true",StringComparison.OrdinalIgnoreCase) || j.Text("is_completed").Equals("true",StringComparison.OrdinalIgnoreCase) ? "Complete":"Active",
        j.TryGetProperty("due",out var due)&&due.ValueKind==JsonValueKind.Object?due.Text("date"):"",j.Text("updated_at"));
    public override async Task<IReadOnlyList<RemoteItem>> SearchAsync(string containerId,string query,CancellationToken ct)=>
        (await PagesAsync("tasks?project_id="+E(containerId),ct)).Select(Item).Where(i=>i.Title.Contains(query,StringComparison.OrdinalIgnoreCase)).ToArray();
    public override async Task<RemoteItem> GetAsync(string containerId,string id,CancellationToken ct)=>Item(await RequestAsync(HttpMethod.Get,Root+"tasks/"+E(id),null,ct));
    public override async Task<RemoteItem> CreateAsync(CreateWork work,string operationId,CancellationToken ct)
    {
        work.Validate(Kind);
        var body=new Dictionary<string,object> { ["content"]=work.Title,["description"]=work.Description,["project_id"]=work.ContainerId };
        if(work.DueDate!=null) body["due_date"]=work.DueDate;
        return Item(await RequestAsync(HttpMethod.Post,Root+"tasks",body,ct,operationId));
    }
}
public sealed class GoogleCalendarWorkProvider(HttpClient http,ISecretStore secrets,string credentialKey) : RestWorkProvider(http)
{
    public override IntegrationProvider Kind=>IntegrationProvider.GoogleCalendar;
    private readonly SemaphoreSlim tokenLock=new(1,1);
    protected override async Task<string> TokenAsync(CancellationToken ct)
    {
        await tokenLock.WaitAsync(ct);
        try
        {
            var value=secrets.Read(credentialKey)??throw new ProviderException("Connect Google Calendar first.");
            var token=IntegrationJson.Read<GoogleCredentials>(value);
            if(token.ExpiresUtc>DateTimeOffset.UtcNow.AddMinutes(1)) return token.AccessToken;
            if(token.RefreshToken.Length==0) throw new ProviderException("Google did not grant offline access. Reconnect the account.");
            var body=new Dictionary<string,string>{["client_id"]=token.ClientId,["refresh_token"]=token.RefreshToken,["grant_type"]="refresh_token"};
            if(token.ClientSecret.Length>0) body["client_secret"]=token.ClientSecret;
            using var response=await Http.PostAsync("https://oauth2.googleapis.com/token",new FormUrlEncodedContent(body),ct);
            if(!response.IsSuccessStatusCode) throw new ProviderException("Google access could not be refreshed. Reconnect the account.");
            using var doc=JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct)); var j=doc.RootElement;
            token=token with {AccessToken=j.Text("access_token"),RefreshToken=j.Text("refresh_token",token.RefreshToken),ExpiresUtc=DateTimeOffset.UtcNow.AddSeconds(j.GetProperty("expires_in").GetInt32())};
            secrets.Write(credentialKey,IntegrationJson.Serialize(token)); return token.AccessToken;
        }
        finally {tokenLock.Release();}
    }
    private const string Root="https://www.googleapis.com/calendar/v3/";
    public override async Task<Destination> IdentityAsync(CancellationToken ct)
    { var j=await RequestAsync(HttpMethod.Get,Root+"users/me/calendarList/primary",null,ct); return new(j.Text("id"),j.Text("id")); }
    public override async Task<IReadOnlyList<Destination>> DestinationsAsync(CancellationToken ct)
    {
        var result=new List<Destination>(); string page="";
        do
        {
            var j=await RequestAsync(HttpMethod.Get,Root+"users/me/calendarList?minAccessRole=writer&maxResults=250"+(page.Length==0?"":"&pageToken="+E(page)),null,ct);
            result.AddRange(j.GetProperty("items").EnumerateArray().Select(x=>new Destination(x.Text("id"),x.Text("summary")))); page=j.Text("nextPageToken");
        }while(page.Length>0); return result;
    }
    private static RemoteItem Item(JsonElement j,string container)=>new(j.Text("id"),container,j.Text("summary","(untitled event)"),j.Text("htmlLink"),j.Text("status"),
        j.TryGetProperty("start",out var start)?start.Text("dateTime",start.Text("date")):"",j.Text("etag"));
    public override async Task<IReadOnlyList<RemoteItem>> SearchAsync(string containerId,string query,CancellationToken ct)
    {
        var result=new List<RemoteItem>(); var page="";
        do
        {
            var j=await RequestAsync(HttpMethod.Get,Root+"calendars/"+E(containerId)+"/events?singleEvents=true&orderBy=startTime&maxResults=250&timeMin="+
                E(DateTimeOffset.UtcNow.AddDays(-30).ToString("O"))+"&timeMax="+E(DateTimeOffset.UtcNow.AddYears(1).ToString("O"))+"&q="+E(query)+(page.Length==0?"":"&pageToken="+E(page)),null,ct);
            if(j.TryGetProperty("items",out var items)) result.AddRange(items.EnumerateArray().Select(x=>Item(x,containerId)));
            page=j.Text("nextPageToken"); if(result.Count>3000) break;
        }while(page.Length>0); return result;
    }
    public override async Task<RemoteItem> GetAsync(string containerId,string id,CancellationToken ct)=>
        Item(await RequestAsync(HttpMethod.Get,Root+"calendars/"+E(containerId)+"/events/"+E(id),null,ct),containerId);
    public static object EventBody(CreateWork work,string operationId)
    {
        work.Validate(IntegrationProvider.GoogleCalendar);
        object start=work.AllDay?new {date=work.Start!.Value.ToString("yyyy-MM-dd")}:(object)new {dateTime=work.Start!.Value.ToString("O")};
        object end=work.AllDay?new {date=work.End!.Value.ToString("yyyy-MM-dd")}:(object)new {dateTime=work.End!.Value.ToString("O")};
        return new {id=operationId,summary=work.Title,description=work.Description,start,end,reminders=new {useDefault=true},extendedProperties=new { @private=new {engineeringOperation=operationId} }};
    }
    public override async Task<RemoteItem> CreateAsync(CreateWork work,string operationId,CancellationToken ct)
    {
        // A deterministic legal event ID lets a user reconcile a lost response without another event.
        try { return await GetAsync(work.ContainerId,operationId,ct); }
        catch(ProviderException e) when(e.Message.Contains("deleted or is no longer accessible")) { }
        var j=await RequestAsync(HttpMethod.Post,Root+"calendars/"+E(work.ContainerId)+"/events?sendUpdates=none",EventBody(work,operationId),ct);
        return Item(j,work.ContainerId);
    }
}
