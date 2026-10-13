using Microsoft.Data.Sqlite;
using Newtonsoft.Json.Linq;
using PDQStudio.Services;
using SE_Library;
using Structures;

internal static class ComponentMigration
{
    public static void Verify(string database)
    {
        using var db=new SqliteConnection(new SqliteConnectionStringBuilder { DataSource=Path.GetFullPath(database),Mode=SqliteOpenMode.ReadOnly,Pooling=false }.ToString());db.Open();
        var types=typeof(StructuralElement).Assembly.GetTypes().Where(t=>typeof(StructuralElement).IsAssignableFrom(t)&&!t.IsAbstract).ToDictionary(t=>t.Name);
        var rows=new List<(string Id,string Table,string Owner)>();
        using(var cmd=db.CreateCommand()){cmd.CommandText="SELECT ID,ObjectTable,OwnerSystemId FROM SE_Component";using var reader=cmd.ExecuteReader();while(reader.Read())rows.Add((reader.GetString(0),reader.GetString(1),reader.GetString(2)));}
        foreach(var row in rows)
        {
            var component=(StructuralElement)Activator.CreateInstance(types[row.Table])!;
            ObjectPropertyColumns.Restore(db,row.Table,"TemplateItemId",row.Id,component,"TemplateItemId","StabilizerId","ListName","JsonPath");
            if(component.ID!=row.Id||component.MySystem?.ID!=row.Owner||string.IsNullOrEmpty(component.Name))throw new Exception("Component property reload failed: "+row.Id);
        }
        using(var cmd=db.CreateCommand())
        {
            cmd.CommandText="SELECT count(*) FROM sqlite_master WHERE type='table' AND name='HorizontalStabilizer'";
            if(Convert.ToInt32(cmd.ExecuteScalar())>0)
            {
                cmd.CommandText="SELECT ID,JsonPath FROM HorizontalStabilizer";var stabilizers=new List<(string Id,string Path)>();using(var reader=cmd.ExecuteReader())while(reader.Read())stabilizers.Add((reader.GetString(0),reader.GetString(1)));
                foreach(var row in stabilizers)
                {
                    var model=new AircraftObjects.HorizontalStabilizer();ObjectPropertyColumns.Restore(db,"HorizontalStabilizer","ID",row.Id,model,"ID","ProjectId","JsonPath","AssemblyRecordId");
                    var json=(AircraftObjects.HorizontalStabilizer)ObjectPropertyColumns.DeserializeObject(File.ReadAllText(row.Path),typeof(AircraftObjects.HorizontalStabilizer));
                    if(model.Spars.Any(s=>string.IsNullOrEmpty(s.ID)||s.MySystem==null)||json.Spars.Any(s=>string.IsNullOrEmpty(s.ID)||s.MySystem==null))throw new Exception("Stabilizer component inheritance reload failed.");
                }
            }
        }
        Console.WriteLine("Component property columns and stabilizer JSON reload checks passed: "+rows.Count+" records.");
    }

    public static void Run(string database)
    {
        database=Path.GetFullPath(database);
        if(!File.Exists(database))throw new FileNotFoundException(database);
        ComponentChecks.Run();
        using var db=new SqliteConnection(new SqliteConnectionStringBuilder { DataSource=database, ForeignKeys=true, Pooling=false }.ToString()); db.Open();
        var backup=database+".components-"+DateTime.UtcNow.ToString("yyyyMMddHHmmssfff")+".bak";
        using(var copy=new SqliteConnection("Data Source="+backup)){copy.Open();db.BackupDatabase(copy);}
        var types=typeof(StructuralElement).Assembly.GetTypes().Where(t=>typeof(StructuralElement).IsAssignableFrom(t)&&!t.IsAbstract).ToDictionary(t=>t.Name);
        var tables=new List<string>();
        using(var cmd=db.CreateCommand()){cmd.CommandText="SELECT name FROM sqlite_master WHERE type='table'";using var reader=cmd.ExecuteReader();while(reader.Read())tables.Add(reader.GetString(0));}
        var entries=new List<(string Table,Type Type,string Id,string Path)>();
        foreach(var table in tables.Where(types.ContainsKey))
        {
            var columns=new List<string>();using var cmd=db.CreateCommand();cmd.CommandText=$"PRAGMA table_info([{table}])";
            using(var reader=cmd.ExecuteReader())while(reader.Read())columns.Add(reader.GetString(1));
            if(!columns.Contains("TemplateItemId")||!columns.Contains("JsonPath"))throw new InvalidDataException("Unsupported structural table layout: "+table);
            cmd.CommandText=$"SELECT TemplateItemId,JsonPath FROM [{table}]";using var rows=cmd.ExecuteReader();while(rows.Read())entries.Add((table,types[table],rows.GetString(0),rows.GetString(1)));
        }
        using(var cmd=db.CreateCommand())
        {
            cmd.CommandText="CREATE TABLE IF NOT EXISTS SE_Component(ID TEXT PRIMARY KEY,Name TEXT,Version TEXT,Description TEXT,OwnerSystemId TEXT REFERENCES SE_System(ID),ObjectTable TEXT NOT NULL,ObjectKey TEXT NOT NULL,JsonPath TEXT NOT NULL,DataJson TEXT NOT NULL,UNIQUE(ObjectTable,ObjectKey));";cmd.ExecuteNonQuery();
        }
        ObjectPropertyColumns.Ensure(db,"SE_Component",typeof(SE_Component),"ID","Name","Version","Description","OwnerSystemId","ObjectTable","ObjectKey","JsonPath","DataJson");
        foreach(var table in entries.Select(e=>e.Table).Distinct())ObjectPropertyColumns.Ensure(db,table,types[table],"TemplateItemId","StabilizerId","ListName","JsonPath");
        // This is an additive one-time migration, not a replacement for editing stores.
        // Preserve user edits and avoid regenerating aggregate snapshots on repeat runs.
        if(entries.Count>0)
        {
            var complete=true;
            foreach(var entry in entries)
            {
                using var check=db.CreateCommand();check.CommandText=$"SELECT count(*) FROM [{entry.Table}] t JOIN SE_Component c ON c.ID=t.TemplateItemId AND c.ObjectTable=$table AND c.ObjectKey=t.TemplateItemId WHERE t.TemplateItemId=$id AND t.ID=t.TemplateItemId AND t.Name IS NOT NULL AND t.MySystemJson IS NOT NULL";
                check.Parameters.AddWithValue("$table",entry.Table);check.Parameters.AddWithValue("$id",entry.Id);
                if(Convert.ToInt32(check.ExecuteScalar())!=1){complete=false;break;}
            }
            if(complete){Console.WriteLine("Component migration already complete; records and JSON edits preserved. Backup: "+backup);return;}
        }
        // Ownership is an identity reference, not a recursively expanded system aggregate.
        var systems=new Dictionary<string,SE_System>();
        using(var command=db.CreateCommand())
        {
            command.CommandText="SELECT ID,Name,Description,SystemType FROM SE_System";
            using var reader=command.ExecuteReader();
            while(reader.Read())systems[reader.GetString(0)]=new SE_System { ID=reader.GetString(0),Name=reader.GetString(1),Description=reader.GetString(2),SystemType=(SE_System.SystemTypeEnum)reader.GetInt32(3) };
        }
        var parents=new Dictionary<string,string>();
        if(tables.Contains("SystemSubsystem"))using(var command=db.CreateCommand())
        {
            command.CommandText="SELECT ChildSystemId,ParentSystemId FROM SystemSubsystem ORDER BY ChildSystemId,ParentSystemId";
            using var reader=command.ExecuteReader();while(reader.Read())parents.TryAdd(reader.GetString(0),reader.GetString(1));
        }
        var identity=new Dictionary<(string System,string Name),string>();
        var files=new Dictionary<string,string>();
        using var tx=db.BeginTransaction();
        foreach(var entry in entries)
        {
            var item=(StructuralElement)Activator.CreateInstance(entry.Type)!;
            ObjectPropertyColumns.Restore(db,entry.Table,"TemplateItemId",entry.Id,item,"TemplateItemId","StabilizerId","ListName","JsonPath");
            if(!string.IsNullOrEmpty(item.ID)&&item.ID!=entry.Id)throw new InvalidDataException("Component identity differs from existing record key: "+entry.Id);
            item.ID=entry.Id;item.Name??=item.MyCAD_Model.Name;item.Version??=item.MyCAD_Model.Version;item.Description??=item.MyCAD_Model.Description;
            var represented=item.MyCAD_Model.MySystem;
            if(represented?.ID is { } rid)
            {
                identity[(rid,item.MyCAD_Model.Name??"")]=entry.Id;
                if(item.MySystem is null)
                {
                    var ownerId=rid==entry.Id?parents.GetValueOrDefault(rid):rid;
                    item.MySystem=ownerId!=null?systems.GetValueOrDefault(ownerId):null;
                }
            }
            if(item.MySystem?.ID is { } owner&&!systems.ContainsKey(owner))throw new InvalidDataException("Unknown component owner: "+owner);
            ObjectPropertyColumns.Save(db,tx,entry.Table,"TemplateItemId",entry.Id,item,"TemplateItemId","StabilizerId","ListName","JsonPath");
            var json=ObjectPropertyColumns.SerializeObject(item);
            using var save=db.CreateCommand();save.Transaction=tx;
            save.CommandText="INSERT INTO SE_Component(ID,Name,Version,Description,OwnerSystemId,ObjectTable,ObjectKey,JsonPath,DataJson) VALUES($id,$name,$version,$description,$owner,$table,$key,$path,$json) ON CONFLICT(ID) DO UPDATE SET Name=excluded.Name,Version=excluded.Version,Description=excluded.Description,OwnerSystemId=excluded.OwnerSystemId,DataJson=excluded.DataJson";
            foreach(var value in new (string Name,object? Value)[]{("$id",entry.Id),("$name",item.Name),("$version",item.Version),("$description",item.Description),("$owner",item.MySystem?.ID),("$table",entry.Table),("$key",entry.Id),("$path",entry.Path),("$json",json)})save.Parameters.AddWithValue(value.Name,value.Value??DBNull.Value);
            save.ExecuteNonQuery();
            var engineering=new SE_Component { ID=item.ID,Name=item.Name,Version=item.Version,Description=item.Description,MySystem=item.MySystem,MyCAD_Model=item.MyCAD_Model };
            engineering.Requirements.AddRange(item.Requirements);engineering.Interfaces.AddRange(item.Interfaces);engineering.Parameters.AddRange(item.Parameters);engineering.Tests.AddRange(item.Tests);
            ObjectPropertyColumns.Save(db,tx,"SE_Component","ID",entry.Id,engineering,"ID","Name","Version","Description","OwnerSystemId","ObjectTable","ObjectKey","JsonPath","DataJson");
            files[entry.Path]=json;
        }
        // Update nested structural snapshots as JSON, preserving unknown fields and reference IDs.
        int Patch(JToken document)
        {
            var objects=(document is JContainer container?container.DescendantsAndSelf():new[]{document}).OfType<JObject>().ToList();
            var references=objects.Where(o=>o["$id"]!=null).GroupBy(o=>(string)o["$id"]!).ToDictionary(g=>g.Key,g=>g.First());
            JObject? Resolve(JToken? token)=>token is JObject o ? o["$ref"] is { } r ? references.GetValueOrDefault((string)r!) : o : null;
            var count=0;
            foreach(var item in objects.Where(o=>o.ContainsKey("MyMaterial")&&o.ContainsKey("Holes")&&o.ContainsKey("MyLoads")&&o.ContainsKey("MyCAD_Model")))
            {
                var cad=Resolve(item["MyCAD_Model"]);var system=Resolve(cad?["MySystem"]);
                var name=(string?)cad?["Name"]??"";var sid=(string?)system?["ID"];
                var id=(string?)item["ID"];
                if(string.IsNullOrEmpty(id)&&sid!=null&&identity.TryGetValue((sid,name),out var found))id=found;
                var changed=false;
                void Fill(string key,JToken? value){if(item[key]==null||item[key]!.Type==JTokenType.Null){if(value!=null&&value.Type!=JTokenType.Null){item[key]=value.DeepClone();changed=true;}else if(item[key]==null){item[key]=JValue.CreateNull();changed=true;}}}
                Fill("ID",id==null?null:new JValue(id));Fill("Name",cad?["Name"]);Fill("Version",cad?["Version"]);Fill("Description",cad?["Description"]);
                var owner=system;
                if(sid==id)owner=Resolve(system?["ParentSystem"]);
                Fill("MySystem",owner?["$id"] is { } oid?new JObject(new JProperty("$ref",oid.DeepClone())):null);
                foreach(var key in new[]{"Requirements","Interfaces","Parameters","Tests"})if(item[key]==null){item[key]=new JArray();changed=true;}
                if(changed)count++;
            }
            return count;
        }
        var folder=Path.GetDirectoryName(database)!;
        var nested=0;
        foreach(var subfolder in new[]{"AircraftTemplates","Systems","FusionObjects"})
        {
            var directory=Path.Combine(folder,subfolder);if(!Directory.Exists(directory))continue;
            foreach(var path in Directory.EnumerateFiles(directory,"*.json",SearchOption.AllDirectories))
            {
                var document=JToken.Parse(files.TryGetValue(path,out var pending)?pending:File.ReadAllText(path));
                var changed=Patch(document);nested+=changed;if(changed>0)files[path]=document.ToString(Newtonsoft.Json.Formatting.Indented);
            }
        }
        // Aggregate table snapshots must match their exported JSON, too.
        foreach(var table in tables)
        {
            using var inspect=db.CreateCommand();inspect.Transaction=tx;inspect.CommandText=$"PRAGMA table_info([{table}])";
            var columns=new List<string>();using(var reader=inspect.ExecuteReader())while(reader.Read())columns.Add(reader.GetString(1));
            var jsonColumns=columns.Where(c=>c.EndsWith("Json",StringComparison.Ordinal)).ToList();
            if(jsonColumns.Count==0)continue;
            inspect.CommandText=$"SELECT rowid,{string.Join(",",jsonColumns.Select(c=>"["+c+"]"))} FROM [{table}]";
            var updates=new List<(long Row,string Column,string Json)>();
            using(var reader=inspect.ExecuteReader())while(reader.Read())for(var i=0;i<jsonColumns.Count;i++)
            {
                if(reader.IsDBNull(i+1))continue;var text=reader.GetString(i+1);if(!text.Contains("\"MyMaterial\""))continue;
                var document=JToken.Parse(text);if(Patch(document)>0)updates.Add((reader.GetInt64(0),jsonColumns[i],document.ToString(Newtonsoft.Json.Formatting.None)));
            }
            foreach(var update in updates){using var cmd=db.CreateCommand();cmd.Transaction=tx;cmd.CommandText=$"UPDATE [{table}] SET [{update.Column}]=$json WHERE rowid=$row";cmd.Parameters.AddWithValue("$json",update.Json);cmd.Parameters.AddWithValue("$row",update.Row);cmd.ExecuteNonQuery();}
        }
        var replaced=new List<(string Path,byte[]? Bytes)>();
        try
        {
            foreach(var file in files)
            {
                var resolved=Path.GetFullPath(file.Key);if(!resolved.StartsWith(folder+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("JSON path is outside the application data directory.");
                Directory.CreateDirectory(Path.GetDirectoryName(resolved)!);var original=File.Exists(resolved)?File.ReadAllBytes(resolved):null;
                var temp=resolved+".tmp";try{File.WriteAllText(temp,file.Value);File.Move(temp,resolved,true);replaced.Add((resolved,original));}finally{if(File.Exists(temp))File.Delete(temp);}
            }
            tx.Commit();
        }
        catch{foreach(var file in replaced.AsEnumerable().Reverse()){if(file.Bytes is null)File.Delete(file.Path);else File.WriteAllBytes(file.Path,file.Bytes);}throw;}
        using(var cmd=db.CreateCommand()){cmd.CommandText="PRAGMA foreign_key_check";using var reader=cmd.ExecuteReader();if(reader.Read())throw new Exception("Component foreign key check failed.");}
        Console.WriteLine($"Updated {entries.Count} component records, {files.Count} JSON files and {nested} nested structural snapshots. Backup: {backup}");
    }
}
