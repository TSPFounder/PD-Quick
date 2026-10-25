namespace DWM.Shared.Integrations;

/// <summary>Only explicit submissions transmit. An interrupted/ambiguous create is never blindly retried.</summary>
public sealed class WorkCoordinator(IntegrationStore store)
{
    public async Task SendAsync(PendingWork op, IWorkProvider provider, CancellationToken ct)
    {
        if (provider.Kind != op.Provider) throw new ArgumentException("Wrong provider.");
        if (!store.TryClaim(op)) throw new InvalidOperationException("This operation is already sending, paused, waiting for its retry time, or needs review. Refresh the queue.");
        try
        {
            var item = await provider.CreateAsync(op.Work,op.Id,ct);
            store.Complete(op,item);
        }
        catch (ProviderException e)
        {
            var next=e.Retryable?DateTimeOffset.UtcNow.Add(e.RetryAfter??TimeSpan.FromSeconds(Math.Min(900,Math.Pow(2,Math.Min(op.Attempts,8))*30)+Random.Shared.Next(1,10))):(DateTimeOffset?)null;
            store.SavePending(op with {State=e.Uncertain ? "Needs review" : e.Retryable ? "Queued" : "Blocked",Attempts=op.Attempts+1,Message=e.Message+(next is {} retry?" Retry after "+retry.ToLocalTime().ToString("g")+".":""),NextAttemptUtc=next}); throw;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException)
        {
            store.SavePending(op with {State="Needs review",Attempts=op.Attempts+1,Message="The response was interrupted. Search for the remote item before reconciling or cancelling this operation."}); throw;
        }
        catch
        {
            // Includes a crash-like failure after cloud creation but before the local commit.
            store.SavePending(op with {State="Needs review",Attempts=op.Attempts+1,Message="Creation could not be confirmed. Inspect the provider before trying again."}); throw;
        }
    }
}
