using DATCOM;
using Microsoft.Data.Sqlite;
using System.IO;

namespace PDQStudio.Services;

public sealed class DatcomModelsStore
{
    private readonly string path;
    public DatcomModelsStore(string? databasePath=null) => path=Path.GetFullPath(databasePath ?? SystemsLibraryStore.DefaultPath);
    private SqliteConnection Open()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var db=new SqliteConnection(new SqliteConnectionStringBuilder {DataSource=path,Pooling=false}.ToString());
        try { db.Open(); using var c=db.CreateCommand(); c.CommandText="CREATE TABLE IF NOT EXISTS DatcomModels (Id TEXT PRIMARY KEY, ProjectId TEXT NOT NULL, Name TEXT NOT NULL, ModelJson TEXT NOT NULL); CREATE INDEX IF NOT EXISTS IX_DatcomModels_Project ON DatcomModels(ProjectId);"; c.ExecuteNonQuery(); return db; }
        catch { db.Dispose(); throw; }
    }
    public IReadOnlyList<DATCOM_Model> Load(string projectId)
    {
        using var db=Open(); using var c=db.CreateCommand(); c.CommandText="SELECT ModelJson FROM DatcomModels WHERE ProjectId=$project ORDER BY Name COLLATE NOCASE, Id"; c.Parameters.AddWithValue("$project",projectId);
        using var r=c.ExecuteReader(); var result=new List<DATCOM_Model>(); while(r.Read()) result.Add(DatcomModelSerialization.Deserialize(r.GetString(0))); return result;
    }
    public void Save(string projectId,DATCOM_Model model)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId); ArgumentException.ThrowIfNullOrWhiteSpace(model.Name); ArgumentException.ThrowIfNullOrWhiteSpace(model.ID);
        using var db=Open();using var c=db.CreateCommand();c.CommandText="INSERT INTO DatcomModels(Id,ProjectId,Name,ModelJson) VALUES($id,$project,$name,$json) ON CONFLICT(Id) DO UPDATE SET Name=excluded.Name,ModelJson=excluded.ModelJson WHERE ProjectId=excluded.ProjectId";
        c.Parameters.AddWithValue("$id",model.ID);c.Parameters.AddWithValue("$project",projectId);c.Parameters.AddWithValue("$name",model.Name.Trim());c.Parameters.AddWithValue("$json",DatcomModelSerialization.Serialize(model));
        if(c.ExecuteNonQuery()!=1)throw new InvalidOperationException("This model belongs to another project.");
    }
    public void Remove(string projectId,string id)
    {
        using var db=Open();using var c=db.CreateCommand();c.CommandText="DELETE FROM DatcomModels WHERE Id=$id AND ProjectId=$project";c.Parameters.AddWithValue("$id",id);c.Parameters.AddWithValue("$project",projectId);
        if(c.ExecuteNonQuery()!=1)throw new InvalidOperationException("The model is no longer in this project.");
    }
}
