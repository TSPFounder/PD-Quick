using System.IO;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;
using SE_Library;

namespace PDQStudio.Services;

public sealed record ProjectWbsElementChoice(string WbsId, string WbsName, WBS_Element Element);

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
    public void Save(string project, WBS_Element element, bool isNew)
    {
        if (project == WbsStore.ReferenceProjectId) throw new InvalidOperationException("Standard reference elements are read-only.");
        ArgumentException.ThrowIfNullOrWhiteSpace(element.Name);
        if (!System.Text.RegularExpressions.Regex.IsMatch(element.Code, @"^(?:[1-9][0-9]*(\.[0-9]+)*|L\.[3-6](\.[0-9]+)*)$"))
            throw new ArgumentException("Enter a WBS code such as 1.0, 1.1, or an Appendix L code such as L.3.1.");
        if (!Enum.IsDefined(element.ElementType)) throw new ArgumentException("Select an element type.");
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
        if(isNew && File.Exists(path)) throw new IOException("An element JSON file already exists at this location.");
        var previous = File.Exists(path) ? File.ReadAllBytes(path) : null;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        var replaced=false;
        try
        {
            File.WriteAllText(temp,JsonConvert.SerializeObject(element,Formatting.Indented));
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
