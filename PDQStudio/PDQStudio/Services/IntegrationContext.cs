using System.Net.Http;
using System.Reflection;
using DWM.Shared.Integrations;
using Microsoft.Data.Sqlite;

namespace PDQStudio.Services;

public sealed class IntegrationContext
{
    public static string AppId => Assembly.GetEntryAssembly()?.GetName().Name == "RocketSim" ? "RocketSim" : "PDQuick";
    private static readonly HttpClient Http = new() {Timeout=TimeSpan.FromSeconds(60)};
    public IntegrationStore Store {get;}
    public ISecretStore Secrets {get;}
    public IntegrationContext(string? databasePath=null,string? appId=null)
    {
        Store=new(databasePath??SystemsLibraryStore.DefaultPath,appId??AppId);
        Secrets=new WindowsSecretStore(Store.AppId);
    }
    public string Key(IntegrationAccount account)=>"account/"+account.Id;
    public IWorkProvider Provider(IntegrationAccount account)
    {
        if(!account.Connected || account.AppId!=Store.AppId) throw new InvalidOperationException("Connect this account first.");
        return account.Provider switch
        {
            IntegrationProvider.Todoist=>new TodoistWorkProvider(Http,Secrets.Read(Key(account))??throw new InvalidOperationException("Reconnect Todoist.")),
            IntegrationProvider.GoogleCalendar=>new GoogleCalendarWorkProvider(Http,Secrets,Key(account)),
            IntegrationProvider.Evernote=>new EvernoteWorkProvider(Secrets,Key(account),account.Name),
            IntegrationProvider.SharePoint=>new SharePointWorkProvider(Http,new SharePointTokenSource(Secrets,Key(account),IntegrationJson.Read<SharePointConnectionSettings>(Secrets.Read(Key(account))??throw new InvalidOperationException("Reconnect SharePoint.")))),
            _=>throw new ArgumentOutOfRangeException()
        };
    }
    public static HttpClient HttpClient=>Http;
    public IReadOnlyList<ObjectReference> Objects(string projectId,string projectName)
    {
        var result=new List<ObjectReference>{new(Store.AppId,projectId,"Project",projectId,projectName)};
        using var db=new SqliteConnection(new SqliteConnectionStringBuilder {DataSource=Store.DatabasePath,Pooling=false}.ToString()); db.Open();
        var tables=new HashSet<string>(); using(var cmd=db.CreateCommand()) {cmd.CommandText="SELECT name FROM sqlite_master WHERE type='table'";using var r=cmd.ExecuteReader();while(r.Read())tables.Add(r.GetString(0));}
        void Read(string type,string sql,params string[] required)
        {
            if(required.Any(t=>!tables.Contains(t))) return;
            using var cmd=db.CreateCommand(); cmd.CommandText=sql;cmd.Parameters.AddWithValue("$p",projectId);
            using var r=cmd.ExecuteReader(); while(r.Read()) if(!r.IsDBNull(0)) result.Add(new(Store.AppId,projectId,type,r.GetString(0),r.IsDBNull(1)?r.GetString(0):r.GetString(1)));
        }
        Read("System","SELECT s.ID,s.Name FROM SE_System s JOIN ProjectSystem p ON p.SystemId=s.ID WHERE p.ProjectId=$p","SE_System","ProjectSystem");
        Read("Component","SELECT c.ID,c.Name FROM SE_Component c JOIN ProjectComponent p ON p.ComponentId=c.ID WHERE p.ProjectId=$p","SE_Component","ProjectComponent");
        Read("Requirement","SELECT r.RequirementID,r.Title FROM Requirements r JOIN Missions m ON m.MissionID=r.MissionID WHERE m.ProjectId=$p","Requirements","Missions");
        Read("Mission","SELECT MissionID,MissionName FROM Missions WHERE ProjectId=$p","Missions");
        Read("Design","SELECT Id,Name FROM Designs WHERE ProjectId=$p","Designs");
        Read("Analysis","SELECT Id,Name FROM Analyses WHERE ProjectId=$p","Analyses");
        Read("Simulation","SELECT Id,Name FROM Simulations WHERE ProjectId=$p","Simulations");
        Read("WBS","SELECT Id,Name FROM WBS WHERE ProjectId=$p","WBS");
        Read("WBS Element","SELECT e.Id,e.Code || ' ' || e.Name FROM WBS_Element e JOIN WBS w ON w.Id=e.WbsId WHERE w.ProjectId=$p","WBS_Element","WBS");
        Read("Mission Element","SELECT e.MissionElementID,e.Name FROM MissionElement e JOIN Missions m ON m.MissionID=e.MissionID WHERE m.ProjectId=$p","MissionElement","Missions");
        Read("Test","SELECT PropertyId,'Test ' || PropertyId FROM SE_Test WHERE ProjectId=$p","SE_Test");
        Read("OOSEM Step","SELECT Step || ':' || Name,Step || ' ' || Name FROM OOSEMTemplates WHERE $p IS NOT NULL","OOSEMTemplates");
        return result.OrderBy(x=>x.ObjectType=="Project"?"":x.ObjectType).ThenBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).DistinctBy(x=>(x.ObjectType,x.ObjectId)).ToArray();
    }
    public void Disconnect(IntegrationAccount account)
    {
        Store.Disconnect(account.Id); Secrets.Delete(Key(account)); Secrets.Delete(Key(account)+"/redirect");Secrets.Delete(Key(account)+"/msal");
    }
}
