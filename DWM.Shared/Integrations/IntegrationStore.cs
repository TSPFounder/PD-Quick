using Microsoft.Data.Sqlite;

namespace DWM.Shared.Integrations;

/// <summary>Additive tables only. Credentials and remote note bodies are never stored here.</summary>
public sealed partial class IntegrationStore
{
    public string DatabasePath { get; }
    public string AppId { get; }
    public IntegrationStore(string databasePath, string appId)
    {
        if (appId is not ("PDQuick" or "RocketSim")) throw new ArgumentException("Unknown application.");
        DatabasePath = Path.GetFullPath(databasePath); AppId = appId;
        using var db = Open();
        using var tx = db.BeginTransaction();
        using var cmd = db.CreateCommand(); cmd.Transaction = tx;
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS IntegrationSchema(Version INTEGER NOT NULL PRIMARY KEY);
            INSERT OR IGNORE INTO IntegrationSchema VALUES(1);
            CREATE TABLE IF NOT EXISTS IntegrationAccount(
              AppId TEXT NOT NULL,Id TEXT NOT NULL,Provider INTEGER NOT NULL,RemoteId TEXT NOT NULL,Name TEXT NOT NULL,Connected INTEGER NOT NULL,
              PRIMARY KEY(AppId,Id),UNIQUE(AppId,Provider,RemoteId));
            CREATE TABLE IF NOT EXISTS ProjectIntegration(
              AppId TEXT NOT NULL,ProjectId TEXT NOT NULL,AccountId TEXT NOT NULL,DestinationId TEXT NOT NULL,DestinationName TEXT NOT NULL,
              PRIMARY KEY(AppId,ProjectId,AccountId));
            CREATE TABLE IF NOT EXISTS ExternalItemLink(
              AppId TEXT NOT NULL,Id TEXT NOT NULL,ProjectId TEXT NOT NULL,ObjectType TEXT NOT NULL,ObjectId TEXT NOT NULL,
              AccountId TEXT NOT NULL,Provider INTEGER NOT NULL,RemoteId TEXT NOT NULL,ContainerId TEXT NOT NULL,DataJson TEXT NOT NULL,
              PRIMARY KEY(AppId,Id), UNIQUE(AppId,ProjectId,ObjectType,ObjectId,AccountId,ContainerId,RemoteId));
            CREATE TABLE IF NOT EXISTS IntegrationOutbox(
              AppId TEXT NOT NULL,Id TEXT NOT NULL,ProjectId TEXT NOT NULL,AccountId TEXT NOT NULL,State TEXT NOT NULL,DataJson TEXT NOT NULL,
              PRIMARY KEY(AppId,Id));
            CREATE TABLE IF NOT EXISTS IntegrationAudit(
              Id INTEGER PRIMARY KEY AUTOINCREMENT,AppId TEXT NOT NULL,OperationId TEXT NOT NULL,Outcome TEXT NOT NULL,TimestampUtc TEXT NOT NULL);
            CREATE INDEX IF NOT EXISTS IX_ExternalWork_Project ON ExternalItemLink(AppId,ProjectId);
            CREATE TABLE IF NOT EXISTS SharePointTodoistPublication(
              AppId TEXT NOT NULL,SharePointAccountId TEXT NOT NULL,ContainerId TEXT NOT NULL,ItemId TEXT NOT NULL,
              TodoistAccountId TEXT NOT NULL,TodoistContainerId TEXT NOT NULL,OperationId TEXT NOT NULL,
              SourceLinkJson TEXT NOT NULL,TodoistItemJson TEXT,
              PRIMARY KEY(AppId,SharePointAccountId,ContainerId,ItemId),UNIQUE(AppId,OperationId));
            INSERT OR IGNORE INTO IntegrationSchema VALUES(2);
            CREATE TABLE IF NOT EXISTS ReportPublication(
              AppId TEXT NOT NULL,RunId TEXT NOT NULL,AccountId TEXT NOT NULL,DestinationId TEXT NOT NULL,
              OperationId TEXT NOT NULL,NoteJson TEXT,AttachmentState TEXT NOT NULL,AttachmentId TEXT NOT NULL DEFAULT '',
              PRIMARY KEY(AppId,RunId),UNIQUE(AppId,OperationId));
            INSERT OR IGNORE INTO IntegrationSchema VALUES(3);
            """;
        cmd.ExecuteNonQuery(); tx.Commit();
    }
    private SqliteConnection Open()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = DatabasePath, Pooling = false, DefaultTimeout = 5 }.ToString());
        db.Open(); return db;
    }
    private SqliteCommand Command(SqliteConnection db, string sql, params (string, object?)[] values)
    {
        var cmd = db.CreateCommand(); cmd.CommandText = sql; cmd.Parameters.AddWithValue("$app", AppId);
        foreach (var (key, value) in values) cmd.Parameters.AddWithValue(key, value ?? DBNull.Value);
        return cmd;
    }
    public IReadOnlyList<IntegrationAccount> Accounts()
    {
        using var db = Open(); using var cmd = Command(db, "SELECT Id,Provider,RemoteId,Name,Connected FROM IntegrationAccount WHERE AppId=$app ORDER BY Provider,Name");
        using var r = cmd.ExecuteReader(); var result = new List<IntegrationAccount>();
        while (r.Read()) result.Add(new(r.GetString(0), AppId, (IntegrationProvider)r.GetInt32(1), r.GetString(2), r.GetString(3), r.GetBoolean(4)));
        return result;
    }
    public IntegrationAccount SaveAccount(IntegrationProvider provider, Destination identity)
    {
        var existing = Accounts().FirstOrDefault(x => x.Provider == provider && x.RemoteId == identity.Id);
        var account = new IntegrationAccount(existing?.Id ?? Guid.NewGuid().ToString("N"), AppId, provider, identity.Id, identity.Name, true);
        using var db = Open(); using var cmd = Command(db, "INSERT INTO IntegrationAccount VALUES($app,$id,$provider,$remote,$name,1) ON CONFLICT(AppId,Id) DO UPDATE SET Name=$name,Connected=1",
            ("$id",account.Id),("$provider",(int)provider),("$remote",identity.Id),("$name",identity.Name)); cmd.ExecuteNonQuery(); return account;
    }
    public void Disconnect(string accountId)
    {
        using var db = Open(); using var tx = db.BeginTransaction();
        using var cmd = Command(db, "UPDATE IntegrationAccount SET Connected=0 WHERE AppId=$app AND Id=$id", ("$id",accountId));
        cmd.Transaction = tx; cmd.ExecuteNonQuery();
        // Retain uncertain attempts for reconciliation; never replay them under another identity.
        cmd.CommandText = "UPDATE IntegrationOutbox SET State='Paused' WHERE AppId=$app AND AccountId=$id AND State='Queued'"; cmd.ExecuteNonQuery(); tx.Commit();
    }
    public void SaveDestination(string project, string account, Destination destination)
    {
        using var db = Open(); using var cmd = Command(db, "INSERT INTO ProjectIntegration VALUES($app,$project,$account,$id,$name) ON CONFLICT(AppId,ProjectId,AccountId) DO UPDATE SET DestinationId=$id,DestinationName=$name",
            ("$project",project),("$account",account),("$id",destination.Id),("$name",destination.Name)); cmd.ExecuteNonQuery();
    }
    public Destination? LoadDestination(string project, string account)
    {
        using var db = Open(); using var cmd = Command(db, "SELECT DestinationId,DestinationName FROM ProjectIntegration WHERE AppId=$app AND ProjectId=$p AND AccountId=$a",("$p",project),("$a",account));
        using var r = cmd.ExecuteReader(); return r.Read() ? new(r.GetString(0),r.GetString(1)) : null;
    }
    private void Check(ObjectReference obj) { if (obj.AppId != AppId || string.IsNullOrWhiteSpace(obj.ProjectId) || string.IsNullOrWhiteSpace(obj.ObjectId)) throw new ArgumentException("Object belongs to another application or has no stable identity."); }
    public IReadOnlyList<ExternalLink> Links(string project)
    {
        using var db = Open(); using var cmd = Command(db, "SELECT DataJson FROM ExternalItemLink WHERE AppId=$app AND ProjectId=$p ORDER BY rowid DESC",("$p",project));
        using var r = cmd.ExecuteReader(); var result = new List<ExternalLink>(); while (r.Read()) result.Add(IntegrationJson.Read<ExternalLink>(r.GetString(0))); return result;
    }
    private void SaveLink(SqliteConnection db, SqliteTransaction? tx, ExternalLink link)
    {
        Check(link.Object);
        using var cmd = Command(db, """
            INSERT INTO ExternalItemLink VALUES($app,$id,$p,$type,$object,$account,$provider,$remote,$container,$json)
            ON CONFLICT(AppId,ProjectId,ObjectType,ObjectId,AccountId,ContainerId,RemoteId) DO UPDATE SET Id=$id,DataJson=$json
            """, ("$id",link.Id),("$p",link.Object.ProjectId),("$type",link.Object.ObjectType),("$object",link.Object.ObjectId),
            ("$account",link.AccountId),("$provider",(int)link.Provider),("$remote",link.Item.Id),("$container",link.Item.ContainerId),("$json",IntegrationJson.Serialize(link)));
        cmd.Transaction = tx; cmd.ExecuteNonQuery();
    }
    public void Link(ExternalLink link) { using var db = Open(); SaveLink(db,null,link); }
    public void Unlink(string id) { using var db = Open(); using var cmd = Command(db,"DELETE FROM ExternalItemLink WHERE AppId=$app AND Id=$id",("$id",id)); cmd.ExecuteNonQuery(); }
    public PendingWork Queue(ObjectReference obj, IntegrationAccount account, CreateWork work)
    {
        Check(obj); work.Validate(account.Provider);
        if(account.Provider==IntegrationProvider.SharePoint && (work.SharePoint!.AppId!=obj.AppId||work.SharePoint.ProjectId!=obj.ProjectId||work.SharePoint.ObjectType!=obj.ObjectType||work.SharePoint.ObjectId!=obj.ObjectId))
            throw new ArgumentException("The SharePoint metadata must reference the selected engineering object.");
        if (!account.Connected || account.AppId != AppId) throw new InvalidOperationException("Connect the selected account first.");
        // Repeated submissions of an identical pending preview reuse its operation ID.
        var same = Pending(obj.ProjectId).FirstOrDefault(x => x.AccountId == account.Id && x.Object == obj && x.Work == work && x.State is not ("Complete" or "Cancelled"));
        if (same != null) return same;
        var op = new PendingWork(Guid.NewGuid().ToString("N"),obj,account.Id,account.Provider,work,"Queued",0,"");
        SavePending(op); return op;
    }
    public IReadOnlyList<PendingWork> Pending(string project)
    {
        using var db = Open(); using var cmd = Command(db,"SELECT DataJson,State FROM IntegrationOutbox WHERE AppId=$app AND ProjectId=$p AND State NOT IN ('Complete','Cancelled')",("$p",project));
        using var r = cmd.ExecuteReader(); var result = new List<PendingWork>(); while(r.Read()) result.Add(IntegrationJson.Read<PendingWork>(r.GetString(0)) with {State=r.GetString(1)}); return result;
    }
    public void SavePending(PendingWork op)
    {
        Check(op.Object); using var db = Open(); using var cmd = Command(db,"INSERT INTO IntegrationOutbox VALUES($app,$id,$p,$a,$state,$json) ON CONFLICT(AppId,Id) DO UPDATE SET State=$state,DataJson=$json",
            ("$id",op.Id),("$p",op.Object.ProjectId),("$a",op.AccountId),("$state",op.State),("$json",IntegrationJson.Serialize(op))); cmd.ExecuteNonQuery();
    }
    public bool TryClaim(PendingWork op)
    {
        using var db = Open(); using var cmd = Command(db,"UPDATE IntegrationOutbox SET State='Sending' WHERE AppId=$app AND Id=$id AND State='Queued' AND (json_extract(DataJson,'$.NextAttemptUtc') IS NULL OR unixepoch(json_extract(DataJson,'$.NextAttemptUtc'))<=unixepoch('now')) AND EXISTS(SELECT 1 FROM IntegrationAccount WHERE AppId=$app AND Id=$account AND Connected=1)",("$id",op.Id),("$account",op.AccountId)); return cmd.ExecuteNonQuery() == 1;
    }
    public void Complete(PendingWork op, RemoteItem item)
    {
        using var db = Open(); using var tx = db.BeginTransaction();
        SaveLink(db,tx,new(Guid.NewGuid().ToString("N"),op.Object,op.AccountId,op.Provider,item,DateTimeOffset.UtcNow));
        RecordPublicationResult(db,tx,op.Id,item);
        using(var publication=Command(db,"UPDATE ReportPublication SET NoteJson=$json WHERE AppId=$app AND OperationId=$id",("$id",op.Id),("$json",IntegrationJson.Serialize(item))))
        {publication.Transaction=tx;publication.ExecuteNonQuery();}
        using var cmd = Command(db,"UPDATE IntegrationOutbox SET State='Complete' WHERE AppId=$app AND Id=$id",("$id",op.Id)); cmd.Transaction=tx; cmd.ExecuteNonQuery();
        cmd.CommandText="INSERT INTO IntegrationAudit(AppId,OperationId,Outcome,TimestampUtc) VALUES($app,$id,'Complete',$now)";
        cmd.Parameters.AddWithValue("$now",DateTimeOffset.UtcNow.ToString("O")); cmd.ExecuteNonQuery(); tx.Commit();
    }
    public string ExportLinks(string project) => IntegrationJson.Serialize(new {SchemaVersion=1, AppId, ProjectId=project, Links=Links(project)});
}
