using System.Globalization;
using System.Net;
using System.Text.Json;

namespace DWM.Shared.Integrations;

public sealed record SharePointWorkDetails(string AppId,string ProjectId,string ObjectType,string ObjectId,string Status="Backlog",string Priority="Normal")
{
    public static readonly string[] Statuses=["Backlog","Ready","In Progress","Blocked","Done"];
    public static readonly string[] Priorities=["Low","Normal","High","Critical"];
    public void Validate()
    {
        if(AppId is not ("PDQuick" or "RocketSim")||string.IsNullOrWhiteSpace(ProjectId)||string.IsNullOrWhiteSpace(ObjectType)||string.IsNullOrWhiteSpace(ObjectId))throw new ArgumentException("The engineering object reference is incomplete.");
        if(!Statuses.Contains(Status)||!Priorities.Contains(Priority))throw new ArgumentException("Select a supported backlog status and priority.");
    }
}
public sealed record SharePointBacklogItem(RemoteItem Item,string Description,string TodoistTaskId,string TodoistTaskUrl,string PublicationId="");

public sealed partial class SharePointWorkProvider(HttpClient http,ISharePointTokenSource tokens) : RestWorkProvider(http)
{
    public override IntegrationProvider Kind=>IntegrationProvider.SharePoint;
    protected override Task<string> TokenAsync(CancellationToken ct)=>tokens.GetTokenAsync(false,ct);
    private const string Root="https://graph.microsoft.com/v1.0/";
    private string? siteId;
    public static Uri ValidateSiteUrl(string value)
    {
        if(!Uri.TryCreate(value,UriKind.Absolute,out var uri)||uri.Scheme!="https"||uri.Port!=443||uri.UserInfo.Length>0||
            !uri.Host.EndsWith(".sharepoint.com",StringComparison.OrdinalIgnoreCase)||uri.Query.Length>0||uri.Fragment.Length>0)
            throw new ArgumentException("Enter the HTTPS SharePoint Online site URL, e.g. https://contoso.sharepoint.com/sites/Engineering.");
        var path=uri.AbsolutePath.TrimEnd('/');
        if(path.Length>0&&(!path.StartsWith("/sites/",StringComparison.OrdinalIgnoreCase)&&!path.StartsWith("/teams/",StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Select a SharePoint site URL, not a list, document, or sharing link.");
        if(path.Contains("/_layouts",StringComparison.OrdinalIgnoreCase)||path.Contains("/Lists/",StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Use the site's root URL.");
        return uri;
    }
    private async Task<string> SiteAsync(CancellationToken ct)
    {
        if(siteId!=null)return siteId;
        var uri=ValidateSiteUrl(tokens.Settings.SiteUrl);
        var path=string.Join('/',uri.AbsolutePath.Trim('/').Split('/',StringSplitOptions.RemoveEmptyEntries).Select(x=>E(Uri.UnescapeDataString(x))));
        var j=await RequestAsync(HttpMethod.Get,Root+"sites/"+E(uri.Host)+(path.Length>0?":/"+path:"")+"?$select=id,displayName,webUrl",null,ct);
        var id=j.Text("id");
        if(id.Split(',').Length!=3||!id.Split(',')[0].Equals(uri.Host,StringComparison.OrdinalIgnoreCase))throw new ProviderException("Microsoft returned an unexpected SharePoint site identity.");
        siteId=id;return id;
    }
    public override async Task<Destination> IdentityAsync(CancellationToken ct)
    {
        var me=await RequestAsync(HttpMethod.Get,Root+"me?$select=id,displayName,userPrincipalName",null,ct);
        var id=me.Text("id");if(id.Length==0)throw new ProviderException("Microsoft did not return the signed-in user's identity.");
        var site=await SiteAsync(ct);
        return new(tokens.Settings.TenantId+":"+id+":"+site,me.Text("userPrincipalName",me.Text("displayName"))+" — "+new Uri(tokens.Settings.SiteUrl).Host+new Uri(tokens.Settings.SiteUrl).AbsolutePath);
    }
    public static string Container(string site,string list)=>site+"|"+list;
    private async Task<string> ListPathAsync(string container,CancellationToken ct)
    {
        var parts=container.Split('|');
        if(parts.Length!=2||!Guid.TryParse(parts[1],out var id)||parts[0]!=await SiteAsync(ct))throw new ArgumentException("Select a list from this SharePoint site connection.");
        return Root+"sites/"+E(parts[0])+"/lists/"+id.ToString();
    }
    private async Task<List<JsonElement>> PagesAsync(string url,CancellationToken ct)
    {
        var expected=Uri.UnescapeDataString(new Uri(url).AbsolutePath);var seen=new HashSet<string>();var rows=new List<JsonElement>();
        while(url.Length>0)
        {
            if(!Uri.TryCreate(url,UriKind.Absolute,out var uri)||uri.Scheme!="https"||uri.Host!="graph.microsoft.com"||uri.Port!=443||uri.UserInfo.Length>0||
                Uri.UnescapeDataString(uri.AbsolutePath)!=expected||!seen.Add(url)||seen.Count>100)throw new ProviderException("Microsoft returned an invalid pagination link.");
            var page=await RequestAsync(HttpMethod.Get,url,null,ct);
            rows.AddRange(page.GetProperty("value").EnumerateArray().Select(x=>x.Clone()));
            if(rows.Count>5000)throw new ProviderException("More than 5,000 results. Use a smaller backlog list.");
            url=page.Text("@odata.nextLink");
        }
        return rows;
    }
    public override async Task<IReadOnlyList<Destination>> DestinationsAsync(CancellationToken ct)
    {
        var site=await SiteAsync(ct);
        var rows=await PagesAsync(Root+"sites/"+E(site)+"/lists?$select=id,displayName,list&$top=200",ct);
        return rows.Where(x=>!x.TryGetProperty("list",out var list)||list.Text("template") is "genericList" or "customGrid")
            .Where(x=>Guid.TryParse(x.Text("id"),out _)).Select(x=>new Destination(Container(site,x.Text("id")),x.Text("displayName"))).ToArray();
    }
    private static SharePointBacklogItem Item(JsonElement j,string container)
    {
        var id=j.Text("id");if(id.Length==0)throw new ProviderException("SharePoint returned no item identity.",uncertain:true);
        var fields=j.TryGetProperty("fields",out var f)?f:default;
        var due=fields.Text("DueDate");if(DateTimeOffset.TryParse(due,CultureInfo.InvariantCulture,DateTimeStyles.None,out var date))due=date.ToString("yyyy-MM-dd");
        return new(new(id,container,fields.Text("Title","(untitled backlog item)"),j.Text("webUrl"),fields.Text("Status","Backlog"),due,j.Text("eTag",j.Text("@odata.etag"))),
            fields.Text("Description"),fields.Text("TodoistTaskId"),fields.Text("TodoistTaskUrl"),fields.Text("TodoistPublicationId"));
    }
    public override async Task<IReadOnlyList<RemoteItem>> SearchAsync(string containerId,string query,CancellationToken ct)
    {
        var path=await ListPathAsync(containerId,ct);
        return (await PagesAsync(path+"/items?$expand=fields&$top=200",ct)).Select(x=>Item(x,containerId).Item)
            .Where(x=>x.Title.Contains(query,StringComparison.OrdinalIgnoreCase)).ToArray();
    }
    public async Task<SharePointBacklogItem> GetBacklogAsync(string containerId,string id,CancellationToken ct)=>
        Item(await RequestAsync(HttpMethod.Get,await ListPathAsync(containerId,ct)+"/items/"+E(id)+"?$expand=fields",null,ct),containerId);
    public override async Task<RemoteItem> GetAsync(string containerId,string id,CancellationToken ct)=>(await GetBacklogAsync(containerId,id,ct)).Item;
    public static IReadOnlyList<JsonElement> BacklogColumns=>new object[]
    {
        new {name="Description",text=new {allowMultipleLines=true,textType="plain"}},
        new {name="Status",choice=new {choices=SharePointWorkDetails.Statuses}},
        new {name="Priority",choice=new {choices=SharePointWorkDetails.Priorities}},
        new {name="DueDate",dateTime=new {format="dateOnly"}},
        new {name="PDQApp",text=new {}},new {name="PDQProjectId",text=new {}},new {name="PDQObjectType",text=new {}},new {name="PDQObjectId",text=new {}},
        new {name="PDQOperationId",text=new {},indexed=true,enforceUniqueValues=true},
        new {name="TodoistTaskId",text=new {}},new {name="TodoistTaskUrl",text=new {}},new {name="TodoistPublicationId",text=new {}}
    }.Select(x=>JsonSerializer.SerializeToElement(x)).ToArray();
    private async Task<Dictionary<string,JsonElement>> ColumnsAsync(string path,CancellationToken ct)=>
        (await PagesAsync(path+"/columns?$top=200",ct)).ToDictionary(x=>x.Text("name"),StringComparer.Ordinal);
    private static void ValidateColumn(JsonElement expected,JsonElement actual)
    {
        var name=expected.Text("name");
        if(actual.Text("readOnly").Equals("true",StringComparison.OrdinalIgnoreCase))throw new ProviderException("The SharePoint column '"+name+"' is read-only.");
        foreach(var facet in new[]{"text","choice","dateTime"})
            if(expected.TryGetProperty(facet,out var definition))
            {
                if(!actual.TryGetProperty(facet,out var existing))throw new ProviderException("The SharePoint column '"+name+"' has an incompatible type.");
                if(facet=="choice" && definition.GetProperty("choices").EnumerateArray().Any(c=>!existing.GetProperty("choices").EnumerateArray().Any(x=>x.GetString()==c.GetString())))
                    throw new ProviderException("The SharePoint choices in '"+name+"' do not include the backlog values. Update the column in SharePoint.");
            }
        if(name=="PDQOperationId"&&(actual.Text("indexed")!="True"&&actual.Text("indexed")!="true"||actual.Text("enforceUniqueValues")!="True"&&actual.Text("enforceUniqueValues")!="true"))
            throw new ProviderException("PDQOperationId must be indexed and enforce unique values before creating items.");
    }
    public async Task PrepareBacklogColumnsAsync(string container,CancellationToken ct)
    {
        var path=await ListPathAsync(container,ct);var existing=await ColumnsAsync(path,ct);
        foreach(var column in BacklogColumns)if(existing.TryGetValue(column.Text("name"),out var actual))ValidateColumn(column,actual);
        foreach(var column in BacklogColumns)
            if(!existing.ContainsKey(column.Text("name")))await RequestAsync(HttpMethod.Post,path+"/columns",column,ct);
        await RequireSchemaAsync(path,ct);
    }
    private async Task RequireSchemaAsync(string path,CancellationToken ct)
    {
        var columns=await ColumnsAsync(path,ct);
        foreach(var column in BacklogColumns)
        {
            if(!columns.TryGetValue(column.Text("name"),out var actual))throw new ProviderException("Prepare the backlog columns first. Missing: "+column.Text("name"));
            ValidateColumn(column,actual);
        }
    }
    public override async Task<RemoteItem> CreateAsync(CreateWork work,string operationId,CancellationToken ct)
    {
        work.Validate(Kind);if(!Guid.TryParse(operationId,out var operation))throw new ArgumentException("Use a durable GUID for the create operation.");
        var path=await ListPathAsync(work.ContainerId,ct);await RequireSchemaAsync(path,ct);
        var filter="fields/PDQOperationId eq '"+operation.ToString("N")+"'";
        async Task<RemoteItem?> Find()
        {
            var rows=await PagesAsync(path+"/items?$expand=fields&$filter="+E(filter)+"&$top=2",ct);
            if(rows.Count>1)throw new ProviderException("Duplicate operation IDs exist in the SharePoint backlog.");
            if(rows.Count==0)return null;
            var fields=rows[0].GetProperty("fields");var origin=work.SharePoint!;
            if(fields.Text("PDQApp")!=origin.AppId||fields.Text("PDQProjectId")!=origin.ProjectId||fields.Text("PDQObjectId")!=origin.ObjectId||fields.Text("PDQObjectType")!=origin.ObjectType)
                throw new ProviderException("The SharePoint operation ID belongs to another engineering object.");
            return Item(rows[0],work.ContainerId).Item;
        }
        var prior=await Find();if(prior!=null)return prior;
        var details=work.SharePoint!;
        var data=new Dictionary<string,object>{["Title"]=work.Title,["Description"]=work.Description,["Status"]=details.Status,["Priority"]=details.Priority,
            ["PDQApp"]=details.AppId,["PDQProjectId"]=details.ProjectId,["PDQObjectType"]=details.ObjectType,["PDQObjectId"]=details.ObjectId,["PDQOperationId"]=operation.ToString("N")};
        if(work.DueDate!=null)data["DueDate"]=work.DueDate+"T00:00:00Z";
        try
        {
            var created=await RequestAsync(HttpMethod.Post,path+"/items",new {fields=data},ct);
            // Follow the returned ID if Graph omitted expanded fields, so the displayed title/status is authoritative.
            return created.TryGetProperty("fields",out _)?Item(created,work.ContainerId).Item:await GetAsync(work.ContainerId,created.Text("id"),ct);
        }
        catch(ProviderException e)when(e.StatusCode==409){return await Find()??throw new ProviderException("SharePoint rejected a duplicate operation; inspect the backlog before retrying.",uncertain:true);}
    }
    public async Task<SharePointBacklogItem> ClaimPublicationAsync(SharePointBacklogItem original,string operationId,CancellationToken ct)
    {
        if(original.PublicationId==operationId)return original;
        if(original.PublicationId.Length>0)throw new ProviderException("Another publication already owns this backlog item. Resolve its pending Todoist task before publishing again.");
        if(original.Item.Version.Length==0)throw new ProviderException("Refresh the backlog item's version before publishing.");
        var path=await ListPathAsync(original.Item.ContainerId,ct);await RequireSchemaAsync(path,ct);
        try{await RequestAsync(HttpMethod.Patch,path+"/items/"+E(original.Item.Id)+"/fields",new Dictionary<string,string>{{"TodoistPublicationId",operationId}},ct,headers:new Dictionary<string,string>{{"If-Match",original.Item.Version}});}
        catch(ProviderException e)when(e.StatusCode==412){throw new ProviderException("The SharePoint item changed or another app claimed it. Refresh before publishing.");}
        return await GetBacklogAsync(original.Item.ContainerId,original.Item.Id,ct);
    }
    public async Task<RemoteItem> SetTodoistFieldsAsync(SharePointBacklogItem original,RemoteItem task,bool updateCompletion,CancellationToken ct)
    {
        if(original.Item.Version.Length==0)throw new ProviderException("Refresh this backlog item to get its version before updating it.");
        if(original.TodoistTaskId.Length>0&&original.TodoistTaskId!=task.Id)throw new ProviderException("This backlog item is linked to a different Todoist task. No fields were overwritten.");
        var path=await ListPathAsync(original.Item.ContainerId,ct);await RequireSchemaAsync(path,ct);
        var fields=new Dictionary<string,object>{["TodoistTaskId"]=task.Id,["TodoistTaskUrl"]=task.Url};
        if(updateCompletion)
        {
            if(task.Status=="Complete")fields["Status"]="Done";
            else if(original.Item.Status=="Done")fields["Status"]="Ready";
        }
        try {await RequestAsync(HttpMethod.Patch,path+"/items/"+E(original.Item.Id)+"/fields",fields,ct,headers:new Dictionary<string,string>{{"If-Match",original.Item.Version}});}
        catch(ProviderException e)when(e.StatusCode==412){throw new ProviderException("The SharePoint item changed during this action. Refresh and review it before retrying.");}
        return await GetAsync(original.Item.ContainerId,original.Item.Id,ct);
    }
}
