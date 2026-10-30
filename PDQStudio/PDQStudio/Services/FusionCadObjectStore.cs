using System.IO;
using CAD;
using Microsoft.Data.Sqlite;

namespace PDQStudio.Services;
public sealed record FusionCadObject(string Id, string Kind, string Name, string JsonPath, object Model, string? DesignId = null);
public sealed partial class FusionCadObjectStore
{
    public static readonly IReadOnlyDictionary<string,Type> ObjectTypes = new Dictionary<string,Type>
    {
        ["Part"]=typeof(CAD_Part), ["Assembly"]=typeof(CAD_Assembly), ["Drawing"]=typeof(CAD_Drawing),
        ["Hybrid"]=typeof(CAD_Model), ["Electronics"]=typeof(CAD_Model), ["Electronics Library"]=typeof(CAD_Library)
    };
    private readonly string _database;
    public FusionCadObjectStore(string? database=null) => _database=Path.GetFullPath(database ?? SystemsLibraryStore.DefaultPath);
    /// <summary>Create all CAD object tables even before the Fusion editor is used.</summary>
    public void Initialize()
    {
        foreach (var type in ObjectTypes.Values.Distinct())
        {
            using var db = Open(type);
        }
    }
    internal void InitializeAssembly() { using var db=Open(typeof(CAD_Assembly)); }

    private SqliteConnection Open(Type type)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_database)!);
        var db=new SqliteConnection(new SqliteConnectionStringBuilder { DataSource=_database,Pooling=false }.ToString());
        try
        {
            db.Open(); using var cmd=db.CreateCommand();
            cmd.CommandText=$"CREATE TABLE IF NOT EXISTS [{type.Name}](RecordId TEXT PRIMARY KEY,ProjectId TEXT NOT NULL,FusionProjectId TEXT NOT NULL,DesignId TEXT,DesignKind TEXT NOT NULL,DisplayName TEXT NOT NULL,JsonPath TEXT NOT NULL,DataJson TEXT NOT NULL)";
            cmd.ExecuteNonQuery();
            cmd.CommandText=$"PRAGMA table_info([{type.Name}])";
            using (var reader=cmd.ExecuteReader())
            {
                var hasDesignId=false;
                while(reader.Read()) hasDesignId|=string.Equals(reader.GetString(1),"DesignId",StringComparison.OrdinalIgnoreCase);
                reader.Close();
                if(!hasDesignId) { cmd.CommandText=$"ALTER TABLE [{type.Name}] ADD COLUMN DesignId TEXT"; cmd.ExecuteNonQuery(); }
            }
            ObjectPropertyColumns.Ensure(db,type.Name,type);
            // ProjectId is the owning PD Quick/RocketSim project; FusionProjectId identifies its Fusion project.
            cmd.CommandText = $"CREATE INDEX IF NOT EXISTS [IX_{type.Name}_ProjectId_FusionProjectId] ON [{type.Name}](ProjectId,FusionProjectId)";
            cmd.ExecuteNonQuery();
            cmd.CommandText = $"CREATE INDEX IF NOT EXISTS [IX_{type.Name}_ProjectId_DesignId] ON [{type.Name}](ProjectId,DesignId)";
            cmd.ExecuteNonQuery();
            return db;
        }
        catch { db.Dispose(); throw; }
    }
    public FusionCadObject Save(SavedFusionProject project,string kind,object model,string? id=null,string? designId=null)
    {
        var type=ObjectTypes[kind];
        if(model.GetType()!=type) throw new ArgumentException("The object does not match the selected design type.");
        var name=(string?)(type.GetProperty("Name") ?? type.GetProperty("Title"))?.GetValue(model);
        if(string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Enter a Name or Title.");
        ArgumentException.ThrowIfNullOrWhiteSpace(project.ProjectId); ArgumentException.ThrowIfNullOrWhiteSpace(project.FusionId);
        var isNew=id is null; id ??=Guid.NewGuid().ToString();
        if(!Guid.TryParse(id,out var guid)) throw new ArgumentException("Invalid object identity.");
        var path=Path.Combine(Path.GetDirectoryName(_database)!,"FusionObjects",type.Name,guid.ToString()+".json");
        if(model is CAD_Assembly assembly)assembly.AssemblyId=id;
        // Inline equipment must also be available to Make and the Add Existing Item picker.
        var tools = (type.GetProperty("ManufacturingTools")?.GetValue(model) as IEnumerable<ManufacturingTool>)?.ToList()
            ?? new List<ManufacturingTool>();
        if (tools.Select(tool => tool.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() != tools.Count)
            throw new ArgumentException("The same manufacturing tool cannot be assigned twice.");
        var toolStore = new ManufacturingToolStore(_database);
        if (tools.Count > 0) toolStore.Initialize();
        if (model is CAD_Part { MyAssembly.AssemblyId: { } parentId } && parentId.StartsWith(PendingDesignPrefix, StringComparison.Ordinal)) InitializeAssembly();
        using var db=Open(type); using var tx=db.BeginTransaction(); using var cmd=db.CreateCommand(); cmd.Transaction=tx;
        var pending=new List<(CAD_Assembly Assembly,string Marker)>();
        var originalAssembly=model as CAD_Assembly;
        var originalParent=originalAssembly?.MyParentAssembly;
        var originalSubassemblyFlag=originalAssembly?.IsSubAssembly;
        var originalChildren=originalAssembly?.MySubassemblies.Select(c => (Child:c,Parent:c.MyParentAssembly,Flag:c.IsSubAssembly)).ToList();
        bool committed=false;
        try
        {
        var files=new Dictionary<string,string>();
        if(model is CAD_Assembly a)
        {
            MaterializeDesignReference(db,tx,project,a.MyParentAssembly,files,pending);
            foreach(var child in a.MySubassemblies) MaterializeDesignReference(db,tx,project,child,files,pending);
            foreach(var file in SynchronizeAssemblies(db,tx,project.ProjectId,id,a)) files[file.Key]=file.Value;
        }
        else if(model is CAD_Part part) MaterializeDesignReference(db,tx,project,part.MyAssembly,files,pending);
        var json=ObjectPropertyColumns.SerializeObject(model);
        cmd.CommandText=isNew
            ? $"INSERT INTO [{type.Name}](RecordId,ProjectId,FusionProjectId,DesignId,DesignKind,DisplayName,JsonPath,DataJson) VALUES($id,$p,$f,$d,$k,$n,$path,$json)"
            : $"UPDATE [{type.Name}] SET FusionProjectId=$f,DesignId=$d,DisplayName=$n,DataJson=$json WHERE RecordId=$id AND ProjectId=$p AND DesignKind=$k";
        cmd.Parameters.AddWithValue("$id",id); cmd.Parameters.AddWithValue("$p",project.ProjectId); cmd.Parameters.AddWithValue("$f",project.FusionId);
        cmd.Parameters.AddWithValue("$k",kind); cmd.Parameters.AddWithValue("$n",name); cmd.Parameters.AddWithValue("$path",path);cmd.Parameters.AddWithValue("$json",json);
        cmd.Parameters.AddWithValue("$d",(object?)designId??DBNull.Value);
        if(cmd.ExecuteNonQuery()!=1) throw new InvalidOperationException("This object is no longer part of this Fusion project.");
        ObjectPropertyColumns.Save(db,tx,type.Name,"RecordId",id,model);
        foreach (var tool in tools)
        {
            var export = toolStore.SaveInTransaction(db, tx, project.ProjectId, tool);
            files[export.Key] = export.Value;
        }
        files[path]=json;
        var written=new List<(string Path,byte[]? Previous)>();
        try
        {
            foreach(var file in files)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file.Key)!);
                var previous=File.Exists(file.Key)?File.ReadAllBytes(file.Key):null;
                if(file.Key==path&&isNew&&previous is not null)throw new IOException("The JSON file already exists.");
                var temp=file.Key+"."+Guid.NewGuid().ToString("N")+".tmp";
                try{File.WriteAllText(temp,file.Value);File.Move(temp,file.Key,true);written.Add((file.Key,previous));}
                finally{if(File.Exists(temp))File.Delete(temp);}
            }
            tx.Commit(); committed=true;
        }
        catch{foreach(var file in written.AsEnumerable().Reverse()){if(file.Previous is null)File.Delete(file.Path);else File.WriteAllBytes(file.Path,file.Previous);}throw;}
        if(designId is not null)DetachOtherDesignObjects(project,designId,id,type);
        return new(id,kind,name,path,model,designId);
        }
        finally
        {
            if(!committed)
            {
                foreach(var item in pending) item.Assembly.AssemblyId=item.Marker;
                if(originalAssembly is not null)
                {
                    originalAssembly.MyParentAssembly=originalParent;
                    originalAssembly.IsSubAssembly=originalSubassemblyFlag!.Value;
                    foreach(var item in originalChildren!) { item.Child.MyParentAssembly=item.Parent; item.Child.IsSubAssembly=item.Flag; }
                }
            }
        }
    }
    public List<FusionCadObject> Load(SavedFusionProject project)
    {
        var rows=new List<FusionCadObject>();
        foreach(var type in ObjectTypes.Values.Distinct())
        {
            using var db=Open(type); using var cmd=db.CreateCommand();
            cmd.CommandText=$"SELECT RecordId,DesignKind,DisplayName,JsonPath,DataJson,DesignId FROM [{type.Name}] WHERE ProjectId=$p AND FusionProjectId=$f";
            cmd.Parameters.AddWithValue("$p",project.ProjectId);cmd.Parameters.AddWithValue("$f",project.FusionId);
            using var reader=cmd.ExecuteReader();
            while(reader.Read()) rows.Add(new(reader.GetString(0),reader.GetString(1),reader.GetString(2),reader.GetString(3),Hydrate(db,project.ProjectId,reader.GetString(0),reader.GetString(4),type),reader.IsDBNull(5)?null:reader.GetString(5)));
        }
        return rows;
    }
    public List<FusionCadObject> LoadForProject(string projectId,string kind)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        if(!ObjectTypes.TryGetValue(kind,out var type))throw new ArgumentException("Choose a supported design type.",nameof(kind));
        using var db=Open(type);using var cmd=db.CreateCommand();
        cmd.CommandText=$"SELECT RecordId,DesignKind,DisplayName,JsonPath,DataJson,DesignId FROM [{type.Name}] WHERE ProjectId=$p AND DesignKind=$k ORDER BY DisplayName COLLATE NOCASE";
        cmd.Parameters.AddWithValue("$p",projectId);cmd.Parameters.AddWithValue("$k",kind);
        using var reader=cmd.ExecuteReader();var rows=new List<FusionCadObject>();
        while(reader.Read())rows.Add(new(reader.GetString(0),reader.GetString(1),reader.GetString(2),reader.GetString(3),
            Hydrate(db,projectId,reader.GetString(0),reader.GetString(4),type),reader.IsDBNull(5)?null:reader.GetString(5)));
        return rows;
    }
    public FusionCadObject? LoadForDesign(SavedFusionProject project,string designId)
    {
        foreach(var type in ObjectTypes.Values.Distinct())
        {
            using var db=Open(type);using var cmd=db.CreateCommand();
            cmd.CommandText=$"SELECT RecordId,DesignKind,DisplayName,JsonPath,DataJson,DesignId FROM [{type.Name}] WHERE ProjectId=$p AND DesignId=$d LIMIT 1";
            cmd.Parameters.AddWithValue("$p",project.ProjectId);cmd.Parameters.AddWithValue("$d",designId);
            using var reader=cmd.ExecuteReader();
            if(reader.Read())return new(reader.GetString(0),reader.GetString(1),reader.GetString(2),reader.GetString(3),
                Hydrate(db,project.ProjectId,reader.GetString(0),reader.GetString(4),type),reader.GetString(5));
        }
        return null;
    }
    private void DetachOtherDesignObjects(SavedFusionProject project,string designId,string recordId,Type savedType)
    {
        foreach(var type in ObjectTypes.Values.Distinct())
        {
            using var db=Open(type);using var cmd=db.CreateCommand();
            cmd.CommandText=type==savedType
                ? $"UPDATE [{type.Name}] SET DesignId=NULL WHERE ProjectId=$p AND DesignId=$d AND RecordId<>$id"
                : $"UPDATE [{type.Name}] SET DesignId=NULL WHERE ProjectId=$p AND DesignId=$d";
            cmd.Parameters.AddWithValue("$p",project.ProjectId);cmd.Parameters.AddWithValue("$d",designId);cmd.Parameters.AddWithValue("$id",recordId);
            cmd.ExecuteNonQuery();
        }
    }
}
