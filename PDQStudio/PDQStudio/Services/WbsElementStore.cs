using System.IO;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SE_Library;

namespace PDQStudio.Services;

public sealed record ProjectWbsElementChoice(string WbsId, string WbsName, WBS_Element Element);
public sealed record WbsWorkItem(string Type, string Id, string Name)
{
    public override string ToString() => $"{Type}: {Name}";
}

public sealed class WbsElementStore
{
    private readonly string _database;
    public WbsElementStore(string database) => _database = Path.GetFullPath(database);
    public string JsonPath(string id)
    {
        if (!Guid.TryParse(id, out var guid)) throw new ArgumentException("Invalid element identity.");
        return Path.Combine(Path.GetDirectoryName(_database)!, "WBS", "Elements", guid.ToString() + ".json");
    }
    private SqliteConnection Connect()
    {
        var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = _database, Pooling = false, ForeignKeys = true }.ToString());
        try
        {
            db.Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS WBS_Element (
                    Id TEXT PRIMARY KEY, WbsId TEXT NOT NULL REFERENCES WBS(Id),
                    Name TEXT NOT NULL, Description TEXT NOT NULL, Code TEXT NOT NULL,
                    ElementType INTEGER NOT NULL, JsonPath TEXT NOT NULL UNIQUE,
                    UNIQUE(WbsId,Code));
                CREATE TABLE IF NOT EXISTS WBS_Element_WorkItem (
                    ElementId TEXT NOT NULL REFERENCES WBS_Element(Id) ON DELETE CASCADE,
                    ItemType TEXT NOT NULL, ItemId TEXT NOT NULL, ItemName TEXT NOT NULL,
                    PRIMARY KEY(ElementId, ItemType, ItemId));
                """;
            cmd.ExecuteNonQuery();
            return db;
        }
        catch { db.Dispose(); throw; }
    }
    private static void CheckOwner(SqliteConnection db, SqliteTransaction tx, string project, string wbs)
    {
        using var cmd = db.CreateCommand(); cmd.Transaction = tx;
        cmd.CommandText = "SELECT COUNT(*) FROM WBS WHERE Id=$id AND ProjectId=$project";
        cmd.Parameters.AddWithValue("$id", wbs); cmd.Parameters.AddWithValue("$project", project);
        if (Convert.ToInt64(cmd.ExecuteScalar()) != 1) throw new InvalidOperationException("This WBS is no longer in the project.");
    }
    public List<WBS_Element> Load(string project, string wbs)
    {
        using var db = Connect(); using var tx = db.BeginTransaction(); CheckOwner(db,tx,project,wbs);
        using var cmd = db.CreateCommand(); cmd.Transaction = tx;
        cmd.CommandText = "SELECT Id,WbsId,Name,Description,Code,ElementType FROM WBS_Element WHERE WbsId=$wbs ORDER BY Code";
        cmd.Parameters.AddWithValue("$wbs", wbs);
        using var reader = cmd.ExecuteReader(); var rows = new List<WBS_Element>();
        while(reader.Read()) rows.Add(new() { Id=reader.GetString(0),WbsId=reader.GetString(1),Name=reader.GetString(2),Description=reader.GetString(3),Code=reader.GetString(4),ElementType=(MissionElement.ElementTypeEnum)reader.GetInt32(5) });
        // Preserve hierarchy order: 1.2 precedes 1.10; Appendix L retains its source identifiers.
        return rows.OrderBy(x => string.Join(".", x.Code.Split('.').Select(p => p.PadLeft(12, '0'))), StringComparer.Ordinal).ToList();
    }
    public IReadOnlyList<ProjectWbsElementChoice> LoadProjectElements(string project)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(project);
        return new WbsStore(_database).Load(project)
            .Where(wbs => wbs.ProjectId == project && !wbs.IsReference)
            .SelectMany(wbs => Load(project, wbs.Id).Select(element => new ProjectWbsElementChoice(wbs.Id, wbs.Name, element)))
            .OrderBy(choice => choice.WbsName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(choice => string.Join(".", choice.Element.Code.Split('.').Select(part => part.PadLeft(12, '0'))), StringComparer.Ordinal)
            .ToList();
    }
    public IReadOnlyList<WbsWorkItem> LoadWorkItems(string project, string wbs, string elementId)
    {
        using var db = Connect(); using var tx = db.BeginTransaction(); CheckOwner(db, tx, project, wbs);
        using var cmd = db.CreateCommand(); cmd.Transaction = tx;
        cmd.CommandText = "SELECT i.ItemType,i.ItemId,i.ItemName FROM WBS_Element_WorkItem i JOIN WBS_Element e ON e.Id=i.ElementId WHERE e.Id=$id AND e.WbsId=$wbs ORDER BY i.ItemType,i.ItemName";
        cmd.Parameters.AddWithValue("$id", elementId); cmd.Parameters.AddWithValue("$wbs", wbs);
        using var r = cmd.ExecuteReader(); var result = new List<WbsWorkItem>();
        while (r.Read()) result.Add(new(r.GetString(0),r.GetString(1),r.GetString(2)));
        return result;
    }
    public IReadOnlyList<WbsWorkItem> AvailableWorkItems(string project)
    {
        using var db=Connect(); var result=new List<WbsWorkItem>();
        var queries = new (string Type, string Table, string Sql)[] {
            ("Design","Designs","SELECT Id,Name FROM Designs WHERE ProjectId=$p"),
            ("Analysis","Analyses","SELECT Id,Name FROM Analyses WHERE ProjectId=$p"),
            ("Simulation","Simulations","SELECT Id,Name FROM Simulations WHERE ProjectId=$p"),
            ("Mission","Missions","SELECT MissionID,MissionName FROM Missions WHERE ProjectId=$p"),
            ("System","ProjectSystem","SELECT s.ID,s.Name FROM SE_System s JOIN ProjectSystem p ON p.SystemId=s.ID WHERE p.ProjectId=$p"),
            ("Requirement","Requirements","SELECT r.RequirementID,r.Title FROM Requirements r JOIN Missions m ON m.MissionID=r.MissionID WHERE m.ProjectId=$p"),
            ("Make","ManufacturingTools","SELECT Id,Name FROM ManufacturingTools WHERE ProjectId=$p") };
        foreach(var (type,table,sql) in queries)
        {
            using var exists=db.CreateCommand(); exists.CommandText="SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name=$t"; exists.Parameters.AddWithValue("$t",table);
            if(Convert.ToInt64(exists.ExecuteScalar())==0) continue;
            using var cmd=db.CreateCommand(); cmd.CommandText=sql; cmd.Parameters.AddWithValue("$p",project);
            using var r=cmd.ExecuteReader(); while(r.Read()) if(!r.IsDBNull(0)) result.Add(new(type,r.GetString(0),r.IsDBNull(1)?r.GetString(0):r.GetString(1)));
        }
        return result.OrderBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).ToList();
    }
    public void Save(string project, WBS_Element element, bool isNew, IReadOnlyList<WbsWorkItem>? workItems = null)
    {
        if (project == WbsStore.ReferenceProjectId) throw new InvalidOperationException("Standard reference elements are read-only.");
        ArgumentException.ThrowIfNullOrWhiteSpace(element.Name);
        if (!System.Text.RegularExpressions.Regex.IsMatch(element.Code, @"^(?:[1-9][0-9]*(\.[0-9]+)*|L\.[3-6](\.[0-9]+)*)$"))
            throw new ArgumentException("Enter a WBS code such as 1.0, 1.1, or an Appendix L code such as L.3.1.");
        if (!Enum.IsDefined(element.ElementType)) throw new ArgumentException("Select an element type.");
        if(workItems is not null)
        {
            var available=AvailableWorkItems(project).Select(x=>(x.Type,x.Id)).ToHashSet();
            if(workItems.Any(x=>!available.Contains((x.Type,x.Id)))) throw new InvalidOperationException("A selected work item is no longer in this project.");
        }
        var path = JsonPath(element.Id);
        using var db = Connect(); using var tx = db.BeginTransaction(); CheckOwner(db,tx,project,element.WbsId);
        using var cmd = db.CreateCommand(); cmd.Transaction = tx;
        cmd.CommandText = isNew
            ? "INSERT INTO WBS_Element(Id,WbsId,Name,Description,Code,ElementType,JsonPath) VALUES($id,$wbs,$name,$description,$code,$type,$path)"
            : "UPDATE WBS_Element SET Name=$name,Description=$description,Code=$code,ElementType=$type WHERE Id=$id AND WbsId=$wbs";
        cmd.Parameters.AddWithValue("$id",element.Id); cmd.Parameters.AddWithValue("$wbs",element.WbsId);
        cmd.Parameters.AddWithValue("$name",element.Name.Trim()); cmd.Parameters.AddWithValue("$description",element.Description);
        cmd.Parameters.AddWithValue("$code",element.Code); cmd.Parameters.AddWithValue("$type",(int)element.ElementType); cmd.Parameters.AddWithValue("$path",path);
        if(cmd.ExecuteNonQuery()!=1) throw new InvalidOperationException("The element no longer exists.");
        if(workItems is not null)
        {
            using var clear=db.CreateCommand(); clear.Transaction=tx; clear.CommandText="DELETE FROM WBS_Element_WorkItem WHERE ElementId=$id"; clear.Parameters.AddWithValue("$id",element.Id); clear.ExecuteNonQuery();
            foreach(var item in workItems.DistinctBy(x=>(x.Type,x.Id)))
            {
                using var add=db.CreateCommand(); add.Transaction=tx; add.CommandText="INSERT INTO WBS_Element_WorkItem(ElementId,ItemType,ItemId,ItemName) VALUES($id,$type,$item,$name)";
                add.Parameters.AddWithValue("$id",element.Id); add.Parameters.AddWithValue("$type",item.Type); add.Parameters.AddWithValue("$item",item.Id); add.Parameters.AddWithValue("$name",item.Name); add.ExecuteNonQuery();
            }
        }
        if(isNew && File.Exists(path)) throw new IOException("An element JSON file already exists at this location.");
        var previous = File.Exists(path) ? File.ReadAllBytes(path) : null;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        var replaced=false;
        try
        {
            using var links=db.CreateCommand(); links.Transaction=tx; links.CommandText="SELECT ItemType,ItemId,ItemName FROM WBS_Element_WorkItem WHERE ElementId=$id ORDER BY ItemType,ItemName"; links.Parameters.AddWithValue("$id",element.Id);
            var savedItems=new List<WbsWorkItem>(); using(var reader=links.ExecuteReader()) while(reader.Read()) savedItems.Add(new(reader.GetString(0),reader.GetString(1),reader.GetString(2)));
            var json=JObject.FromObject(element); json["WorkItems"]=JArray.FromObject(savedItems);
            File.WriteAllText(temp,json.ToString(Formatting.Indented));
            File.Move(temp,path,true); replaced=true;
            tx.Commit();
        }
        catch
        {
            if(replaced) { if(previous is null) File.Delete(path); else File.WriteAllBytes(path,previous); }
            throw;
        }
        finally { if(File.Exists(temp)) File.Delete(temp); }
    }
    public void Remove(string project, WBS_Element element)
    {
        if (project == WbsStore.ReferenceProjectId) throw new InvalidOperationException("Standard reference elements are read-only.");
        var path=JsonPath(element.Id);
        using var db=Connect(); using var tx=db.BeginTransaction(); CheckOwner(db,tx,project,element.WbsId);
        using var cmd=db.CreateCommand(); cmd.Transaction=tx;
        cmd.CommandText="DELETE FROM WBS_Element WHERE Id=$id AND WbsId=$wbs";
        cmd.Parameters.AddWithValue("$id",element.Id); cmd.Parameters.AddWithValue("$wbs",element.WbsId);
        if(cmd.ExecuteNonQuery()!=1) throw new InvalidOperationException("The element no longer exists.");
        var previous=File.Exists(path)?File.ReadAllBytes(path):null;
        File.Delete(path);
        try { tx.Commit(); }
        catch { if(previous is not null) File.WriteAllBytes(path,previous); throw; }
    }
}
