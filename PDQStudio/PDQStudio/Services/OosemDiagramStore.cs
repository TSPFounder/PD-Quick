using SysML;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace PDQStudio.Services;

public sealed record OosemTemplate(string Step, string Name, string SourceSheet, int SourceRow,
    string OOSEMCategory, string DiagramType, string DiagramName, string Notes)
{
    public string Display => $"{(string.IsNullOrWhiteSpace(DiagramName) ? string.IsNullOrWhiteSpace(Name) ? Step : Name : DiagramName)} — {DiagramType} (row {SourceRow})";
    public string TitlePattern => new[] { DiagramName, Name, Step, DiagramType }.First(s => !string.IsNullOrWhiteSpace(s));
    public string[] Tokens => Regex.Matches(string.Join(" ", Step, Name, DiagramName, Notes), @"<([^<>]+)>")
        .Select(m => m.Groups[1].Value).Distinct().ToArray();
}
public sealed record OosemCreatedDiagram(string Id, string ProjectId, string UModelProjectId,
    string UModelProjectPath, OosemTemplate Template, string NativeType, string Title,
    Dictionary<string,string> Values, string Status, string Message, string CreatedUtc,
    string TargetApplication = "UModel", string ArtifactPath = "", OosemDiagramTemplate? Representation = null);

public sealed class OosemDiagramStore
{
    public string DatabasePath { get; }
    static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    public OosemDiagramStore(string? databasePath = null) => DatabasePath = databasePath ?? SystemsLibraryStore.DefaultPath;
    SqliteConnection Open()
    {
        var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource=DatabasePath, Pooling=false, ForeignKeys=true }.ToString());
        db.Open(); return db;
    }
    public void Initialize(string? catalogPath = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        using var db=Open(); using var tx=db.BeginTransaction(); using var cmd=db.CreateCommand(); cmd.Transaction=tx;
        cmd.CommandText="""
            CREATE TABLE IF NOT EXISTS OOSEMTemplates(Step TEXT NOT NULL,Name TEXT NOT NULL,PRIMARY KEY(Step,Name));
            CREATE TABLE IF NOT EXISTS OOSEMDiagrams(
                Step TEXT NOT NULL,Name TEXT NOT NULL,SourceSheet TEXT NOT NULL,SourceRow INTEGER NOT NULL,
                OOSEMCategory TEXT,SourceStep TEXT,DiagramType TEXT NOT NULL,SourceName TEXT,DiagramName TEXT,Notes TEXT,
                SourceWorkbook TEXT NOT NULL,SourceSHA256 TEXT NOT NULL,PRIMARY KEY(Step,Name,SourceSheet,SourceRow),
                FOREIGN KEY(Step,Name) REFERENCES OOSEMTemplates(Step,Name));
            CREATE TABLE IF NOT EXISTS OOSEMPlaceholderValues(
                Step TEXT NOT NULL,Name TEXT NOT NULL,SoI TEXT,"Enterprise Use Case" TEXT,"Functional Requirement" TEXT,
                "Mission Requirement" TEXT,"MoE Name" TEXT,"Node Logical Architecture SubSystem" TEXT,Component TEXT,
                PRIMARY KEY(Step,Name),FOREIGN KEY(Step,Name) REFERENCES OOSEMTemplates(Step,Name));
            CREATE TABLE IF NOT EXISTS OOSEMProjectValues(
                ProjectId TEXT NOT NULL,Field TEXT NOT NULL,Value TEXT NOT NULL,PRIMARY KEY(ProjectId,Field,Value));
            CREATE TABLE IF NOT EXISTS OOSEMCreatedDiagrams(
                Id TEXT PRIMARY KEY,ProjectId TEXT NOT NULL,UModelProjectId TEXT NOT NULL,UModelProjectPath TEXT NOT NULL,
                Step TEXT NOT NULL,Name TEXT NOT NULL,SourceSheet TEXT NOT NULL,SourceRow INTEGER NOT NULL,
                NativeType TEXT NOT NULL,Title TEXT NOT NULL,Status TEXT NOT NULL,Message TEXT NOT NULL,
                CreatedUtc TEXT NOT NULL,JsonPath TEXT NOT NULL,SnapshotJson TEXT NOT NULL,
                FOREIGN KEY(Step,Name,SourceSheet,SourceRow) REFERENCES OOSEMDiagrams(Step,Name,SourceSheet,SourceRow));
            CREATE INDEX IF NOT EXISTS IX_OOSEMCreatedDiagrams_Project ON OOSEMCreatedDiagrams(ProjectId);
            """;
        cmd.ExecuteNonQuery();
        cmd.CommandText="PRAGMA table_info(OOSEMCreatedDiagrams)";
        var columns=new HashSet<string>();using(var reader=cmd.ExecuteReader())while(reader.Read())columns.Add(reader.GetString(1));
        foreach(var column in new[]{"TargetApplication","ArtifactPath"})
        {
            if(columns.Contains(column))continue;
            cmd.CommandText=$"ALTER TABLE OOSEMCreatedDiagrams ADD COLUMN {column} TEXT NOT NULL DEFAULT '{(column=="TargetApplication"?"UModel":"")}'";
            cmd.ExecuteNonQuery();
        }
        cmd.CommandText="UPDATE OOSEMCreatedDiagrams SET ArtifactPath=UModelProjectPath WHERE TargetApplication='UModel' AND ArtifactPath=''";cmd.ExecuteNonQuery();
        catalogPath ??= Path.Combine(AppContext.BaseDirectory,"OOSEM","catalog.json");
        using var catalog=JsonDocument.Parse(File.ReadAllText(catalogPath));
        foreach(var r in catalog.RootElement.GetProperty("Diagrams").EnumerateArray())
        {
            string? Get(string field) => r.GetProperty(field).ValueKind==JsonValueKind.Null ? null : r.GetProperty(field).GetString();
            cmd.Parameters.Clear();
            cmd.CommandText="""
                INSERT OR IGNORE INTO OOSEMTemplates VALUES($step,$name);
                INSERT OR IGNORE INTO OOSEMPlaceholderValues(Step,Name) VALUES($step,$name);
                INSERT OR IGNORE INTO OOSEMDiagrams VALUES($step,$name,$sheet,$row,$category,$sourceStep,$type,$sourceName,$diagram,$notes,$book,$hash);
                """;
            foreach(var p in new Dictionary<string,object?> {
                ["step"]=(Get("Step")??"").Trim(),["name"]=(Get("Name")??"").Trim(),["sheet"]=Get("SourceSheet"),["row"]=r.GetProperty("SourceRow").GetInt32(),
                ["category"]=Get("OOSEMCategory"),["sourceStep"]=Get("Step"),["type"]=Get("DiagramType"),["sourceName"]=Get("Name"),
                ["diagram"]=Get("DiagramName"),["notes"]=Get("Notes"),["book"]=catalog.RootElement.GetProperty("SourceWorkbook").GetString(),
                ["hash"]=catalog.RootElement.GetProperty("SourceSHA256").GetString() }) cmd.Parameters.AddWithValue("$"+p.Key,p.Value??DBNull.Value);
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }
    public List<OosemTemplate> LoadTemplates()
    {
        using var db=Open(); using var cmd=db.CreateCommand();
        cmd.CommandText="SELECT Step,Name,SourceSheet,SourceRow,COALESCE(OOSEMCategory,''),trim(DiagramType),COALESCE(DiagramName,''),COALESCE(Notes,'') FROM OOSEMDiagrams ORDER BY SourceSheet,SourceRow";
        using var r=cmd.ExecuteReader(); var result=new List<OosemTemplate>();
        while(r.Read()) result.Add(new(r.GetString(0),r.GetString(1),r.GetString(2),r.GetInt32(3),r.GetString(4),r.GetString(5),r.GetString(6),r.GetString(7)));
        return result;
    }
    public List<string> Values(string projectId,string field,OosemTemplate template)
    {
        using var db=Open(); using var cmd=db.CreateCommand();
        cmd.CommandText="SELECT Value FROM OOSEMProjectValues WHERE ProjectId=$project AND Field=$field ORDER BY Value";
        cmd.Parameters.AddWithValue("$project",projectId); cmd.Parameters.AddWithValue("$field",field);
        var result=new List<string>(); using(var r=cmd.ExecuteReader()) while(r.Read()) result.Add(r.GetString(0));
        // Only a known catalog token can be used as an SQL column name.
        if(new[]{"SoI","Enterprise Use Case","Functional Requirement","Mission Requirement","MoE Name","Node Logical Architecture SubSystem","Component"}.Contains(field))
        {
            cmd.CommandText=$"SELECT \"{field}\" FROM OOSEMPlaceholderValues WHERE Step=$step AND Name=$name";
            cmd.Parameters.AddWithValue("$step",template.Step);cmd.Parameters.AddWithValue("$name",template.Name);
            if(cmd.ExecuteScalar() is string value && !string.IsNullOrWhiteSpace(value)) result.Add(value);
        }
        return result.Distinct().ToList();
    }
    public static string Resolve(string pattern,IReadOnlyDictionary<string,string> values) =>
        Regex.Replace(pattern,@"<([^<>]+)>",m => values.TryGetValue(m.Groups[1].Value,out var value) && !string.IsNullOrWhiteSpace(value)
            && !Regex.IsMatch(value,@"[<>]") ? value.Trim() : throw new ArgumentException($"Enter a value for <{m.Groups[1].Value}> without angle brackets."));

    public OosemCreatedDiagram Create(string projectId,SysMlProject target,OosemTemplate template,string nativeType,
        string title,Dictionary<string,string> values,Func<string,string> createNative, OosemDiagramTemplate? representation = null)
    {
        if(target.ProjectId!=projectId) throw new ArgumentException("Choose a UModel project owned by the current project.");
        if(!File.Exists(target.UModelProjectPath)) throw new FileNotFoundException("The selected UModel project file is missing.");
        foreach(var token in template.Tokens) Resolve("<"+token+">",values);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        if(Regex.IsMatch(title,@"[<>]")) throw new ArgumentException("Resolve the placeholders in the diagram title.");
        var record=new OosemCreatedDiagram(Guid.NewGuid().ToString(),projectId,target.Id,target.UModelProjectPath,
            template,nativeType,title.Trim(),new(values),"Pending","",DateTime.UtcNow.ToString("O"),"UModel",target.UModelProjectPath,representation);
        Save(record); // Persist intent before calling the external application.
        try { record=record with { Title=createNative(record.Title),Status="Created" }; }
        catch(Exception ex)
        {
            Save(record with { Status="NeedsReview",Message=ex.Message });
            throw new InvalidOperationException("UModel creation did not complete. Check UModel before retrying. Tracking ID: "+record.Id+". "+ex.Message,ex);
        }
        try { Save(record); }
        catch(Exception ex) { throw new InvalidOperationException("The diagram was created in UModel, but final tracking could not be saved. Do not create it again. Pending tracking ID: "+record.Id+". "+ex.Message,ex); }
        return record;
    }
    public static bool UsesExcel(OosemTemplate template) => template.DiagramType.Trim() is "Tables" or "Fishbone";
    public OosemCreatedDiagram CreateExcel(string projectId,OosemTemplate template,string title,
        Dictionary<string,string> values,Action<string> createWorkbook)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        if(!UsesExcel(template))throw new ArgumentException("Select a Tables or Fishbone template.");
        foreach(var token in template.Tokens)Resolve("<"+token+">",values);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        if(Regex.IsMatch(title,@"[<>]"))throw new ArgumentException("Resolve the placeholders in the title.");
        var id=Guid.NewGuid().ToString();
        var path=Path.Combine(Path.GetDirectoryName(DatabasePath)!,"OOSEM","Workbooks",id+".xlsx");
        var record=new OosemCreatedDiagram(id,projectId,"","",template,template.DiagramType,title.Trim(),new(values),
            "Pending","",DateTime.UtcNow.ToString("O"),"Excel",path);
        Save(record);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);createWorkbook(path);
            if(!File.Exists(path)||new FileInfo(path).Length==0)throw new IOException("Excel did not save the workbook.");
        }
        catch(Exception ex)
        {
            Save(record with { Status="NeedsReview",Message=ex.Message });
            throw new InvalidOperationException("Workbook creation did not complete. Check "+path+" before retrying. "+ex.Message,ex);
        }
        record=record with {Status="Created"};
        try { Save(record); }
        catch(Exception ex) {throw new InvalidOperationException("Workbook created at "+path+" but final tracking could not be saved. Do not create it again. "+ex.Message,ex);}
        return record;
    }
    public void Save(OosemCreatedDiagram record)
    {
        var path=Path.Combine(Path.GetDirectoryName(DatabasePath)!,"OOSEM","Created",Guid.Parse(record.Id)+".json");
        var json=JsonSerializer.Serialize(record,JsonOptions);
        using var db=Open();using var tx=db.BeginTransaction();using var cmd=db.CreateCommand();cmd.Transaction=tx;
        cmd.CommandText="""
            INSERT INTO OOSEMCreatedDiagrams(Id,ProjectId,UModelProjectId,UModelProjectPath,Step,Name,SourceSheet,SourceRow,NativeType,Title,Status,Message,CreatedUtc,JsonPath,SnapshotJson,TargetApplication,ArtifactPath) VALUES($id,$project,$target,$path,$step,$name,$sheet,$row,$type,$title,$status,$message,$date,$jsonPath,$json,$application,$artifact)
            ON CONFLICT(Id) DO UPDATE SET Title=excluded.Title,Status=excluded.Status,Message=excluded.Message,SnapshotJson=excluded.SnapshotJson;
            """;
        foreach(var p in new Dictionary<string,object>{["id"]=record.Id,["project"]=record.ProjectId,["target"]=record.UModelProjectId,["path"]=record.UModelProjectPath,
            ["step"]=record.Template.Step,["name"]=record.Template.Name,["sheet"]=record.Template.SourceSheet,["row"]=record.Template.SourceRow,["type"]=record.NativeType,
            ["title"]=record.Title,["status"]=record.Status,["message"]=record.Message,["date"]=record.CreatedUtc,["jsonPath"]=path,["json"]=json,["application"]=record.TargetApplication,["artifact"]=string.IsNullOrEmpty(record.ArtifactPath)?record.UModelProjectPath:record.ArtifactPath})cmd.Parameters.AddWithValue("$"+p.Key,p.Value);
        cmd.ExecuteNonQuery();
        foreach(var value in record.Values)
        {
            cmd.Parameters.Clear();cmd.CommandText="INSERT OR IGNORE INTO OOSEMProjectValues VALUES($project,$field,$value)";
            cmd.Parameters.AddWithValue("$project",record.ProjectId);cmd.Parameters.AddWithValue("$field",value.Key);cmd.Parameters.AddWithValue("$value",value.Value.Trim());cmd.ExecuteNonQuery();
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var old=File.Exists(path)?File.ReadAllBytes(path):null;var temp=path+".tmp";bool replaced=false;
        try { File.WriteAllText(temp,json);File.Move(temp,path,true);replaced=true;tx.Commit(); }
        catch { if(replaced){if(old is null)File.Delete(path);else File.WriteAllBytes(path,old);}throw; }
        finally { if(File.Exists(temp))File.Delete(temp); }
    }
}
