using AircraftObjects;
using CAD;
using Microsoft.Data.Sqlite;
using PDQStudio.Services;
using SE_Library;

internal static class SubsystemHierarchy
{
    static string Key(string value) => new Guid(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value)).Take(16).ToArray()).ToString();
    public static void Run(string database)
    {
        database = Path.GetFullPath(database);
        if (!File.Exists(database)) throw new FileNotFoundException(database);
        var store = new SystemsLibraryStore(database);
        var systems = store.Load().Where(s => s.Name is "Left Horizontal Stabilizer" or "Right Horizontal Stabilizer").ToList();
        if (systems.Count == 0) { Console.WriteLine("No horizontal stabilizers; no changes."); return; }
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = database, Pooling = false, ForeignKeys = true }.ToString());
        db.Open();
        var backup = database + ".subsystems-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff") + ".bak";
        using (var copy = new SqliteConnection("Data Source=" + backup)) { copy.Open(); db.BackupDatabase(copy); }
        using var schema = db.CreateCommand();
        schema.CommandText = "CREATE TABLE IF NOT EXISTS StabilizerSubsystemTemplate(ItemId TEXT PRIMARY KEY REFERENCES StabilizerTemplateItem(ItemId),SystemId TEXT NOT NULL REFERENCES SE_System(ID)); CREATE TABLE IF NOT EXISTS StabilizerSubsystemComponent(ComponentId TEXT PRIMARY KEY REFERENCES SE_System(ID),SubsystemId TEXT NOT NULL REFERENCES SE_System(ID),ObjectTable TEXT NOT NULL,AssemblyRecordId TEXT NOT NULL REFERENCES CAD_Assembly(RecordId),JsonPath TEXT NOT NULL);";
        schema.ExecuteNonQuery();
        ObjectPropertyColumns.Ensure(db, "HorizontalStabilizer", typeof(HorizontalStabilizer), "ID", "ProjectId", "JsonPath", "AssemblyRecordId");
        foreach (var type in new[] { typeof(Structures.StructuralElement), typeof(Structures.Spar), typeof(Structures.Rib), typeof(Structures.Skin), typeof(Structures.Fastener) })
            ObjectPropertyColumns.Ensure(db, type.Name, type, "TemplateItemId", "StabilizerId", "ListName", "JsonPath");
        foreach (var stabilizer in systems)
        {
            using var lookup = db.CreateCommand();
            lookup.CommandText = "SELECT ItemId,ListName,ObjectTable FROM StabilizerTemplateItem WHERE StabilizerId=$s AND ListName IN ('MyElevators','TrimMechanisms','BalanceWeights') ORDER BY ListName,ItemId";
            lookup.Parameters.AddWithValue("$s", stabilizer.ID!);
            var rows = new List<(string Id, string List, string Table)>();
            using (var reader = lookup.ExecuteReader()) while (reader.Read()) rows.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2)));
            if (rows.Count != 9) throw new InvalidDataException("Expected nine existing elevator, trim and balance templates for " + stabilizer.Name);
            lookup.CommandText = "SELECT COUNT(*) FROM StabilizerSubsystemTemplate WHERE ItemId IN (SELECT ItemId FROM StabilizerTemplateItem WHERE StabilizerId=$s)";
            var present = Convert.ToInt32(lookup.ExecuteScalar());
            if (present == 9) { Console.WriteLine(stabilizer.Name + ": already migrated; existing edits preserved."); continue; }
            if (present != 0) throw new InvalidDataException("Partial migration; review before changing existing objects.");
            lookup.CommandText = "SELECT ProjectId FROM ProjectSystem WHERE SystemId=$s";
            var projects = new List<string>();
            using (var reader = lookup.ExecuteReader()) while (reader.Read()) projects.Add(reader.GetString(0));
            if (projects.Count == 0) throw new InvalidDataException("Stabilizer has no project.");
            var model = new HorizontalStabilizer();
            ObjectPropertyColumns.Restore(db, "HorizontalStabilizer", "ID", stabilizer.ID!, model, "ID", "ProjectId", "JsonPath", "AssemblyRecordId");
            model.ID = stabilizer.ID!;
            var root = stabilizer.MyAssembly ?? throw new InvalidDataException("Stabilizer has no CAD assembly.");
            root.MyModel!.MySystem = stabilizer;
            model.MyAssembly = root; model.MyCAD_Model = root.MyModel;
            var files = new Dictionary<string, string>();
            var newSystems = new List<SE_System>();
            var assemblies = new List<(string Id, CAD_Assembly Model)>();
            var originals = new List<(string Id, string Table, object Item)>();
            using var tx = db.BeginTransaction();
            void Sql(string sql, params (string Name, object Value)[] values)
            {
                using var cmd = db.CreateCommand(); cmd.Transaction = tx; cmd.CommandText = sql;
                foreach (var v in values) cmd.Parameters.AddWithValue(v.Name, v.Value);
                cmd.ExecuteNonQuery();
            }
            foreach (var row in rows)
            {
                var assembly = root.MyModel.MyAssemblies.Single(a => Key(stabilizer.ID + "/" + row.List + "/" + a.Name) == row.Id);
                var subsystem = new SE_System { ID = Key(row.Id + "/System"), Name = stabilizer.Name + " / " + assembly.Name, Description = "Editable " + assembly.Name + " subsystem template. Dimensions, materials and configuration require engineering input.", SystemType = SE_System.SystemTypeEnum.Subsystem, ParentSystem = stabilizer };
                assembly.MyModel!.MySystem = subsystem; assembly.MyParentAssembly = root;
                subsystem.MyAssembly = assembly; subsystem.AddCadModel(assembly.MyModel);
                stabilizer.AddSubsystem(subsystem); newSystems.Add(subsystem);
                (row.List == "MyElevators" ? model.ElevatorSubsystems : row.List == "TrimMechanisms" ? model.TrimSubsystems : model.BalanceWeightSubsystems).Add(subsystem);
                foreach (var old in stabilizer.Subassemblies.Where(a => a.Name == assembly.Name).ToList()) stabilizer.RemoveSubassembly(old);
                stabilizer.AddSubassembly(assembly);
                var item = row.List == "MyElevators" ? (object)model.MyElevators.Single(e => e.Name == assembly.Name) : (row.List == "TrimMechanisms" ? model.TrimMechanisms : model.BalanceWeights).Single(e => e.MyCAD_Model.Name == assembly.Name);
                if (item is Elevator elevator) { elevator.ID = subsystem.ID; elevator.SystemType = SE_System.SystemTypeEnum.Subsystem; elevator.MyAssembly = assembly; elevator.ParentSystem = stabilizer; }
                else ((Structures.StructuralElement)item).MyCAD_Model = assembly.MyModel;
                originals.Add((row.Id, row.Table, item));
                var categories = row.List switch
                {
                    "MyElevators" => new[] { "Spar", "Rib", "Skin", "Hinge", "ControlHorn", "Fastener" },
                    "TrimMechanisms" => new[] { "TrimTab", "Actuator", "Linkage", "Hinge" },
                    _ => new[] { "Weight", "BalanceArm", "Mount", "Fastener" }
                };
                foreach (var category in categories)
                for (var index = 1; index <= 3; index++)
                {
                    var name = category + index;
                    var id = Key(row.Id + "/Component/" + name);
                    var component = new SE_System { ID = id, Name = subsystem.Name + " / " + name, Description = "Editable " + name + " component template; dimensions and material are not specified.", SystemType = SE_System.SystemTypeEnum.ConfigurationItem, ParentSystem = subsystem };
                    var cad = new CAD_Model { Name = name, Description = component.Description, ModelType = CAD_Model.CAD_ModelTypeEnum.Component, MySystem = component };
                    var childAssembly = new CAD_Assembly { Name = name, Description = component.Description, IsConfigurationItem = true, MyParentAssembly = assembly, MyModel = cad };
                    component.MyAssembly = childAssembly; component.AddCadModel(cad);
                    subsystem.AddSubsystem(component); subsystem.AddSubassembly(childAssembly); assembly.MyModel.MyAssemblies.Add(childAssembly);
                    if (item is Elevator e) e.AddSubsystem(component);
                    newSystems.Add(component); assemblies.Add((id, childAssembly));
                    Structures.StructuralElement structural = category switch { "Spar" => new Structures.Spar(), "Rib" => new Structures.Rib(), "Skin" => new Structures.Skin(), "Fastener" => new Structures.Fastener { Name = name }, _ => new Structures.StructuralElement() };
                    structural.MyCAD_Model = cad;
                    var table = structural.GetType().Name;
                    var path = Path.Combine(Path.GetDirectoryName(database)!, "AircraftTemplates", table, id + ".json");
                    Sql($"INSERT INTO [{table}](TemplateItemId,StabilizerId,ListName,JsonPath) VALUES($id,$s,$list,$path)", ("$id",id),("$s",stabilizer.ID!),("$list",row.List + "/" + assembly.Name + "/" + category),("$path",path));
                    ObjectPropertyColumns.Save(db,tx,table,"TemplateItemId",id,structural,"TemplateItemId","StabilizerId","ListName","JsonPath");
                    files[path] = ObjectPropertyColumns.SerializeObject(structural);
                    // Relation is inserted after the system and CAD rows exist below.
                }
                assemblies.Add((row.Id, assembly));
                Sql("INSERT INTO SE_System(ID,Name,Description,SystemType) VALUES($id,$name,$description,$type)", ("$id",subsystem.ID!),("$name",subsystem.Name!),("$description",subsystem.Description!),("$type",(int)subsystem.SystemType));
                Sql("INSERT INTO StabilizerSubsystemTemplate(ItemId,SystemId) VALUES($item,$s)",("$item",row.Id),("$s",subsystem.ID!));
            }
            foreach (var system in newSystems)
            {
                Sql("INSERT OR IGNORE INTO SE_System(ID,Name,Description,SystemType) VALUES($id,$name,$description,$type)",("$id",system.ID!),("$name",system.Name!),("$description",system.Description!),("$type",(int)system.SystemType));
                foreach (var project in projects) Sql("INSERT INTO ProjectSystem(ProjectId,SystemId) VALUES($p,$s)",("$p",project),("$s",system.ID!));
                Sql("INSERT INTO SystemSubsystem(ParentSystemId,ChildSystemId) VALUES($parent,$child)",("$parent",system.ParentSystem!.ID!),("$child",system.ID!));
                ObjectPropertyColumns.Save(db,tx,"SE_System","ID",system.ID!,system,"ID","Name","Description","SystemType","Subsystems","ParentSystem");
                files[store.GetJsonPath(system.ID!)] = ObjectPropertyColumns.SerializeObject(system);
            }
            foreach (var entry in assemblies.Append((Key(stabilizer.ID + "/Assembly"),root)))
            {
                var path = Path.Combine(Path.GetDirectoryName(database)!,"FusionObjects","CAD_Assembly",entry.Item1+".json");
                var json = ObjectPropertyColumns.SerializeObject(entry.Item2);
                Sql("INSERT INTO CAD_Assembly(RecordId,ProjectId,FusionProjectId,DesignKind,DisplayName,JsonPath,DataJson) VALUES($id,$p,'','Assembly',$name,$path,$json) ON CONFLICT(RecordId) DO UPDATE SET DataJson=excluded.DataJson",("$id",entry.Item1),("$p",projects[0]),("$name",entry.Item2.Name!),("$path",path),("$json",json));
                ObjectPropertyColumns.Save(db,tx,"CAD_Assembly","RecordId",entry.Item1,entry.Item2); files[path]=json;
            }
            foreach (var component in newSystems.Where(s => s.SystemType == SE_System.SystemTypeEnum.ConfigurationItem))
            {
                var category = component.MyAssembly!.Name!.TrimEnd('1','2','3');
                var table = category is "Spar" or "Rib" or "Skin" or "Fastener" ? category : "StructuralElement";
                var path=Path.Combine(Path.GetDirectoryName(database)!,"AircraftTemplates",table,component.ID+".json");
                Sql("INSERT INTO StabilizerSubsystemComponent(ComponentId,SubsystemId,ObjectTable,AssemblyRecordId,JsonPath) VALUES($id,$s,$t,$a,$path)",("$id",component.ID!),("$s",component.ParentSystem!.ID!),("$t",table),("$a",component.ID!),("$path",path));
            }
            foreach (var entry in originals)
            {
                ObjectPropertyColumns.Save(db,tx,entry.Table,"TemplateItemId",entry.Id,entry.Item,"TemplateItemId","StabilizerId","ListName","JsonPath");
                files[Path.Combine(Path.GetDirectoryName(database)!,"AircraftTemplates",entry.Table,entry.Id+".json")]=ObjectPropertyColumns.SerializeObject(entry.Item);
            }
            ObjectPropertyColumns.Save(db,tx,"HorizontalStabilizer","ID",stabilizer.ID!,model,"ID","ProjectId","JsonPath","AssemblyRecordId");
            files[Path.Combine(Path.GetDirectoryName(database)!,"AircraftTemplates","HorizontalStabilizer",stabilizer.ID+".json")]=ObjectPropertyColumns.SerializeObject(model);
            foreach (var old in stabilizer.CAD_Models.Where(c => c.Name == root.MyModel.Name).ToList()) stabilizer.RemoveCadModel(old);
            stabilizer.AddCadModel(root.MyModel);
            ObjectPropertyColumns.Save(db,tx,"SE_System","ID",stabilizer.ID!,stabilizer,"ID","Name","Description","SystemType","Subsystems","ParentSystem");
            files[store.GetJsonPath(stabilizer.ID!)]=ObjectPropertyColumns.SerializeObject(stabilizer);
            var designId=Key(stabilizer.ID+"/Design");
            ObjectPropertyColumns.Save(db,tx,"Designs","Id",designId,root.MyModel,"Name","Description","Version","FilePath","ModelType","CAD_AppName","FileType");
            files[Path.Combine(Path.GetDirectoryName(database)!,"AircraftTemplates","Designs",designId+".json")]=ObjectPropertyColumns.SerializeObject(root.MyModel);
            var published=new List<(string Path,byte[]? Previous)>();
            try
            {
                foreach(var file in files)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(file.Key)!);
                    var previous=File.Exists(file.Key)?File.ReadAllBytes(file.Key):null;
                    var temp=file.Key+".tmp";
                    try { File.WriteAllText(temp,file.Value); File.Move(temp,file.Key,true); published.Add((file.Key,previous)); }
                    finally { if(File.Exists(temp))File.Delete(temp); }
                }
                tx.Commit();
            }
            catch { foreach(var f in published.AsEnumerable().Reverse()) { if(f.Previous is null)File.Delete(f.Path);else File.WriteAllBytes(f.Path,f.Previous); } throw; }
            Console.WriteLine(stabilizer.Name+": 9 subsystems, 126 component templates, tables and JSON updated.");
        }
        using var fk=db.CreateCommand(); fk.CommandText="PRAGMA foreign_key_check"; using(var reader=fk.ExecuteReader())if(reader.Read())throw new Exception("Foreign key check failed.");
        foreach(var stabilizer in store.Load().Where(s=>systems.Any(old=>old.ID==s.ID)))
            if(stabilizer.Subsystems.Count(s=>s.Name!.Contains(" / "))!=9 || stabilizer.Subsystems.Sum(s=>s.Subsystems.Count)!=126)throw new Exception("Persisted hierarchy check failed.");
        Console.WriteLine("Hierarchy reload and foreign key checks passed. Backup: "+backup);
    }
}
