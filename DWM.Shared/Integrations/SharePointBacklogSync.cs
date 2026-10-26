using Microsoft.Data.Sqlite;

namespace DWM.Shared.Integrations;

public sealed record BacklogPublication(ExternalLink Source,string TodoistAccountId,string TodoistContainerId,PendingWork Operation,RemoteItem? Task);

public sealed partial class IntegrationStore
{
    private BacklogPublication? ReadPublication(SqliteConnection db,SqliteTransaction? tx,string where,params (string,object?)[] values)
    {
        using var cmd=Command(db,"""
            SELECT p.SourceLinkJson,p.TodoistAccountId,p.TodoistContainerId,o.DataJson,o.State,p.TodoistItemJson
              FROM SharePointTodoistPublication p JOIN IntegrationOutbox o ON o.AppId=p.AppId AND o.Id=p.OperationId
             WHERE p.AppId=$app AND
            """+" "+where,values);cmd.Transaction=tx;
        using var r=cmd.ExecuteReader();return r.Read()?new(IntegrationJson.Read<ExternalLink>(r.GetString(0)),r.GetString(1),r.GetString(2),
            IntegrationJson.Read<PendingWork>(r.GetString(3)) with{State=r.GetString(4)},r.IsDBNull(5)?null:IntegrationJson.Read<RemoteItem>(r.GetString(5))):null;
    }
    public BacklogPublication? Publication(ExternalLink source)
    {
        Check(source.Object);using var db=Open();return ReadPublication(db,null,"p.SharePointAccountId=$a AND p.ContainerId=$c AND p.ItemId=$i",
            ("$a",source.AccountId),("$c",source.Item.ContainerId),("$i",source.Item.Id));
    }
    public BacklogPublication? PublicationByOperation(string operationId)
    {using var db=Open();return ReadPublication(db,null,"p.OperationId=$o",("$o",operationId));}
    public BacklogPublication ReservePublication(ExternalLink source,IntegrationAccount target,Destination destination,CreateWork work)
    {
        Check(source.Object);work.Validate(IntegrationProvider.Todoist);
        if(source.Provider!=IntegrationProvider.SharePoint||target.Provider!=IntegrationProvider.Todoist||target.AppId!=AppId||!target.Connected)throw new ArgumentException("Select connected SharePoint and Todoist accounts in this application.");
        using var db=Open();using var tx=db.BeginTransaction();
        var existing=ReadPublication(db,tx,"p.SharePointAccountId=$a AND p.ContainerId=$c AND p.ItemId=$i",("$a",source.AccountId),("$c",source.Item.ContainerId),("$i",source.Item.Id));
        if(existing!=null)
        {
            if(existing.TodoistAccountId!=target.Id||existing.TodoistContainerId!=destination.Id)throw new InvalidOperationException("This backlog item already has a Todoist publication for another account or project. No second task was created.");
            tx.Commit();return existing;
        }
        var op=new PendingWork(Guid.NewGuid().ToString("N"),source.Object,target.Id,IntegrationProvider.Todoist,work,"Queued",0,"");
        using var cmd=Command(db,"INSERT INTO IntegrationOutbox VALUES($app,$id,$project,$target,'Queued',$json)",("$id",op.Id),("$project",source.Object.ProjectId),("$target",target.Id),("$json",IntegrationJson.Serialize(op)));cmd.Transaction=tx;cmd.ExecuteNonQuery();
        cmd.Parameters.Clear();cmd.Parameters.AddWithValue("$app",AppId);cmd.Parameters.AddWithValue("$a",source.AccountId);cmd.Parameters.AddWithValue("$c",source.Item.ContainerId);cmd.Parameters.AddWithValue("$i",source.Item.Id);
        cmd.Parameters.AddWithValue("$target",target.Id);cmd.Parameters.AddWithValue("$destination",destination.Id);cmd.Parameters.AddWithValue("$op",op.Id);cmd.Parameters.AddWithValue("$source",IntegrationJson.Serialize(source));
        cmd.CommandText="INSERT INTO SharePointTodoistPublication VALUES($app,$a,$c,$i,$target,$destination,$op,$source,NULL)";cmd.ExecuteNonQuery();tx.Commit();
        return new(source,target.Id,destination.Id,op,null);
    }
    private void RecordPublicationResult(SqliteConnection db,SqliteTransaction tx,string operationId,RemoteItem item)
    {
        using var cmd=Command(db,"UPDATE SharePointTodoistPublication SET TodoistItemJson=$json WHERE AppId=$app AND OperationId=$id",("$id",operationId),("$json",IntegrationJson.Serialize(item)));cmd.Transaction=tx;cmd.ExecuteNonQuery();
    }
}

/// <summary>Explicit publication and status refresh. Every Todoist create uses the durable outbox.</summary>
public sealed class SharePointBacklogSync(IntegrationStore store)
{
    public async Task<RemoteItem> PublishAsync(ExternalLink source,IntegrationAccount target,Destination destination,SharePointWorkProvider sharepoint,IWorkProvider todoist,CancellationToken ct,string? expectedVersion=null)
    {
        if(todoist.Kind!=IntegrationProvider.Todoist)throw new ArgumentException("Select a Todoist destination.");
        var current=await sharepoint.GetBacklogAsync(source.Item.ContainerId,source.Item.Id,ct);
        if(current.Item.Version.Length==0)throw new ProviderException("SharePoint returned no item version. Refresh and review the item before publishing.");
        if(expectedVersion!=null && current.Item.Version!=expectedVersion)throw new ProviderException("The backlog item changed after the preview. Refresh and review it before publishing.");
        var work=new CreateWork(current.Item.Title,current.Description+"\n\nSharePoint backlog: "+current.Item.Url+"\n\n"+source.Object.Description,destination.Id,
            current.Item.When.Length==0?null:current.Item.When);
        var publication=store.ReservePublication(source,target,destination,work);
        if(publication.Task==null)
        {
            if(current.TodoistTaskId.Length>0)
            {
                var existing=await todoist.GetAsync(destination.Id,current.TodoistTaskId,ct);
                if(existing.ContainerId!=destination.Id)throw new ProviderException("The existing Todoist task is in another project. Select its actual project before adopting it.");
                store.Complete(publication.Operation,existing);
            }
            else
            {
                if(publication.Operation.State!="Queued")throw new ProviderException("The Todoist publication is paused or needs review. Reconcile its pending operation with an existing task before continuing.");
                current=await sharepoint.ClaimPublicationAsync(current,publication.Operation.Id,ct);
                if(current.PublicationId!=publication.Operation.Id||current.TodoistTaskId.Length>0)
                    throw new ProviderException("The backlog publication changed while claiming it. Refresh and review its Todoist link before continuing.");
                await new WorkCoordinator(store).SendAsync(publication.Operation,todoist,ct);
            }
            publication=store.Publication(source)!;
        }
        var task=publication.Task??throw new ProviderException("The task result has not been recorded. Review the pending operation.");
        if(current.TodoistTaskId.Length==0&&current.PublicationId.Length>0&&current.PublicationId!=publication.Operation.Id)
            throw new ProviderException("Another app's publication now owns this backlog item. Review the recorded Todoist tasks before linking it.");
        var updated=await sharepoint.SetTodoistFieldsAsync(current,task,false,ct);
        store.Link(source with{Item=updated,RefreshedUtc=DateTimeOffset.UtcNow});return task;
    }
    public async Task<RemoteItem> RefreshCompletionAsync(ExternalLink source,SharePointWorkProvider sharepoint,IWorkProvider todoist,CancellationToken ct)
    {
        var publication=store.Publication(source)??throw new ProviderException("Publish or adopt this backlog item's Todoist task first.");
        if(publication.Task==null)throw new ProviderException("The task publication still needs review. Resolve the pending operation first.");
        var current=await sharepoint.GetBacklogAsync(source.Item.ContainerId,source.Item.Id,ct);
        var task=await todoist.GetAsync(publication.TodoistContainerId,publication.Task.Id,ct);
        var updated=await sharepoint.SetTodoistFieldsAsync(current,task,true,ct);
        store.Link(source with{Item=updated,RefreshedUtc=DateTimeOffset.UtcNow});
        store.Link(new(Guid.NewGuid().ToString("N"),source.Object,publication.TodoistAccountId,IntegrationProvider.Todoist,task,DateTimeOffset.UtcNow));
        return updated;
    }
}
