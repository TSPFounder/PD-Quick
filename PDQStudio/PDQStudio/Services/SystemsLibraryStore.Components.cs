using Microsoft.Data.Sqlite;
using System.IO;
using Newtonsoft.Json.Linq;
using SE_Library;

namespace PDQStudio.Services;

public sealed record SystemComponentItem(string Id,string Name,string Description,string TypeName,string? OwnerSystemId);

public sealed partial class SystemsLibraryStore
{
    /// <summary>Backfills identity lists for existing owners without expanding their CAD graphs.</summary>
    public int InitializeComponentLists()
    {
        using var db=Open();
        var backup=DatabasePath+".component-lists-"+DateTime.UtcNow.ToString("yyyyMMddHHmmssfff")+".bak";
        using(var copy=new SqliteConnection("Data Source="+backup)){copy.Open();db.BackupDatabase(copy);}
        using var query=db.CreateCommand();query.CommandText="SELECT DISTINCT c.OwnerSystemId FROM SE_Component c JOIN SE_System s ON s.ID=c.OwnerSystemId WHERE s.ComponentsJson IS NULL";
        var ids=new List<string>();using(var reader=query.ExecuteReader())while(reader.Read())ids.Add(reader.GetString(0));
        using var tx=db.BeginTransaction();var files=new Dictionary<string,string>();
        foreach(var id in ids)
        {
            var array=new JArray();query.Transaction=tx;query.CommandText="SELECT ID,Name,Version,Description FROM SE_Component WHERE OwnerSystemId=$id ORDER BY Name COLLATE NOCASE,ID";query.Parameters.Clear();query.Parameters.AddWithValue("$id",id);
            using(var reader=query.ExecuteReader())while(reader.Read())array.Add(new JObject
            {
                ["ID"]=reader.GetString(0),["Name"]=reader.IsDBNull(1)?null:reader.GetString(1),["Version"]=reader.IsDBNull(2)?null:reader.GetString(2),["Description"]=reader.IsDBNull(3)?null:reader.GetString(3),
                ["MySystem"]=new JObject { ["ID"]=id },["MyCAD_Model"]=null,["Requirements"]=new JArray(),["Interfaces"]=new JArray(),["Parameters"]=new JArray(),["Tests"]=new JArray()
            });
            query.CommandText="UPDATE SE_System SET ComponentsJson=$json WHERE ID=$id";query.Parameters.AddWithValue("$json",array.ToString(Newtonsoft.Json.Formatting.None));query.ExecuteNonQuery();
            var path=GetJsonPath(id);if(File.Exists(path)){var data=JObject.Parse(File.ReadAllText(path));data["Components"]=array;files[path]=data.ToString(Newtonsoft.Json.Formatting.Indented);}
        }
        var replaced=new List<(string Path,byte[] Previous)>();
        try
        {
            foreach(var file in files){var previous=File.ReadAllBytes(file.Key);var temp=file.Key+".tmp";try{File.WriteAllText(temp,file.Value);File.Move(temp,file.Key,true);replaced.Add((file.Key,previous));}finally{if(File.Exists(temp))File.Delete(temp);}}
            tx.Commit();
        }
        catch{foreach(var file in replaced.AsEnumerable().Reverse())File.WriteAllBytes(file.Path,file.Previous);throw;}
        return ids.Count;
    }

    public static IReadOnlyDictionary<string,Type> ComponentTypes { get; } =
        new[] { typeof(SE_Component) }.Concat(typeof(Structures.StructuralElement).Assembly.GetTypes()
            .Where(t=>typeof(Structures.StructuralElement).IsAssignableFrom(t)&&!t.IsAbstract))
        .ToDictionary(t=>t.Name);

    private static void EnsureComponentSchema(SqliteConnection db)
    {
        using var cmd=db.CreateCommand();
        cmd.CommandText="""
            CREATE TABLE IF NOT EXISTS SE_Component(ID TEXT PRIMARY KEY,Name TEXT,Version TEXT,Description TEXT,
              OwnerSystemId TEXT REFERENCES SE_System(ID),ObjectTable TEXT NOT NULL,ObjectKey TEXT NOT NULL,
              JsonPath TEXT NOT NULL,DataJson TEXT NOT NULL,UNIQUE(ObjectTable,ObjectKey));
            CREATE TABLE IF NOT EXISTS ProjectComponent(ProjectId TEXT NOT NULL,ComponentId TEXT NOT NULL REFERENCES SE_Component(ID),
              PRIMARY KEY(ProjectId,ComponentId));
            INSERT OR IGNORE INTO ProjectComponent(ProjectId,ComponentId)
              SELECT p.ProjectId,c.ID FROM SE_Component c JOIN ProjectSystem p ON p.SystemId=c.OwnerSystemId;
            """;
        cmd.ExecuteNonQuery();
    }

    public IReadOnlyList<SystemComponentItem> LoadComponents(string projectId,string? systemId=null,bool available=false)
    {
        using var db=Open();using var cmd=db.CreateCommand();
        cmd.CommandText="""
            SELECT c.ID,c.Name,c.Description,c.ObjectTable,c.OwnerSystemId FROM SE_Component c
            JOIN ProjectComponent p ON p.ComponentId=c.ID WHERE p.ProjectId=$p
              AND (($available=1 AND c.OwnerSystemId IS NULL) OR ($available=0 AND c.OwnerSystemId=$s))
            ORDER BY c.Name COLLATE NOCASE,c.ID;
            """;
        cmd.Parameters.AddWithValue("$p",projectId);cmd.Parameters.AddWithValue("$s",(object?)systemId??DBNull.Value);cmd.Parameters.AddWithValue("$available",available?1:0);
        var items=new List<SystemComponentItem>();using var reader=cmd.ExecuteReader();while(reader.Read())items.Add(new(reader.GetString(0),reader.IsDBNull(1)?reader.GetString(0):reader.GetString(1),reader.IsDBNull(2)?"":reader.GetString(2),reader.GetString(3),reader.IsDBNull(4)?null:reader.GetString(4)));
        return items;
    }

    public SE_Component LoadComponent(string projectId,string componentId)
    {
        using var db=Open();using var cmd=db.CreateCommand();
        cmd.CommandText="SELECT c.ObjectTable,c.DataJson FROM SE_Component c JOIN ProjectComponent p ON p.ComponentId=c.ID WHERE c.ID=$id AND p.ProjectId=$p";
        cmd.Parameters.AddWithValue("$id",componentId);cmd.Parameters.AddWithValue("$p",projectId);
        using var reader=cmd.ExecuteReader();if(!reader.Read())throw new InvalidOperationException("The component is no longer available in this project.");
        if(!ComponentTypes.TryGetValue(reader.GetString(0),out var type))throw new InvalidDataException("Unsupported component type.");
        return (SE_Component)ObjectPropertyColumns.DeserializeObject(reader.GetString(1),type);
    }

    private static void RefreshComponentReferences(SqliteConnection db,SqliteTransaction? tx,SE_System system)
    {
        using var cmd=db.CreateCommand();cmd.Transaction=tx;
        cmd.CommandText="SELECT ID,Name,Version,Description FROM SE_Component WHERE OwnerSystemId=$s ORDER BY Name COLLATE NOCASE,ID";cmd.Parameters.AddWithValue("$s",system.ID!);
        system.Components.Clear();using var reader=cmd.ExecuteReader();
        while(reader.Read())system.Components.Add(new SE_Component { ID=reader.GetString(0),Name=reader.IsDBNull(1)?null:reader.GetString(1),Version=reader.IsDBNull(2)?null:reader.GetString(2),Description=reader.IsDBNull(3)?null:reader.GetString(3),
            MySystem=new SE_System { ID=system.ID,Name=system.Name,SystemType=system.SystemType },MyCAD_Model=null! });
    }

    public static bool CanUseLibraryComponent(Type type) =>
        SystemLibraryCatalog.IsObjectType(type) && !typeof(SE_System).IsAssignableFrom(type)
        && (!typeof(SE_Component).IsAssignableFrom(type) || ComponentTypes.Values.Contains(type));

    public string CreateLibraryComponent(string projectId, SystemLibraryType library, object model,
        string name, string description, SE_System? parentSystem = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (model.GetType() != library.Type || !CanUseLibraryComponent(library.Type))
            throw new ArgumentException("The selected library class cannot be saved as a component.");

        var component = model as SE_Component ?? new SE_Component
        {
            LibraryModel = new(library.Library, library.Type.FullName!, ObjectPropertyColumns.SerializeObject(model))
        };
        component.Name = name;
        component.Description = description;
        return CreateLibraryComponent(projectId, component, parentSystem);
    }

    public string CreateLibraryComponent(string projectId, SE_Component item, SE_System? parentSystem = null)
    {
        SaveComponentCore(projectId, parentSystem, item, isNew: true, detach: false);
        return item.ID!;
    }

    public void SaveComponent(string projectId, SE_System system, SE_Component item, bool isNew = false, bool detach = false) =>
        SaveComponentCore(projectId, system, item, isNew, detach);

    private void SaveComponentCore(string projectId, SE_System? system, SE_Component item, bool isNew, bool detach)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        if (system is not null) ValidateParent(projectId, system.ID!);
        else if (!isNew || detach) throw new ArgumentException("Select a parent system.");
        if(string.IsNullOrWhiteSpace(item.Name))throw new ArgumentException("Enter a component name.");
        if(!ComponentTypes.Values.Contains(item.GetType()))throw new ArgumentException("Choose a supported component type.");
        if(isNew)item.ID=Guid.NewGuid().ToString();
        ArgumentException.ThrowIfNullOrWhiteSpace(item.ID);
        var table=item.GetType().Name;var key="TemplateItemId";var path=Path.Combine(Path.GetDirectoryName(DatabasePath)!,"Components",item.ID+".json");
        var isTemplate=false;
        using(var db=Open())
        {
            using var check=db.CreateCommand();check.CommandText="SELECT ObjectTable,ObjectKey,JsonPath,OwnerSystemId FROM SE_Component c WHERE ID=$id AND EXISTS(SELECT 1 FROM ProjectComponent WHERE ComponentId=c.ID AND ProjectId=$p)";
            check.Parameters.AddWithValue("$id",item.ID);check.Parameters.AddWithValue("$p",projectId);
            using(var reader=check.ExecuteReader())
            {
                if(reader.Read())
                {
                    if(isNew)throw new InvalidOperationException("Component identity already exists.");
                    if(!reader.IsDBNull(3)&&reader.GetString(3)!=system?.ID)throw new InvalidOperationException("This component belongs to another system. Remove that relationship before adding it here.");
                    if(detach&&(reader.IsDBNull(3)||reader.GetString(3)!=system?.ID))throw new InvalidOperationException("The component is no longer assigned to this system.");
                    if(reader.GetString(0)!=table||reader.GetString(1)!=item.ID)throw new InvalidOperationException("The component's type or identity cannot be changed.");
                    path=reader.GetString(2);
                }
                else if(!isNew)throw new InvalidOperationException("The selected component no longer exists in this project.");
            }
            if(table!="SE_Component")
            {
                check.Parameters.Clear();check.CommandText=$"PRAGMA table_info([{table}])";var columns=new HashSet<string>();using(var reader=check.ExecuteReader())while(reader.Read())columns.Add(reader.GetString(1));
                if(columns.Count==0)
                {
                    check.CommandText=$"CREATE TABLE [{table}](ComponentId TEXT PRIMARY KEY REFERENCES SE_Component(ID),JsonPath TEXT NOT NULL)";check.ExecuteNonQuery();key="ComponentId";
                }
                else if(columns.Contains("TemplateItemId"))isTemplate=true;
                else if(columns.Contains("ComponentId"))key="ComponentId";
                else throw new InvalidOperationException("Unsupported component table layout.");
                ObjectPropertyColumns.Ensure(db,table,item.GetType(),isTemplate?new[]{"TemplateItemId","StabilizerId","ListName","JsonPath"}:new[]{"ComponentId","JsonPath"});
            }
            ObjectPropertyColumns.Ensure(db,"SE_Component",typeof(SE_Component),"ID","Name","Version","Description","OwnerSystemId","ObjectTable","ObjectKey","JsonPath","DataJson");
        }
        item.Name=item.Name.Trim();item.MySystem=detach || system is null ? null : new SE_System { ID=system.ID,Name=system.Name,SystemType=system.SystemType };
        item.MyCAD_Model??=new CAD.CAD_Model();
        if(detach&&item.MyCAD_Model.MySystem?.ID==system?.ID)item.MyCAD_Model.MySystem=null;
        var json=ObjectPropertyColumns.SerializeObject(item);
        void SaveRows(SqliteConnection db, SqliteTransaction tx)
        {
            using var cmd=db.CreateCommand();cmd.Transaction=tx;
            cmd.CommandText=isNew?"INSERT INTO SE_Component(ID,Name,Version,Description,OwnerSystemId,ObjectTable,ObjectKey,JsonPath,DataJson) VALUES($id,$name,$version,$description,$owner,$table,$id,$path,$json)":
                "UPDATE SE_Component SET Name=$name,Version=$version,Description=$description,OwnerSystemId=$owner,DataJson=$json WHERE ID=$id AND (OwnerSystemId IS NULL OR OwnerSystemId=$system)";
            foreach(var v in new (string,object?)[]{("$id",item.ID),("$name",item.Name),("$version",item.Version),("$description",item.Description),("$owner",detach?null:system?.ID),("$table",table),("$path",path),("$json",json),("$system",system?.ID)})cmd.Parameters.AddWithValue(v.Item1,v.Item2??DBNull.Value);
            if(cmd.ExecuteNonQuery()!=1)throw new InvalidOperationException("The component's assignment changed. Refresh and try again.");
            cmd.Parameters.Clear();
            cmd.CommandText = system is null
                ? "INSERT INTO ProjectComponent(ProjectId,ComponentId) VALUES($project,$id)"
                : "INSERT OR IGNORE INTO ProjectComponent(ProjectId,ComponentId) SELECT ProjectId,$id FROM ProjectSystem WHERE SystemId=$s";
            cmd.Parameters.AddWithValue("$id",item.ID);
            if (system is null) cmd.Parameters.AddWithValue("$project", projectId);
            else cmd.Parameters.AddWithValue("$s",system.ID!);
            cmd.ExecuteNonQuery();
            var reference=new SE_Component { ID=item.ID,Name=item.Name,Version=item.Version,Description=item.Description,MySystem=item.MySystem,MyCAD_Model=item.MyCAD_Model,LibraryModel=item.LibraryModel };
            reference.Requirements.AddRange(item.Requirements);reference.Interfaces.AddRange(item.Interfaces);reference.Parameters.AddRange(item.Parameters);reference.Tests.AddRange(item.Tests);
            ObjectPropertyColumns.Save(db,tx,"SE_Component","ID",item.ID!,reference,"ID","Name","Version","Description","OwnerSystemId","ObjectTable","ObjectKey","JsonPath","DataJson");
            if(table!="SE_Component")
            {
                if(isNew)
                {
                    cmd.Parameters.Clear();cmd.CommandText=isTemplate?$"INSERT INTO [{table}](TemplateItemId,StabilizerId,ListName,JsonPath) VALUES($id,$s,'Components',$path)":$"INSERT INTO [{table}](ComponentId,JsonPath) VALUES($id,$path)";
                    cmd.Parameters.AddWithValue("$id",item.ID);// The legacy template table requires an owner key even for standalone components.
                    // An empty key leaves this row outside every stabilizer template.
                    cmd.Parameters.AddWithValue("$s",system?.ID ?? "");cmd.Parameters.AddWithValue("$path",path);cmd.ExecuteNonQuery();
                }
                ObjectPropertyColumns.Save(db,tx,table,key,item.ID!,item,isTemplate?new[]{"TemplateItemId","StabilizerId","ListName","JsonPath"}:new[]{"ComponentId","JsonPath"});
            }
        }
        var files = new Dictionary<string, string> { [path] = json };
        if (system is not null) UpdateCore(projectId, system, SaveRows, files);
        else
        {
            using var db = Open();
            using var tx = db.BeginTransaction();
            SaveRows(db, tx);
            CommitWithJsonFiles(tx, files);
        }
    }
}
