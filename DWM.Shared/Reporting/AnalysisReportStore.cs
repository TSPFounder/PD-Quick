using Microsoft.Data.Sqlite;
using DWM.Shared.Integrations;

namespace DWM.Shared.Reporting;

public sealed class AnalysisReportStore(string databasePath,string appId)
{
    private SqliteConnection Open()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(databasePath))!);
        var db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=databasePath,Pooling=false}.ToString());db.Open();
        using var cmd=db.CreateCommand();cmd.CommandText="CREATE TABLE IF NOT EXISTS AnalysisReportRun(AppId TEXT NOT NULL,Id TEXT NOT NULL,ProjectId TEXT NOT NULL,ObjectId TEXT NOT NULL,DataJson TEXT NOT NULL,PRIMARY KEY(AppId,Id))";cmd.ExecuteNonQuery();return db;
    }
    public void Save(AnalysisReportRun run)
    {
        if(run.Object.AppId!=appId)throw new ArgumentException("Report belongs to another application.");
        using var db=Open();using var cmd=db.CreateCommand();cmd.CommandText="INSERT INTO AnalysisReportRun VALUES($a,$i,$p,$o,$j) ON CONFLICT(AppId,Id) DO UPDATE SET DataJson=excluded.DataJson";
        cmd.Parameters.AddWithValue("$a",appId);cmd.Parameters.AddWithValue("$i",run.Id);cmd.Parameters.AddWithValue("$p",run.Object.ProjectId);cmd.Parameters.AddWithValue("$o",run.Object.ObjectId);cmd.Parameters.AddWithValue("$j",IntegrationJson.Serialize(run));cmd.ExecuteNonQuery();
    }
    public IReadOnlyList<AnalysisReportRun> Load(ObjectReference obj)
    {
        if(obj.AppId!=appId)throw new ArgumentException("Report belongs to another application.");
        using var db=Open();using var cmd=db.CreateCommand();cmd.CommandText="SELECT DataJson FROM AnalysisReportRun WHERE AppId=$a AND ProjectId=$p AND ObjectId=$o";
        cmd.Parameters.AddWithValue("$a",appId);cmd.Parameters.AddWithValue("$p",obj.ProjectId);cmd.Parameters.AddWithValue("$o",obj.ObjectId);
        using var r=cmd.ExecuteReader();var rows=new List<AnalysisReportRun>();while(r.Read())rows.Add(IntegrationJson.Read<AnalysisReportRun>(r.GetString(0)));
        return rows.OrderByDescending(x=>x.StartedUtc).ToArray();
    }
}
