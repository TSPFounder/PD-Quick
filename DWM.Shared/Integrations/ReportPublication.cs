using DWM.Shared.Reporting;

namespace DWM.Shared.Integrations;

public sealed record ReportPublication(string RunId,string AccountId,string DestinationId,PendingWork Operation,RemoteItem? Note,string AttachmentState,string AttachmentId);
public sealed partial class IntegrationStore
{
    public ReportPublication? ReportPublication(string runId)
    {
        using var db=Open();using var cmd=Command(db,"""
            SELECT p.AccountId,p.DestinationId,o.DataJson,o.State,p.NoteJson,p.AttachmentState,p.AttachmentId
            FROM ReportPublication p JOIN IntegrationOutbox o ON o.AppId=p.AppId AND o.Id=p.OperationId
            WHERE p.AppId=$app AND p.RunId=$r
            """,("$r",runId));using var r=cmd.ExecuteReader();
        return r.Read()?new(runId,r.GetString(0),r.GetString(1),IntegrationJson.Read<PendingWork>(r.GetString(2)) with{State=r.GetString(3)},r.IsDBNull(4)?null:IntegrationJson.Read<RemoteItem>(r.GetString(4)),r.GetString(5),r.GetString(6)):null;
    }
    public ReportPublication ReserveReport(AnalysisReportRun run,IntegrationAccount account,Destination destination,CreateWork work)
    {
        Check(run.Object);work.Validate(IntegrationProvider.Evernote);
        if(account.AppId!=AppId||!account.Connected||account.Provider!=IntegrationProvider.Evernote||work.ContainerId!=destination.Id)throw new ArgumentException("Select a connected Evernote account and notebook.");
        using var db=Open();using(var tx=db.BeginTransaction())
        {
            using var check=Command(db,"SELECT AccountId,DestinationId FROM ReportPublication WHERE AppId=$app AND RunId=$r",("$r",run.Id));check.Transaction=tx;
            using(var r=check.ExecuteReader())
            {
                if(r.Read())
                {
                    if(r.GetString(0)!=account.Id||r.GetString(1)!=destination.Id)throw new InvalidOperationException("This report already has a publication in another account or notebook. Resume that publication.");
                    r.Close();tx.Commit();return ReportPublication(run.Id)!;
                }
            }
            var op=new PendingWork(Guid.NewGuid().ToString("N"),run.Object,account.Id,IntegrationProvider.Evernote,work,"Queued",0,"");
            using var cmd=Command(db,"INSERT INTO IntegrationOutbox VALUES($app,$id,$project,$target,'Queued',$json)",("$id",op.Id),("$project",run.Object.ProjectId),("$target",account.Id),("$json",IntegrationJson.Serialize(op)));cmd.Transaction=tx;cmd.ExecuteNonQuery();
            cmd.Parameters.Clear();cmd.Parameters.AddWithValue("$app",AppId);cmd.Parameters.AddWithValue("$r",run.Id);cmd.Parameters.AddWithValue("$a",account.Id);cmd.Parameters.AddWithValue("$d",destination.Id);cmd.Parameters.AddWithValue("$o",op.Id);
            cmd.CommandText="INSERT INTO ReportPublication VALUES($app,$r,$a,$d,$o,NULL,'NotStarted','')";cmd.ExecuteNonQuery();tx.Commit();
        }
        return ReportPublication(run.Id)!;
    }
    public bool ClaimReportAttachment(string runId)
    {
        using var db=Open();using var cmd=Command(db,"UPDATE ReportPublication SET AttachmentState='Sending' WHERE AppId=$app AND RunId=$r AND AttachmentState='NotStarted' AND NoteJson IS NOT NULL",("$r",runId));return cmd.ExecuteNonQuery()==1;
    }
    public void SetReportAttachment(string runId,string state,string id="")
    {
        if(state is not ("Complete" or "NeedsReview"))throw new ArgumentException("Invalid attachment result.");
        using var db=Open();using var cmd=Command(db,"UPDATE ReportPublication SET AttachmentState=$s,AttachmentId=$i WHERE AppId=$app AND RunId=$r",("$r",runId),("$s",state),("$i",id));cmd.ExecuteNonQuery();
    }
}

public sealed class ReportPublicationService(IntegrationStore store)
{
    public async Task<ReportPublication> PublishAsync(AnalysisReportRun run,IntegrationAccount account,Destination destination,string title,string summary,EvernoteWorkProvider provider,CancellationToken ct,IPdfUploadTransport? transport=null)
    {
        if(run.State!="Complete")throw new InvalidOperationException("Select a successfully generated report.");
        ReportFiles.ValidatePdf(run.PdfPath,run.PdfSha256);
        await provider.EnsurePdfUploadSupportedAsync(ct);
        var prior=store.ReportPublication(run.Id);
        if(prior!=null&&(prior.AccountId!=account.Id||prior.DestinationId!=destination.Id))throw new InvalidOperationException("This report already has a publication in another account or notebook. Resume that publication.");
        var work=prior?.Operation.Work??new CreateWork(title,summary+"\n\n"+run.Object.Description+"\nReport run: "+run.Id+"\nMATLAB: "+run.MatlabRelease+"\nPDF SHA256: "+run.PdfSha256+"\n"+run.Message,destination.Id);
        var publication=store.ReserveReport(run,account,destination,work);
        if(publication.Note==null)
        {
            if(publication.Operation.State!="Queued")throw new ProviderException("The note creation needs review. In Linked Work search Evernote and reconcile the pending operation with the existing note, then publish again.");
            await new WorkCoordinator(store).SendAsync(publication.Operation,provider,ct);publication=store.ReportPublication(run.Id)!;
        }
        if(publication.AttachmentState=="Complete")return publication;
        if(publication.AttachmentState is "Sending" or "NeedsReview")
        {
            var found=await provider.FindPdfAsync(publication.Note!.Id,run.PdfPath,run.PdfSha256,ct);
            if(found==null)throw new ProviderException("The PDF upload needs review. Inspect the recorded Evernote note. Attach this exact PDF there if absent, then try again to verify its checksum. No second note or automatic attachment upload was made.");
            store.SetReportAttachment(run.Id,"Complete",found.Id);return store.ReportPublication(run.Id)!;
        }
        if(!store.ClaimReportAttachment(run.Id))throw new ProviderException("This report attachment is already being published. Refresh its status.");
        try
        {
            var attachment=await provider.UploadPdfAsync(publication.Note!.Id,run.PdfPath,run.PdfSha256,ct,transport);
            store.SetReportAttachment(run.Id,"Complete",attachment.Id);
        }
        catch{store.SetReportAttachment(run.Id,"NeedsReview");throw;}
        return store.ReportPublication(run.Id)!;
    }
}
