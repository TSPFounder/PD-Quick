using System.Net;
using System.Text;
using System.Text.Json;
using DWM.Shared.Integrations;

namespace PDQStudio.Tests;

public sealed class SharePointAdapterTests
{
    [Fact] public void ProviderValuesRemainCompatibleWithSavedDatabases()
    {Assert.Equal(0,(int)IntegrationProvider.Todoist);Assert.Equal(1,(int)IntegrationProvider.GoogleCalendar);Assert.Equal(2,(int)IntegrationProvider.Evernote);Assert.Equal(3,(int)IntegrationProvider.SharePoint);}
    [Theory]
    [InlineData("http://tenant.sharepoint.com/sites/Engineering")]
    [InlineData("https://tenant.sharepoint.com.evil.test/sites/Engineering")]
    [InlineData("https://user@tenant.sharepoint.com/sites/Engineering")]
    [InlineData("https://tenant.sharepoint.com/sites/Engineering?token=private")]
    [InlineData("https://tenant.sharepoint.com/sites/Engineering/Lists/Backlog")]
    [InlineData("https://tenant.sharepoint.com/sites/Engineering/_layouts/15/view.aspx")]
    [InlineData("https://tenant.sharepoint.com:444/sites/Engineering")]
    public void SiteConfigurationRejectsUntrustedOrNonSiteUrls(string url)=>Assert.Throws<ArgumentException>(()=>SharePointWorkProvider.ValidateSiteUrl(url));
    [Fact] public void MicrosoftAuthenticationUsesSelectedSitePermissions()
    {Assert.Contains("https://graph.microsoft.com/Sites.Selected",SharePointTokenSource.Scopes);Assert.DoesNotContain(SharePointTokenSource.Scopes,s=>s.Contains("ReadWrite.All"));new SharePointConnectionSettings(Graph.Tenant,Graph.Client,Graph.SiteUrl).Validate();}
    [Fact] public async Task GenericAndCustomGridListsAreOfferedButDocumentLibrariesAreExcluded()
    {using var f=new Fixture();var destinations=await f.Provider.DestinationsAsync(default);Assert.Equal(new[] { "Backlog", "Engineering Tasks" }, destinations.Select(x=>x.Name));Assert.Equal(Graph.Container,destinations[0].Id);Assert.StartsWith(Graph.SiteId+"|",destinations[1].Id);Assert.All(f.Gateway.Requests,r=>Assert.Equal("Bearer test-token",r.Authorization));}
    [Fact] public async Task PaginationCannotForwardTokensToAnotherHost()
    {using var f=new Fixture();f.Gateway.NextLink="https://evil.test/steal";await Assert.ThrowsAsync<ProviderException>(()=>f.Provider.DestinationsAsync(default));Assert.Equal(1,f.Gateway.ListReads);}
    [Fact] public async Task PaginationCannotSwitchToAnotherGraphCollection()
    {using var f=new Fixture();f.Gateway.NextLink="https://graph.microsoft.com/v1.0/users";await Assert.ThrowsAsync<ProviderException>(()=>f.Provider.DestinationsAsync(default));Assert.Equal(1,f.Gateway.ListReads);}
    [Fact] public async Task AListFromAnotherSiteIsRejected()
    {using var f=new Fixture();await Assert.ThrowsAsync<ArgumentException>(()=>f.Provider.SearchAsync("another-site|"+Graph.ListId,"",default));Assert.DoesNotContain(f.Gateway.Requests,r=>r.Path.Contains("another-site"));}
    [Fact] public async Task SearchAndGetReadStatusDatesAndVersion()
    {using var f=new Fixture();f.Gateway.Fields["Title"]="Wing review";f.Gateway.Fields["DueDate"]="2026-11-01T00:00:00Z";var item=Assert.Single(await f.Provider.SearchAsync(Graph.Container,"wing",default));Assert.Equal("2026-11-01",item.When);Assert.Equal("\"1\"",item.Version);Assert.Equal("Backlog",(await f.Provider.GetAsync(Graph.Container,"1",default)).Status);}
    [Fact] public async Task CreationRequiresPreparedColumnsBeforeAnyWrite()
    {using var f=new Fixture();f.Gateway.Columns.Clear();await Assert.ThrowsAsync<ProviderException>(()=>f.Provider.CreateAsync(Work(),Guid.NewGuid().ToString("N"),default));Assert.DoesNotContain(f.Gateway.Requests,r=>r.Method==HttpMethod.Post);}
    [Fact] public async Task PreparationAddsOnlyMissingColumnsAndRequiresUniqueOperationIds()
    {using var f=new Fixture();f.Gateway.Columns.Clear();await f.Provider.PrepareBacklogColumnsAsync(Graph.Container,default);Assert.Equal(SharePointWorkProvider.BacklogColumns.Count,f.Gateway.Columns.Count);Assert.True(f.Gateway.Columns.Single(x=>x.Text("name")=="PDQOperationId").GetProperty("enforceUniqueValues").GetBoolean());var count=f.Gateway.Requests.Count(r=>r.Method==HttpMethod.Post);await f.Provider.PrepareBacklogColumnsAsync(Graph.Container,default);Assert.Equal(count,f.Gateway.Requests.Count(r=>r.Method==HttpMethod.Post));}
    [Fact] public async Task ExistingIncompatibleColumnsAreNeverOverwritten()
    {using var f=new Fixture();f.Gateway.Columns.RemoveAll(x=>x.Text("name")=="Status");f.Gateway.Columns.Add(JsonSerializer.SerializeToElement(new{name="Status",number=new{}}));await Assert.ThrowsAsync<ProviderException>(()=>f.Provider.PrepareBacklogColumnsAsync(Graph.Container,default));Assert.DoesNotContain(f.Gateway.Requests,r=>r.Method!=HttpMethod.Get);}
    [Fact] public async Task CreationStoresOriginStatusPriorityDueDateAndOperationIdentity()
    {using var f=new Fixture();f.Gateway.Fields.Clear();var op=Guid.NewGuid().ToString("N");var item=await f.Provider.CreateAsync(Work() with{DueDate="2026-11-01"},op,default);Assert.Equal("Review wing",item.Title);Assert.Equal(op,f.Gateway.Fields["PDQOperationId"]);Assert.Equal("PDQuick",f.Gateway.Fields["PDQApp"]);Assert.Equal("s",f.Gateway.Fields["PDQObjectId"]);Assert.Equal("2026-11-01T00:00:00Z",f.Gateway.Fields["DueDate"]);Assert.Equal(1,f.Gateway.ItemCreates);}
    [Fact] public async Task RetryingACreateReusesTheExistingCloudItem()
    {using var f=new Fixture();f.Gateway.Fields.Clear();var op=Guid.NewGuid().ToString("N");var first=await f.Provider.CreateAsync(Work(),op,default);var second=await f.Provider.CreateAsync(Work(),op,default);Assert.Equal(first.Id,second.Id);Assert.Equal(1,f.Gateway.ItemCreates);}
    [Fact] public async Task ACreateConflictIsReconciledByOperationId()
    {using var f=new Fixture();f.Gateway.Fields.Clear();f.Gateway.CreateConflict=true;var item=await f.Provider.CreateAsync(Work(),Guid.NewGuid().ToString("N"),default);Assert.Equal("1",item.Id);Assert.Equal(1,f.Gateway.ItemCreates);}
    [Fact] public async Task OperationIdsCannotCrossEngineeringObjects()
    {using var f=new Fixture();f.Gateway.Fields["PDQOperationId"]="existing";f.Gateway.Fields["PDQApp"]="RocketSim";await Assert.ThrowsAsync<ProviderException>(()=>f.Provider.CreateAsync(Work(),Guid.NewGuid().ToString("N"),default));Assert.Equal(0,f.Gateway.ItemCreates);}
    [Fact] public async Task ConditionalWritesDoNotOverwriteAnEditedItem()
    {using var f=new Fixture();var original=await f.Provider.GetBacklogAsync(Graph.Container,"1",default);f.Gateway.FailPatch=true;await Assert.ThrowsAsync<ProviderException>(()=>f.Provider.SetTodoistFieldsAsync(original,f.Todoist.Item,false,default));Assert.False(f.Gateway.Fields.ContainsKey("TodoistTaskId"));Assert.Equal("\"1\"",f.Gateway.Requests.Last(r=>r.Method==HttpMethod.Patch).IfMatch);}
    [Fact] public async Task PublicationWritesTaskIdsAndCanBeRepeatedWithoutAnotherTask()
    {using var f=new Fixture();var sync=new SharePointBacklogSync(f.Store);await sync.PublishAsync(f.Source,f.Target,new("todoist-project","Work"),f.Provider,f.Todoist,default);await sync.PublishAsync(f.Source,f.Target,new("todoist-project","Work"),f.Provider,f.Todoist,default);Assert.Equal(1,f.Todoist.Creates);Assert.Equal("task-1",f.Gateway.Fields["TodoistTaskId"]);Assert.Equal("Complete",f.Store.Publication(f.Source)!.Operation.State);Assert.Empty(f.Store.Pending("p"));}
    [Fact] public async Task AFailedSharePointWriteAfterTaskCreationDoesNotDuplicateTheTask()
    {using var f=new Fixture();f.Gateway.FailPatch=true;var sync=new SharePointBacklogSync(f.Store);await Assert.ThrowsAsync<ProviderException>(()=>sync.PublishAsync(f.Source,f.Target,new("todoist-project","Work"),f.Provider,f.Todoist,default));await sync.PublishAsync(f.Source,f.Target,new("todoist-project","Work"),f.Provider,f.Todoist,default);Assert.Equal(1,f.Todoist.Creates);Assert.Equal("task-1",f.Gateway.Fields["TodoistTaskId"]);}
    [Fact] public async Task AnExistingTodoistTaskIsAdoptedWithoutCreation()
    {using var f=new Fixture();f.Gateway.Fields["TodoistTaskId"]="task-1";await new SharePointBacklogSync(f.Store).PublishAsync(f.Source,f.Target,new("todoist-project","Work"),f.Provider,f.Todoist,default);Assert.Equal(0,f.Todoist.Creates);Assert.Equal("task-1",f.Store.Publication(f.Source)!.Task!.Id);}
    [Fact] public async Task CompletionRefreshChangesOnlyTodoistOwnedFields()
    {using var f=new Fixture();var sync=new SharePointBacklogSync(f.Store);await sync.PublishAsync(f.Source,f.Target,new("todoist-project","Work"),f.Provider,f.Todoist,default);f.Todoist.Item=f.Todoist.Item with{Status="Complete"};await sync.RefreshCompletionAsync(f.Source,f.Provider,f.Todoist,default);Assert.Equal("Done",f.Gateway.Fields["Status"]);Assert.Equal("Review wing",f.Gateway.Fields["Title"]);Assert.DoesNotContain(f.Gateway.LastPatch!.Value.EnumerateObject(),x=>x.Name=="Title"||x.Name=="PDQObjectId");f.Todoist.Item=f.Todoist.Item with{Status="Active"};await sync.RefreshCompletionAsync(f.Source,f.Provider,f.Todoist,default);Assert.Equal("Ready",f.Gateway.Fields["Status"]);}
    [Fact] public async Task AmbiguousTaskCreationNeedsReviewBeforeAnotherSubmission()
    {using var f=new Fixture();f.Todoist.CreateError=new HttpRequestException("lost response");var sync=new SharePointBacklogSync(f.Store);await Assert.ThrowsAsync<HttpRequestException>(()=>sync.PublishAsync(f.Source,f.Target,new("todoist-project","Work"),f.Provider,f.Todoist,default));await Assert.ThrowsAsync<ProviderException>(()=>sync.PublishAsync(f.Source,f.Target,new("todoist-project","Work"),f.Provider,f.Todoist,default));Assert.Equal(1,f.Todoist.Creates);var pending=f.Store.Publication(f.Source)!.Operation;Assert.Equal("Needs review",pending.State);f.Store.Complete(pending,f.Todoist.Item);await sync.PublishAsync(f.Source,f.Target,new("todoist-project","Work"),f.Provider,f.Todoist,default);Assert.Equal(1,f.Todoist.Creates);}
    [Fact] public async Task AChangedBacklogPreviewCannotCreateATask()
    {using var f=new Fixture();await Assert.ThrowsAsync<ProviderException>(()=>new SharePointBacklogSync(f.Store).PublishAsync(f.Source,f.Target,new("todoist-project","Work"),f.Provider,f.Todoist,default,"old-version"));Assert.Equal(0,f.Todoist.Creates);}
    [Fact] public async Task AnotherTodoistAccountCannotRepublishTheSameBacklogItem()
    {using var f=new Fixture();var sync=new SharePointBacklogSync(f.Store);await sync.PublishAsync(f.Source,f.Target,new("todoist-project","Work"),f.Provider,f.Todoist,default);var other=f.Store.SaveAccount(IntegrationProvider.Todoist,new("other-account","Other"));await Assert.ThrowsAsync<InvalidOperationException>(()=>sync.PublishAsync(f.Source,other,new("other-project","Other"),f.Provider,f.Todoist,default));Assert.Equal(1,f.Todoist.Creates);}
    [Fact] public async Task PublicationMetadataSurvivesRestartAndIsIsolatedByApplication()
    {using var f=new Fixture();await new SharePointBacklogSync(f.Store).PublishAsync(f.Source,f.Target,new("todoist-project","Work"),f.Provider,f.Todoist,default);var reopened=new IntegrationStore(f.Store.DatabasePath,"PDQuick");var operation=reopened.Publication(f.Source)!.Operation.Id;Assert.Equal("task-1",reopened.PublicationByOperation(operation)!.Task!.Id);Assert.Null(new IntegrationStore(f.Store.DatabasePath,"RocketSim").PublicationByOperation(operation));}
    [Fact] public async Task AnotherAppsCloudClaimPreventsATodoistCreate()
    {using var f=new Fixture();f.Gateway.Fields["TodoistPublicationId"]="another-app-operation";await Assert.ThrowsAsync<ProviderException>(()=>new SharePointBacklogSync(f.Store).PublishAsync(f.Source,f.Target,new("todoist-project","Work"),f.Provider,f.Todoist,default));Assert.Equal(0,f.Todoist.Creates);}
    [Fact] public async Task ACloudClaimIsPersistedBeforeTheTodoistRequest()
    {using var f=new Fixture();f.Todoist.OnCreate=operation=>Assert.Equal(operation,f.Gateway.Fields["TodoistPublicationId"]);await new SharePointBacklogSync(f.Store).PublishAsync(f.Source,f.Target,new("todoist-project","Work"),f.Provider,f.Todoist,default);Assert.Equal(1,f.Todoist.Creates);}
    [Fact] public void SharePointMetadataMustMatchTheSelectedLocalObject()
    {using var f=new Fixture();var account=f.Store.Accounts().First(x=>x.Provider==IntegrationProvider.SharePoint);Assert.Throws<ArgumentException>(()=>f.Store.Queue(f.Source.Object,account,Work() with{SharePoint=new("RocketSim","p","System","s")}));}
    private static CreateWork Work()=>new("Review wing","Review the structural results",Graph.Container,SharePoint:new("PDQuick","p","System","s"));
    private sealed class Fixture : IDisposable
    {
        private readonly string directory=Path.Combine(Path.GetTempPath(),"sharepoint-tests-"+Guid.NewGuid().ToString("N"));
        public Graph Gateway {get;}=new();public SharePointWorkProvider Provider {get;}public IntegrationStore Store {get;}
        public IntegrationAccount Target {get;}public ExternalLink Source {get;}public FakeTodoist Todoist {get;}=new();private readonly HttpClient http;
        public Fixture()
        {
            http=new(Gateway);Provider=new(http,new Tokens());Store=new(Path.Combine(directory,"test.db"),"PDQuick");
            var source=Store.SaveAccount(IntegrationProvider.SharePoint,new("sharepoint-user","SharePoint"));Target=Store.SaveAccount(IntegrationProvider.Todoist,new("todoist-user","Todoist"));
            Source=new("link",new("PDQuick","p","System","s","Wing"),source.Id,IntegrationProvider.SharePoint,new("1",Graph.Container,"Review wing",Graph.SiteUrl,"Backlog"),DateTimeOffset.UtcNow);
        }
        public void Dispose(){http.Dispose();Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();if(Directory.Exists(directory))Directory.Delete(directory,true);}
    }
    private sealed class Tokens : ISharePointTokenSource
    {public SharePointConnectionSettings Settings {get;}=new(Graph.Tenant,Graph.Client,Graph.SiteUrl);public Task<string> GetTokenAsync(bool interactive,CancellationToken ct)=>Task.FromResult("test-token");}
    private sealed record Request(HttpMethod Method,string Path,JsonElement? Body,string? IfMatch,string Authorization);
    private sealed class Graph : HttpMessageHandler
    {
        public const string Tenant="aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",Client="bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";
        public const string SiteUrl="https://tenant.sharepoint.com/sites/Engineering",SiteId="tenant.sharepoint.com,11111111-1111-1111-1111-111111111111,22222222-2222-2222-2222-222222222222",ListId="33333333-3333-3333-3333-333333333333";
        public static string Container=>SharePointWorkProvider.Container(SiteId,ListId);
        public List<Request> Requests=[];public List<JsonElement> Columns=SharePointWorkProvider.BacklogColumns.ToList();
        public Dictionary<string,object> Fields=new(){["Title"]="Review wing",["Description"]="Review results",["Status"]="Backlog",["Priority"]="Normal"};
        public int ItemCreates,ListReads,Version=1;public string NextLink="";public bool FailPatch,CreateConflict;public JsonElement? LastPatch;
        private object Resource()=>new{id="1",webUrl=SiteUrl+"/Lists/Backlog/DispForm.aspx?ID=1",eTag="\""+Version+"\"",fields=Fields};
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
        {
            var path=Uri.UnescapeDataString(request.RequestUri!.AbsolutePath);JsonElement? body=null;
            if(request.Content!=null){using var doc=JsonDocument.Parse(await request.Content.ReadAsStringAsync(ct));body=doc.RootElement.Clone();}
            Requests.Add(new(request.Method,path,body,request.Headers.TryGetValues("If-Match",out var tags)?tags.Single():null,request.Headers.Authorization!.ToString()));
            if(path.EndsWith("/me"))return Response(new{id="user-id",displayName="Test user",userPrincipalName="test@example.test"});
            if(!path.Contains("/lists"))return Response(new{id=SiteId,displayName="Engineering",webUrl=SiteUrl});
            if(path.EndsWith("/lists")){ListReads++;var page=JsonSerializer.SerializeToElement(new{value=new object[]{new{id=ListId,displayName="Backlog",list=new{template="genericList"}},new{id=Guid.NewGuid().ToString(),displayName="Engineering Tasks",list=new{template="customGrid"}},new{id=Guid.NewGuid().ToString(),displayName="Documents",list=new{template="documentLibrary"}}}});var node=System.Text.Json.Nodes.JsonNode.Parse(page.GetRawText())!;if(NextLink.Length>0)node["@odata.nextLink"]=NextLink;return Response(node);}
            if(path.EndsWith("/columns"))
            {if(request.Method==HttpMethod.Get)return Response(new{value=Columns});Columns.Add(body!.Value);return Response(body.Value);}
            if(request.Method==HttpMethod.Patch)
            {
                LastPatch=body;if(FailPatch&&body!.Value.TryGetProperty("TodoistTaskId",out _)){FailPatch=false;Version++;return new(HttpStatusCode.PreconditionFailed);}
                foreach(var field in body!.Value.EnumerateObject())Fields[field.Name]=field.Value.ToString();Version++;return Response(Fields);
            }
            if(path.EndsWith("/items"))
            {
                if(request.Method==HttpMethod.Get){var filter=Uri.UnescapeDataString(request.RequestUri.Query).Contains("$filter");return Response(new{value=filter&&!Fields.ContainsKey("PDQOperationId")?Array.Empty<object>():new[]{Resource()}});}
                ItemCreates++;Fields=body!.Value.GetProperty("fields").EnumerateObject().ToDictionary(x=>x.Name,x=>(object)x.Value.ToString());
                if(CreateConflict){CreateConflict=false;return new(HttpStatusCode.Conflict);}return Response(Resource());
            }
            return Response(Resource());
        }
        private static HttpResponseMessage Response(object value)=>new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(value),Encoding.UTF8,"application/json")};
    }
    private sealed class FakeTodoist : IWorkProvider
    {
        public IntegrationProvider Kind=>IntegrationProvider.Todoist;public int Creates;public Exception? CreateError;public Action<string>? OnCreate;
        public RemoteItem Item=new("task-1","todoist-project","Review wing","https://app.todoist.com/app/task/task-1","Active");
        public Task<RemoteItem> CreateAsync(CreateWork work,string operationId,CancellationToken ct){Creates++;OnCreate?.Invoke(operationId);return CreateError!=null?Task.FromException<RemoteItem>(CreateError):Task.FromResult(Item);}
        public Task<RemoteItem> GetAsync(string containerId,string id,CancellationToken ct)=>Task.FromResult(Item);
        public Task<Destination> IdentityAsync(CancellationToken ct)=>throw new NotImplementedException();
        public Task<IReadOnlyList<Destination>> DestinationsAsync(CancellationToken ct)=>throw new NotImplementedException();
        public Task<IReadOnlyList<RemoteItem>> SearchAsync(string containerId,string query,CancellationToken ct)=>throw new NotImplementedException();
        public ValueTask DisposeAsync()=>ValueTask.CompletedTask;
    }
}
