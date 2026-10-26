using System.Text.Json;

namespace DWM.Shared.Integrations;

public enum IntegrationProvider { Todoist = 0, GoogleCalendar = 1, Evernote = 2, SharePoint = 3 }
public sealed record ObjectReference(string AppId, string ProjectId, string ObjectType, string ObjectId, string Name)
{
    public override string ToString() => $"{ObjectType}: {Name}";
    public string Description => $"Application: {AppId}\nProject ID: {ProjectId}\n{ObjectType}: {Name}\nObject ID: {ObjectId}" +
        (ObjectType == "Requirement" ? $"\n{(AppId == "RocketSim" ? "rocketsim" : "pdq")}://requirement/{Uri.EscapeDataString(ObjectId)}" : "");
}
public sealed record IntegrationAccount(string Id, string AppId, IntegrationProvider Provider, string RemoteId, string Name, bool Connected)
{
    public string DisplayName=>Name+(Connected?"":" (disconnected)");
}
public sealed record Destination(string Id, string Name) { public override string ToString() => Name; }
public sealed record RemoteItem(string Id, string ContainerId, string Title, string Url, string Status, string When = "", string Version = "")
{
    public override string ToString() => $"{Title}  |  {Status}  {When}";
}
public sealed record ExternalLink(string Id, ObjectReference Object, string AccountId, IntegrationProvider Provider, RemoteItem Item, DateTimeOffset RefreshedUtc)
{
    public override string ToString() => $"{Provider}: {Item.Title}  |  {Item.Status}  {Item.When}";
}
public sealed record CreateWork(string Title, string Description, string ContainerId, string? DueDate = null,
    DateTimeOffset? Start = null, DateTimeOffset? End = null, string TimeZone = "", bool AllDay = false,SharePointWorkDetails? SharePoint = null)
{
    public void Validate(IntegrationProvider provider)
    {
        if (string.IsNullOrWhiteSpace(Title) || Title.Length > 500) throw new ArgumentException("Enter a title of 1–500 characters.");
        if (Description.Length > 16000) throw new ArgumentException("The description is too long (maximum 16,000 characters).");
        if (string.IsNullOrWhiteSpace(ContainerId)) throw new ArgumentException("Select a destination first.");
        if (DueDate is not null && !DateOnly.TryParseExact(DueDate, "yyyy-MM-dd", out _)) throw new ArgumentException("Use yyyy-MM-dd for the due date.");
        if (provider == IntegrationProvider.GoogleCalendar && (Start is null || End is null || End <= Start))
            throw new ArgumentException("Enter an end time after the start time, including UTC offsets.");
        if(provider==IntegrationProvider.GoogleCalendar && AllDay && End!.Value.Date<=Start!.Value.Date)
            throw new ArgumentException("An all-day event's exclusive end date must follow its start date.");
        if(provider==IntegrationProvider.SharePoint)
        {
            if(Title.Length>255)throw new ArgumentException("SharePoint titles must be at most 255 characters.");
            (SharePoint??throw new ArgumentException("The backlog item needs an engineering object reference.")).Validate();
        }
    }
}
public sealed record PendingWork(string Id, ObjectReference Object, string AccountId, IntegrationProvider Provider,
    CreateWork Work, string State, int Attempts, string Message,DateTimeOffset? NextAttemptUtc=null)
{
    public override string ToString() => $"{State}: {Provider} — {Work.Title}  {Message}";
}
public sealed class ProviderException(string message, bool retryable = false, bool uncertain = false,TimeSpan? retryAfter=null,int? statusCode=null) : Exception(message)
{
    public bool Retryable { get; } = retryable;
    public bool Uncertain { get; } = uncertain;
    public TimeSpan? RetryAfter {get;}=retryAfter;
    public int? StatusCode {get;}=statusCode;
}
public interface ISecretStore
{
    string? Read(string key);
    void Write(string key, string value);
    void Delete(string key);
}
public interface IWorkProvider : IAsyncDisposable
{
    IntegrationProvider Kind { get; }
    Task<Destination> IdentityAsync(CancellationToken ct);
    Task<IReadOnlyList<Destination>> DestinationsAsync(CancellationToken ct);
    Task<IReadOnlyList<RemoteItem>> SearchAsync(string containerId, string query, CancellationToken ct);
    Task<RemoteItem> GetAsync(string containerId, string id, CancellationToken ct);
    Task<RemoteItem> CreateAsync(CreateWork work, string operationId, CancellationToken ct);
}
public static class IntegrationJson
{
    public static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };
    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);
    public static T Read<T>(string value) => JsonSerializer.Deserialize<T>(value, Options) ?? throw new InvalidDataException("Invalid integration data.");
    public static string Text(this JsonElement value, string name, string fallback = "") =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var field) && field.ValueKind != JsonValueKind.Null
            ? (field.ValueKind == JsonValueKind.String ? field.GetString()! : field.ToString()) : fallback;
}
