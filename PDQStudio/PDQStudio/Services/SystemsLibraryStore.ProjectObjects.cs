using System.Collections;
using System.IO;
using CAD;
using Microsoft.Data.Sqlite;
using SE_Library;

namespace PDQStudio.Services;

public sealed partial class SystemsLibraryStore
{
    public static bool IsProjectSelection(string name) => name is "MyUsers" or "MyAssembly" or "CAD_Models" or "SystemModels" or "Subassemblies";
    private sealed record Selection(string Id, string Name, object Model, string Table, string Key, string RecordId, string Path);

    public IReadOnlyList<SystemPropertyItem> LoadProjectPropertyItems(string projectId, string propertyName) =>
        ProjectSelections(projectId, propertyName).Select(x => new SystemPropertyItem(x.Id, x.Name, "", x.Model)).ToList();

    private List<Selection> ProjectSelections(string projectId, string propertyName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        if (!IsProjectSelection(propertyName)) throw new ArgumentException("Choose a supported project property.");
        var result = new List<Selection>();
        string Export(string table, string id) => Path.Combine(Path.GetDirectoryName(DatabasePath)!, "SystemObjects", table,
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(id))) + ".json");
        if (propertyName == "MyUsers")
        {
            foreach (var user in new MissionsStore(DatabasePath).LoadExistingChoices(projectId, MissionElement.ElementTypeEnum.User))
            {
                var person = (Person)ObjectPropertyColumns.DeserializeObject(user.DetailsJson, typeof(Person));
                person.ID = user.Id;
                if (string.IsNullOrWhiteSpace(person.FullName) && string.IsNullOrWhiteSpace(person.UserName)) person.UserName = user.Name;
                person.Description = user.Description;
                result.Add(new("user:" + user.Id, user.Name, person, "Person", "PropertyId", user.Id, Export("Person", user.Id)));
            }
        }
        if (propertyName == "CAD_Models")
        {
            foreach (var design in new DesignsStore(DatabasePath).Load(projectId))
                result.Add(new("design:" + design.Id, design.Model.Name ?? design.Id, design.Model, "Designs", "Id", design.Id, Export("Designs", design.Id)));
            var cad = new FusionCadObjectStore(DatabasePath);
            foreach (var kind in new[] { "Hybrid", "Electronics" })
                foreach (var row in cad.LoadForProject(projectId, kind))
                    result.Add(new("cad:" + row.Id, row.Name, row.Model, "CAD_Model", "RecordId", row.Id, row.JsonPath));
        }
        if (propertyName is "MyAssembly" or "Subassemblies")
            foreach (var row in new FusionCadObjectStore(DatabasePath).LoadForProject(projectId, "Assembly"))
                result.Add(new("assembly:" + row.Id, row.Name, row.Model, "CAD_Assembly", "RecordId", row.Id, row.JsonPath));
        if (propertyName is "MyUsers" or "SystemModels")
        {
            var type = propertyName == "MyUsers" ? typeof(Person) : typeof(SE_SystemModel);
            using var db = Open(); using var command = db.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name=$table";
            command.Parameters.AddWithValue("$table", type.Name);
            if (Convert.ToInt32(command.ExecuteScalar()) > 0)
            {
                command.Parameters.Clear(); command.CommandText = $"PRAGMA table_info([{type.Name}])";
                var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                using (var reader = command.ExecuteReader()) while (reader.Read()) columns.Add(reader.GetString(1));
                if (columns.Contains("PropertyId") && columns.Contains("ProjectId"))
                {
                    command.CommandText = $"SELECT PropertyId FROM [{type.Name}] WHERE ProjectId=$project";
                    command.Parameters.AddWithValue("$project", projectId);
                    var ids = new List<string>(); using (var reader = command.ExecuteReader()) while (reader.Read()) ids.Add(reader.GetString(0));
                    foreach (var id in ids)
                    {
                        var model = CadPropertyEditing.Create(type);
                        ObjectPropertyColumns.Restore(db, type.Name, "PropertyId", id, model, "PropertyId", "ProjectId", "JsonPath");
                        var label = model is Person p ? (string.IsNullOrWhiteSpace(p.FullName) ? p.UserName : p.FullName) : "System model — " + id;
                        if (!result.Any(x => x.RecordId == id)) result.Add(new("object:" + id, label, model, type.Name, "PropertyId", id, Export(type.Name, id)));
                    }
                }
            }
            // Older versions saved model containers only inside SE_System. Expose those too.
            if (propertyName == "SystemModels")
                foreach (var owner in Load(projectId))
                    for (var i = 0; i < owner.SystemModels.Count; i++)
                    {
                        var id = owner.ID + ":" + i;
                        var model = owner.SystemModels[i];
                        result.Add(new("systemmodel:" + id, owner.Name + " — " + model.SystemModelType + " model " + (i + 1), model,
                            "SE_SystemModel", "PropertyId", id, Export("SE_SystemModel", id)));
                    }
        }
        return result.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public object AddExistingProjectProperty(string projectId, SE_System system, string propertyName, string selectionId)
    {
        ValidateParent(projectId, system.ID!);
        var selected = ProjectSelections(projectId, propertyName).SingleOrDefault(x => x.Id == selectionId)
            ?? throw new InvalidOperationException("The selected object is no longer in this project.");
        // The membership record supplies identity even to classes without an ID property.
        using (var schema = Open())
        {
            using var command = schema.CreateCommand();
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS SystemObjectMembership (
                    ProjectId TEXT NOT NULL, SystemId TEXT NOT NULL REFERENCES SE_System(ID) ON DELETE CASCADE,
                    PropertyName TEXT NOT NULL, ObjectTable TEXT NOT NULL, ObjectId TEXT NOT NULL,
                    PRIMARY KEY(ProjectId,SystemId,PropertyName,ObjectTable,ObjectId));
                """;
            command.ExecuteNonQuery();
            command.CommandText = "SELECT COUNT(*) FROM SystemObjectMembership WHERE ProjectId=$p AND SystemId=$s AND PropertyName=$n AND ObjectTable=$t AND ObjectId=$id";
            command.Parameters.AddWithValue("$p", projectId); command.Parameters.AddWithValue("$s", system.ID!);
            command.Parameters.AddWithValue("$n", propertyName); command.Parameters.AddWithValue("$t", selected.Table); command.Parameters.AddWithValue("$id", selected.RecordId);
            if (Convert.ToInt32(command.ExecuteScalar()) != 0) throw new InvalidOperationException("This object is already linked to this system.");
            if (selected.Key == "PropertyId")
            {
                command.Parameters.Clear();
                command.CommandText = $"CREATE TABLE IF NOT EXISTS [{selected.Table}] (PropertyId TEXT PRIMARY KEY, ProjectId TEXT NOT NULL, JsonPath TEXT NOT NULL)";
                command.ExecuteNonQuery();
                ObjectPropertyColumns.Ensure(schema, selected.Table, selected.Model.GetType(), "PropertyId", "ProjectId", "JsonPath");
            }
        }
        var property = typeof(SE_System).GetProperty(propertyName)!;
        var previous = property.GetValue(system);
        var list = propertyName == "MyAssembly" ? null : (IList)previous!;
        var json = ObjectPropertyColumns.SerializeObject(selected.Model);
        if (list is not null && list.Cast<object>().Any(x => ObjectPropertyColumns.SerializeObject(x) == json))
            throw new InvalidOperationException("This object is already in the system's list.");
        // Persist a reciprocal MySystem reference when the object's class provides one.
        var systemReference = selected.Model.GetType().GetProperty("MySystem");
        if (systemReference?.PropertyType == typeof(SE_System) && systemReference.CanWrite)
        {
            var owner = systemReference.GetValue(selected.Model) as SE_System;
            if (owner is not null && !string.IsNullOrWhiteSpace(owner.ID) && owner.ID != system.ID)
                throw new InvalidOperationException("This object belongs to another system. Remove that association before assigning it here.");
            systemReference.SetValue(selected.Model, system);
        }
        if (list is null) property.SetValue(system, selected.Model); else list.Add(selected.Model);
        try
        {
            var files = new Dictionary<string, string> { [selected.Path] = ObjectPropertyColumns.SerializeObject(selected.Model) };
            UpdateCore(projectId, system, (db, tx) =>
            {
                using var command = db.CreateCommand(); command.Transaction = tx;
                if (propertyName == "MyAssembly")
                {
                    command.CommandText = "DELETE FROM SystemObjectMembership WHERE ProjectId=$p AND SystemId=$s AND PropertyName='MyAssembly'";
                    command.Parameters.AddWithValue("$p", projectId); command.Parameters.AddWithValue("$s", system.ID!); command.ExecuteNonQuery(); command.Parameters.Clear();
                }
                command.CommandText = "INSERT INTO SystemObjectMembership VALUES($p,$s,$n,$t,$id)";
                command.Parameters.AddWithValue("$p", projectId); command.Parameters.AddWithValue("$s", system.ID!);
                command.Parameters.AddWithValue("$n", propertyName); command.Parameters.AddWithValue("$t", selected.Table); command.Parameters.AddWithValue("$id", selected.RecordId); command.ExecuteNonQuery(); command.Parameters.Clear();
                if (selected.Key == "PropertyId")
                {
                    command.CommandText = $"INSERT INTO [{selected.Table}](PropertyId,ProjectId,JsonPath) VALUES($id,$p,$path) ON CONFLICT(PropertyId) DO UPDATE SET JsonPath=excluded.JsonPath";
                    command.Parameters.AddWithValue("$id", selected.RecordId); command.Parameters.AddWithValue("$p", projectId); command.Parameters.AddWithValue("$path", selected.Path); command.ExecuteNonQuery();
                }
                if (selected.Key == "RecordId")
                {
                    command.CommandText = $"UPDATE [{selected.Table}] SET DataJson=$json WHERE RecordId=$id AND ProjectId=$p";
                    command.Parameters.AddWithValue("$json", ObjectPropertyColumns.SerializeObject(selected.Model)); command.Parameters.AddWithValue("$id", selected.RecordId); command.Parameters.AddWithValue("$p", projectId);
                    if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("The object was removed from this project.");
                }
                ObjectPropertyColumns.Save(db, tx, selected.Table, selected.Key, selected.RecordId, selected.Model,
                    selected.Table == "Designs" ? new[] { "Name", "Description", "Version", "FilePath", "ModelType", "CAD_AppName", "FileType" } : selected.Key == "PropertyId" ? new[] { "PropertyId", "ProjectId", "JsonPath" } : Array.Empty<string>());
            }, files);
            return selected.Model;
        }
        catch { if (list is null) property.SetValue(system, previous); else list.Remove(selected.Model); throw; }
    }
}