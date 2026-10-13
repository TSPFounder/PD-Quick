using System.Collections;
using AircraftObjects;
using CAD;
using Microsoft.Data.Sqlite;
using PDQStudio.Services;
using SE_Library;
using Structures;

if (args.Length == 2 && args[0] == "--initialize-component-lists") { if (!File.Exists(args[1])) throw new FileNotFoundException(args[1]); var componentStore = new SystemsLibraryStore(args[1]); Console.WriteLine("Initialized component lists for " + componentStore.InitializeComponentLists() + " systems."); return; }
if (args.Length == 2 && args[0] == "--verify-components") { try { ComponentMigration.Verify(args[1]); } catch (Exception ex) { Console.Error.WriteLine(ex); Environment.ExitCode = 1; } return; }
if (args.Length == 2 && args[0] == "--migrate-components") { try { ComponentMigration.Run(args[1]); } catch (Exception ex) { Console.Error.WriteLine(ex); Environment.ExitCode = 1; } return; }
if (args.Length == 1 && args[0] == "--components") { ComponentChecks.Run(); return; }
if (args.Length == 2 && args[0] == "--subsystems") { SubsystemHierarchy.Run(args[1]); return; }

static string Key(string text) => new Guid(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)).Take(16).ToArray()).ToString();
static List<(string List, string Name, object Item)> Items(HorizontalStabilizer model) => typeof(HorizontalStabilizer).GetProperties()
    .Where(p => p.PropertyType.IsGenericType && p.PropertyType.GetGenericTypeDefinition() == typeof(List<>)
        && (typeof(Structures.StructuralElement).IsAssignableFrom(p.PropertyType.GenericTypeArguments[0]) || p.Name == "MyElevators"))
    .SelectMany(p => ((IEnumerable)p.GetValue(model)!).Cast<object>().Select(item => (p.Name,
        item is Structures.StructuralElement structural ? structural.MyCAD_Model.Name! : ((Elevator)item).Name, item))).ToList();

// Meaningful template and JSON round-trip checks before any database writes.
var check = HorizontalStabilizer.CreateSubassemblyTemplate("Check", "check");
if (Items(check).Count != 39 || Items(check).GroupBy(item => item.List).Any(group => group.Count() != 3)) throw new Exception("Expected 13 typed lists with three items each.");
var restored = (HorizontalStabilizer)ObjectPropertyColumns.DeserializeObject(ObjectPropertyColumns.SerializeObject(check), typeof(HorizontalStabilizer));
if (Items(restored).Count != 39 || restored.Spars[0].MyCAD_Model.Name != "Spar1") throw new Exception("Template JSON round trip failed.");
if (restored.Spars[0].Span is not null) throw new Exception("A template must not invent dimensions.");
Console.WriteLine("Template checks passed: 13 typed lists, 39 items, JSON round trip and unset dimensions.");
if (args.Length == 0) return;
var database = Path.GetFullPath(args[0]);
if (!File.Exists(database)) throw new FileNotFoundException("Select an existing application database.", database);
var systemsStore = new SystemsLibraryStore(database);
var systems = systemsStore.Load().Where(system => system.Name is "Left Horizontal Stabilizer" or "Right Horizontal Stabilizer").ToList();
if (systems.Count == 0) { Console.WriteLine("No existing horizontal stabilizer systems in " + database + "; no records changed."); return; }
using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = database, Pooling = false, ForeignKeys = true }.ToString()); db.Open();
var backup = database + ".stabilizers-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss") + ".bak";
using (var backupDb = new SqliteConnection("Data Source=" + backup)) { backupDb.Open(); db.BackupDatabase(backupDb); }
new FusionCadObjectStore(database).Initialize();
foreach (var system in systems)
{
    using var lookup = db.CreateCommand(); lookup.CommandText = "SELECT ProjectId FROM ProjectSystem WHERE SystemId=$id ORDER BY ProjectId LIMIT 1"; lookup.Parameters.AddWithValue("$id", system.ID!);
    var project = (string?)lookup.ExecuteScalar() ?? throw new Exception("Stabilizer has no owning project.");
    new DesignsStore(database).Load(project); // Existing schema, including SystemDesign.
    using var schema = db.CreateCommand();
    schema.CommandText = "CREATE TABLE IF NOT EXISTS HorizontalStabilizer(ID TEXT PRIMARY KEY REFERENCES SE_System(ID),ProjectId TEXT NOT NULL,JsonPath TEXT NOT NULL,AssemblyRecordId TEXT NOT NULL); CREATE TABLE IF NOT EXISTS StabilizerTemplateItem(ItemId TEXT PRIMARY KEY,StabilizerId TEXT NOT NULL REFERENCES HorizontalStabilizer(ID),ListName TEXT NOT NULL,ObjectTable TEXT NOT NULL,AssemblyRecordId TEXT NOT NULL,UNIQUE(StabilizerId,ListName,ItemId));"; schema.ExecuteNonQuery();
    ObjectPropertyColumns.Ensure(db, "HorizontalStabilizer", typeof(HorizontalStabilizer), "ID", "ProjectId", "JsonPath", "AssemblyRecordId");
    using var exists = db.CreateCommand(); exists.CommandText = "SELECT COUNT(*) FROM HorizontalStabilizer WHERE ID=$id"; exists.Parameters.AddWithValue("$id", system.ID!);
    if (Convert.ToInt32(exists.ExecuteScalar()) != 0) { Console.WriteLine(system.Name + ": template already present; preserved existing edits."); continue; }
    var model = HorizontalStabilizer.CreateSubassemblyTemplate(system.Name!, system.ID!);
    var root = system.MyAssembly ?? new CAD_Assembly { Name = system.Name, Description = model.Description };
    root.MyModel ??= new CAD_Model { Name = system.Name, ModelType = CAD_Model.CAD_ModelTypeEnum.Assembly };
    root.MyModel.MySystem = system;
    model.MyAssembly = root; model.MyCAD_Model = root.MyModel;
    if (system.SystemType == SE_System.SystemTypeEnum.SoI) model.MySoI = system;
    if (system.SystemType == SE_System.SystemTypeEnum.SoS) model.MySoS = system;
    system.MyAssembly = root;
    var records = new List<(string Id, string List, string Name, object Item, CAD_Assembly Assembly)>();
    foreach (var item in Items(model))
    {
        var id = Key(system.ID + "/" + item.List + "/" + item.Name);
        var cad = item.Item is Structures.StructuralElement structural ? structural.MyCAD_Model : new CAD_Model { Name = item.Name, ModelType = CAD_Model.CAD_ModelTypeEnum.Assembly };
        var assembly = new CAD_Assembly { Name = item.Name, IsSubAssembly = true, MyParentAssembly = root, MyModel = cad, Description = "Editable " + item.List + " template for " + system.Name };
        cad.MySystem = system;
        if (item.Item is Elevator elevator) elevator.MyAssembly = assembly;
        root.MyModel.MyAssemblies.Add(assembly);
        system.AddSubassembly(assembly);
        records.Add((id, item.List, item.Name, item.Item, assembly));
    }
    foreach (var type in records.Select(record => record.Item.GetType()).Distinct())
    {
        schema.CommandText = $"CREATE TABLE IF NOT EXISTS [{type.Name}](TemplateItemId TEXT PRIMARY KEY,StabilizerId TEXT NOT NULL,ListName TEXT NOT NULL,JsonPath TEXT NOT NULL)"; schema.ExecuteNonQuery();
        ObjectPropertyColumns.Ensure(db, type.Name, type, "TemplateItemId", "StabilizerId", "ListName", "JsonPath");
    }
    if (!system.CAD_Models.Any(existing => existing.Name == root.MyModel.Name)) system.AddCadModel(root.MyModel);
    var files = new Dictionary<string, string>();
    var folder = Path.Combine(Path.GetDirectoryName(database)!, "AircraftTemplates");
    var path = Path.Combine(folder, "HorizontalStabilizer", system.ID + ".json");
    var rootId = Key(system.ID + "/Assembly");
    var designId = Key(system.ID + "/Design");
    using var tx = db.BeginTransaction();
    void Sql(string sql, params (string Key, object Value)[] parameters)
    {
        using var command = db.CreateCommand(); command.Transaction = tx; command.CommandText = sql;
        foreach (var parameter in parameters) command.Parameters.AddWithValue(parameter.Key, parameter.Value);
        command.ExecuteNonQuery();
    }
    void SaveAssembly(string id, CAD_Assembly assembly, string? linkedDesign = null)
    {
        var jsonPath = Path.Combine(Path.GetDirectoryName(database)!, "FusionObjects", "CAD_Assembly", id + ".json");
        var json = ObjectPropertyColumns.SerializeObject(assembly);
        Sql("INSERT INTO CAD_Assembly(RecordId,ProjectId,FusionProjectId,DesignKind,DisplayName,JsonPath,DataJson,DesignId) VALUES($id,$project,'','Assembly',$name,$path,$json,$design)",
            ("$id",id),("$project",project),("$name",assembly.Name!),("$path",jsonPath),("$json",json),("$design",(object?)linkedDesign ?? DBNull.Value));
        ObjectPropertyColumns.Save(db,tx,"CAD_Assembly","RecordId",id,assembly);
        files[jsonPath] = json;
    }
    Sql("INSERT INTO HorizontalStabilizer(ID,ProjectId,JsonPath,AssemblyRecordId) VALUES($id,$p,$path,$a)",("$id",system.ID!),("$p",project),("$path",path),("$a",rootId));
    ObjectPropertyColumns.Save(db,tx,"HorizontalStabilizer","ID",system.ID!,model,"ID","ProjectId","JsonPath","AssemblyRecordId");
    SaveAssembly(rootId,root,designId);
    foreach (var record in records)
    {
        var type = record.Item.GetType();
        var jsonPath = Path.Combine(folder,type.Name,record.Id+".json");
        Sql($"INSERT INTO [{type.Name}](TemplateItemId,StabilizerId,ListName,JsonPath) VALUES($id,$s,$list,$path)",("$id",record.Id),("$s",system.ID!),("$list",record.List),("$path",jsonPath));
        ObjectPropertyColumns.Save(db,tx,type.Name,"TemplateItemId",record.Id,record.Item,"TemplateItemId","StabilizerId","ListName","JsonPath");
        Sql("INSERT INTO StabilizerTemplateItem(ItemId,StabilizerId,ListName,ObjectTable,AssemblyRecordId) VALUES($id,$s,$list,$table,$a)",("$id",record.Id),("$s",system.ID!),("$list",record.List),("$table",type.Name),("$a",record.Id));
        files[jsonPath] = ObjectPropertyColumns.SerializeObject(record.Item);
        SaveAssembly(record.Id,record.Assembly);
    }
    Sql("INSERT INTO Designs(Id,ProjectId,Name,Description,Version,FilePath,ModelType,CADApp,FileType) VALUES($id,$p,$name,$description,'','',$type,$app,$format)",
        ("$id",designId),("$p",project),("$name",system.Name!),("$description",model.Description),("$type",(int)root.MyModel.ModelType),("$app",(int)root.MyModel.CAD_AppName),("$format",(int)root.MyModel.FileType));
    ObjectPropertyColumns.Save(db,tx,"Designs","Id",designId,root.MyModel,"Name","Description","Version","FilePath","ModelType","CAD_AppName","FileType");
    Sql("INSERT INTO SystemDesign(ProjectId,SystemId,DesignId,DesignType,CadObjectId) VALUES($p,$s,$d,'CAD_Assembly',$a)",("$p",project),("$s",system.ID!),("$d",designId),("$a",rootId));
    ObjectPropertyColumns.Save(db,tx,"SE_System","ID",system.ID!,system,"ID","Name","Description","SystemType","Subsystems","ParentSystem");
    files[path] = ObjectPropertyColumns.SerializeObject(model);
    files[systemsStore.GetJsonPath(system.ID!)] = ObjectPropertyColumns.SerializeObject(system);
    files[Path.Combine(folder,"Designs",designId+".json")] = ObjectPropertyColumns.SerializeObject(root.MyModel);
    var replaced = new List<(string Path, byte[]? Original)>();
    try
    {
        foreach (var file in files)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file.Key)!);
            var original = File.Exists(file.Key) ? File.ReadAllBytes(file.Key) : null;
            var temp = file.Key + ".tmp";
            try { File.WriteAllText(temp,file.Value); File.Move(temp,file.Key,true); replaced.Add((file.Key, original)); }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        tx.Commit();
    }
    catch
    {
        foreach (var file in replaced.AsEnumerable().Reverse()) { if (file.Original is null) File.Delete(file.Path); else File.WriteAllBytes(file.Path,file.Original); }
        throw;
    }
    Console.WriteLine(system.Name + ": saved 39 typed items, 40 CAD assemblies, linked design and " + files.Count + " JSON files.");
}
Console.WriteLine("Database backup: " + backup);
using (var foreignKeys = db.CreateCommand())
{
    foreignKeys.CommandText = "PRAGMA foreign_key_check";
    using var reader = foreignKeys.ExecuteReader();
    if (reader.Read()) throw new Exception("Invalid database foreign key after template update.");
}
foreach (var system in systemsStore.Load().Where(system => systems.Any(updated => updated.ID == system.ID)))
{
    if (system.Subassemblies.Count < 39 || system.MyAssembly?.MyModel?.MyAssemblies.Count < 39)
        throw new Exception("Persisted system lost its subassembly templates.");
}
Console.WriteLine("Persisted hierarchy and foreign-key checks passed.");
