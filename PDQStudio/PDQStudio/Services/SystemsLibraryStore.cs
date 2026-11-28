using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Data.Sqlite;
using SE_Library;

namespace PDQStudio.Services;

public sealed record SystemPropertyItem(string Id, string Name, string SourceSystemId, object Model);

/// <summary>PD Quick's systems table and persisted SE_System property aggregate.</summary>
public sealed partial class SystemsLibraryStore
{
    public static readonly IReadOnlyDictionary<string, Type> ListItemTypes = new Dictionary<string, Type>
    {
        ["Parameters"] = typeof(CAD.CAD_Parameter), ["Dimensions"] = typeof(CAD.CAD_Dimension),
        ["Tests"] = typeof(SE_Test), ["SensorGroups"] = typeof(SensorGroup),
        ["Controllers"] = typeof(Controller), ["Plants"] = typeof(Plant), ["Interfaces"] = typeof(SE_Interface)
    };
    private static readonly string[] Mapped = { "ID", "Name", "Description", "SystemType", "Subsystems", "ParentSystem" };
    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PD Quick", "PDQuick.db");
    public string DatabasePath { get; }

    public SystemsLibraryStore(string? databasePath = null) =>
        DatabasePath = Path.GetFullPath(databasePath ?? DefaultPath);

    private SqliteConnection Open()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath, Mode = SqliteOpenMode.ReadWriteCreate, Pooling = false, ForeignKeys = true
        }.ToString());
        try
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS SE_System (
                    ID TEXT NOT NULL PRIMARY KEY,
                    Name TEXT NOT NULL CHECK(length(trim(Name)) > 0),
                    Description TEXT NOT NULL DEFAULT '',
                    SystemType INTEGER NOT NULL CHECK(SystemType IN (0,1,2,3,4,5))
                );
                CREATE TABLE IF NOT EXISTS ProjectSystem (
                    ProjectId TEXT NOT NULL,
                    SystemId TEXT NOT NULL REFERENCES SE_System(ID),
                    PRIMARY KEY(ProjectId, SystemId)
                );
                CREATE TABLE IF NOT EXISTS SystemSubsystem (
                    ParentSystemId TEXT NOT NULL REFERENCES SE_System(ID),
                    ChildSystemId TEXT NOT NULL REFERENCES SE_System(ID),
                    PRIMARY KEY(ParentSystemId, ChildSystemId),
                    CHECK(ParentSystemId <> ChildSystemId)
                );
                """;
            command.ExecuteNonQuery();
            MigrateSystemTypes(connection);
            EnsureComponentSchema(connection);
            ObjectPropertyColumns.Ensure(connection, "SE_System", typeof(SE_System), Mapped);
            return connection;
        }
        catch { connection.Dispose(); throw; }
    }

    internal void EnsureSchema() { using var connection = Open(); }

    private static void MigrateSystemTypes(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT sql FROM sqlite_master WHERE type='table' AND name='SE_System'";
        var sql = (string)command.ExecuteScalar()!;
        if (!sql.Contains("SystemType IN (0,1,2,3,4)")) return;
        command.CommandText = "PRAGMA foreign_keys=OFF";
        command.ExecuteNonQuery();
        try
        {
            using var tx = connection.BeginTransaction();
            command.Transaction = tx;
            command.CommandText = "SELECT sql FROM sqlite_master WHERE tbl_name='SE_System' AND type IN ('index','trigger') AND sql IS NOT NULL";
            var dependentSql = new List<string>();
            using (var reader = command.ExecuteReader()) while (reader.Read()) dependentSql.Add(reader.GetString(0));
            command.CommandText = sql.Replace("CREATE TABLE SE_System", "CREATE TABLE SE_System_Migration").Replace("SystemType IN (0,1,2,3,4)", "SystemType IN (0,1,2,3,4,5)");
            command.ExecuteNonQuery();
            command.CommandText = "INSERT INTO SE_System_Migration SELECT * FROM SE_System; DROP TABLE SE_System; ALTER TABLE SE_System_Migration RENAME TO SE_System;";
            command.ExecuteNonQuery();
            foreach (var statement in dependentSql) { command.CommandText = statement; command.ExecuteNonQuery(); }
            command.CommandText = "PRAGMA foreign_key_check";
            using (var reader = command.ExecuteReader()) if (reader.Read()) throw new InvalidDataException("System type migration would leave invalid references.");
            tx.Commit();
        }
        finally { command.Transaction = null; command.CommandText = "PRAGMA foreign_keys=ON"; command.ExecuteNonQuery(); }
    }

    public IReadOnlyList<SE_System> Load(string? projectId = null)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT ID, Name, Description, SystemType FROM SE_System WHERE ($project IS NULL OR ID IN (SELECT SystemId FROM ProjectSystem WHERE ProjectId=$project)) ORDER BY Name COLLATE NOCASE, ID;";
        command.Parameters.AddWithValue("$project", (object?)projectId ?? DBNull.Value);
        using var reader = command.ExecuteReader();
        var systems = new List<SE_System>();
        while (reader.Read())
        {
            var type = (SE_System.SystemTypeEnum)reader.GetInt32(3);
            if (!Enum.IsDefined(type)) throw new InvalidDataException("A saved system has an unsupported SystemType.");
            systems.Add(new SE_System
            {
                ID = reader.GetString(0), Name = reader.GetString(1),
                Description = reader.GetString(2), SystemType = type
            });
        }
        reader.Close();
        foreach (var system in systems)
        {
            // Components are refreshed from their authoritative rows below; do not hydrate stale aggregate copies.
            ObjectPropertyColumns.Restore(connection, "SE_System", "ID", system.ID!, system, Mapped.Concat(new[] { nameof(SE_System.Components) }).ToArray());
            system.MyUsers ??= [];
        }
        var byId = systems.ToDictionary(system => system.ID!, StringComparer.Ordinal);
        using var relations = connection.CreateCommand();
        relations.CommandText = "SELECT ParentSystemId, ChildSystemId FROM SystemSubsystem ORDER BY ParentSystemId, ChildSystemId;";
        using var relationReader = relations.ExecuteReader();
        while (relationReader.Read())
            if (byId.TryGetValue(relationReader.GetString(0), out var parent) &&
                byId.TryGetValue(relationReader.GetString(1), out var child))
            {
                parent.AddSubsystem(child);
                child.ParentSystem ??= parent;
            }
        relationReader.Close();
        foreach (var system in systems) RefreshComponentReferences(connection, null, system);
        return systems;
    }

    public void SaveNew(SE_System system, string? projectId = null)
    {
        ArgumentNullException.ThrowIfNull(system);
        if (string.IsNullOrWhiteSpace(system.Name)) throw new ArgumentException("Enter a system name.");
        if (!Enum.IsDefined(system.SystemType)) throw new ArgumentException("Choose a valid system type.");
        var id = string.IsNullOrWhiteSpace(system.ID) ? Guid.NewGuid().ToString() : system.ID;
        system.MyUsers ??= [];
        using var connection = Open();
        using var command = connection.CreateCommand();
        using var transaction = connection.BeginTransaction();
        command.Transaction = transaction;
        command.CommandText = "INSERT INTO SE_System (ID, Name, Description, SystemType) VALUES ($id, $name, $description, $type);";
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$name", system.Name.Trim());
        command.Parameters.AddWithValue("$description", system.Description ?? "");
        command.Parameters.AddWithValue("$type", (int)system.SystemType);
        command.ExecuteNonQuery();
        if (projectId is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
            using var link = connection.CreateCommand();
            link.Transaction = transaction;
            link.CommandText = "INSERT INTO ProjectSystem(ProjectId,SystemId) VALUES($project,$system);";
            link.Parameters.AddWithValue("$project", projectId);
            link.Parameters.AddWithValue("$system", id);
            link.ExecuteNonQuery();
        }
        ObjectPropertyColumns.Save(connection, transaction, "SE_System", "ID", id, system, Mapped);
        transaction.Commit();
        system.ID = id;
        system.Name = system.Name.Trim();
    }
    public string GetJsonPath(string systemId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(systemId);
        // Hash arbitrary library IDs to keep exports safely within the Systems folder.
        var key = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(systemId)));
        return Path.Combine(Path.GetDirectoryName(DatabasePath)!, "Systems", key + ".json");
    }

    public void Update(string projectId, string systemId, string name, string description, SE_System.SystemTypeEnum systemType)
    {
        var system = Load(projectId).SingleOrDefault(item => item.ID == systemId)
            ?? throw new InvalidOperationException("The selected system is no longer linked to this project.");
        system.Name = name; system.Description = description; system.SystemType = systemType;
        Update(projectId, system);
    }

    public void Update(string projectId, SE_System system) => UpdateCore(projectId, system);

    public IReadOnlyList<SystemPropertyItem> LoadListItems(string listName)
    {
        if (!ListItemTypes.TryGetValue(listName, out var type)) throw new ArgumentException("Choose a supported property list.");
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name=$table";
        command.Parameters.AddWithValue("$table", type.Name);
        if (Convert.ToInt32(command.ExecuteScalar()) == 0) return [];
        ObjectPropertyColumns.Ensure(connection, type.Name, type, "PropertyId", "ProjectId", "SystemId", "JsonPath");
        command.Parameters.Clear();
        command.CommandText = $"SELECT PropertyId,SystemId FROM \"{type.Name}\" ORDER BY rowid";
        var keys = new List<(string Id, string System)>();
        using (var reader = command.ExecuteReader())
            while (reader.Read()) keys.Add((reader.GetString(0), reader.GetString(1)));
        var results = new List<SystemPropertyItem>();
        foreach (var key in keys)
        {
            var model = CadPropertyEditing.Create(type);
            ObjectPropertyColumns.Restore(connection, type.Name, "PropertyId", key.Id, model,
                "PropertyId", "ProjectId", "SystemId", "JsonPath");
            var label = new[] { "Name", "Title", "Description", "DimensionID", "Id", "ID" }
                .Select(name => type.GetProperty(name)?.GetValue(model)?.ToString())
                .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
            results.Add(new(key.Id, label ?? type.Name + " â€” " + key.Id, key.System, model));
        }
        return results.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public bool ContainsListItem(SE_System system, string listName, object candidate)
    {
        if (!ListItemTypes.TryGetValue(listName, out var type) || candidate.GetType() != type)
            throw new ArgumentException("Choose an object of the correct system property type.");
        var identity = type.GetProperty("Id") ?? type.GetProperty("ID") ?? type.GetProperty("DimensionID");
        var key = identity?.GetValue(candidate)?.ToString();
        var json = ObjectPropertyColumns.SerializeObject(candidate);
        var items = (System.Collections.IEnumerable)typeof(SE_System).GetProperty(listName)!.GetValue(system)!;
        return items.Cast<object>().Any(item =>
            (!string.IsNullOrWhiteSpace(key) && identity?.GetValue(item)?.ToString() == key) ||
            ObjectPropertyColumns.SerializeObject(item) == json);
    }

    public object AddExistingListItem(string projectId, SE_System system, string listName, string propertyId)
    {
        ArgumentNullException.ThrowIfNull(system);
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyId);
        ValidateParent(projectId, system.ID!);
        var selected = LoadListItems(listName).SingleOrDefault(item => item.Id == propertyId)
            ?? throw new InvalidOperationException("The selected property object no longer exists.");
        if (ContainsListItem(system, listName, selected.Model))
            throw new InvalidOperationException("That object is already in this system's list.");
        var items = (System.Collections.IList)typeof(SE_System).GetProperty(listName)!.GetValue(system)!;
        items.Add(selected.Model);
        try { Update(projectId, system); return selected.Model; }
        catch { items.Remove(selected.Model); throw; }
    }

    public string SaveNewListItem(string projectId, SE_System system, string listName, object item)
    {
        ArgumentNullException.ThrowIfNull(system);
        ArgumentNullException.ThrowIfNull(item);
        if (!ListItemTypes.TryGetValue(listName, out var type) || item.GetType() != type)
            throw new ArgumentException("Choose an object of the correct system property type.");
        ValidateParent(projectId, system.ID!);
        var items = (System.Collections.IList)typeof(SE_System).GetProperty(listName)!.GetValue(system)!;
        var id = Guid.NewGuid().ToString();
        var identity = type.GetProperty("Id") ?? type.GetProperty("ID") ?? type.GetProperty("DimensionID");
        if (identity?.PropertyType == typeof(string) && identity.SetMethod?.IsPublic == true &&
            string.IsNullOrWhiteSpace(identity.GetValue(item) as string)) identity.SetValue(item, id);
        var table = type.Name;
        using (var schema = Open())
        {
            using var command = schema.CreateCommand();
            command.CommandText = $"CREATE TABLE IF NOT EXISTS \"{table}\" (PropertyId TEXT PRIMARY KEY, ProjectId TEXT NOT NULL, SystemId TEXT NOT NULL REFERENCES SE_System(ID), JsonPath TEXT NOT NULL);";
            command.ExecuteNonQuery();
            ObjectPropertyColumns.Ensure(schema, table, type, "PropertyId", "ProjectId", "SystemId", "JsonPath");
        }
        var path = Path.Combine(Path.GetDirectoryName(GetJsonPath(system.ID!))!, "Properties", table, id + ".json");
        items.Add(item);
        try
        {
            UpdateCore(projectId, system, (connection, transaction) =>
            {
                using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = $"INSERT INTO \"{table}\" (PropertyId,ProjectId,SystemId,JsonPath) VALUES($id,$project,$system,$path)";
                command.Parameters.AddWithValue("$id", id);
                command.Parameters.AddWithValue("$project", projectId);
                command.Parameters.AddWithValue("$system", system.ID!);
                command.Parameters.AddWithValue("$path", path);
                command.ExecuteNonQuery();
                ObjectPropertyColumns.Save(connection, transaction, table, "PropertyId", id, item, "PropertyId", "ProjectId", "SystemId", "JsonPath");
            }, new Dictionary<string, string> { [path] = ObjectPropertyColumns.SerializeObject(item) });
            return id;
        }
        catch { items.Remove(item); throw; }
    }

    private void UpdateCore(string projectId, SE_System system,
        Action<SqliteConnection, SqliteTransaction>? saveRelated = null,
        IReadOnlyDictionary<string, string>? relatedFiles = null)
    {
        ArgumentNullException.ThrowIfNull(system);
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(system.ID);
        if (string.IsNullOrWhiteSpace(system.Name)) throw new ArgumentException("Enter a system name.");
        if (!Enum.IsDefined(system.SystemType)) throw new ArgumentException("Choose a valid system type.");
        system.Name = system.Name.Trim();
        system.Description ??= "";
        system.MyUsers ??= [];
        var systemId = system.ID;
        system.ParentSystem = LoadParentSystems(systemId).FirstOrDefault();
        var authoritativeSubsystems = LoadSubsystems(systemId).ToList();
        foreach (var existing in system.Subsystems.ToList()) system.RemoveSubsystem(existing);
        foreach (var subsystem in authoritativeSubsystems) system.AddSubsystem(subsystem);
        using var connection = Open();
        if(system.MyAssembly is not null)EnsureAssemblyDesignSchema(connection);
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "UPDATE SE_System SET Name=$name, Description=$description, SystemType=$type WHERE ID=$id AND EXISTS (SELECT 1 FROM ProjectSystem WHERE ProjectId=$project AND SystemId=$id);";
        command.Parameters.AddWithValue("$name", system.Name);
        command.Parameters.AddWithValue("$description", system.Description);
        command.Parameters.AddWithValue("$type", (int)system.SystemType);
        command.Parameters.AddWithValue("$id", systemId);
        command.Parameters.AddWithValue("$project", projectId);
        if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("The selected system is no longer linked to this project.");
        saveRelated?.Invoke(connection, transaction);
        var files = relatedFiles is null ? new Dictionary<string, string>() : new Dictionary<string, string>(relatedFiles);
        SaveAssemblyDesign(connection,transaction,projectId,system,files);
        RefreshComponentReferences(connection, transaction, system);
        ObjectPropertyColumns.Save(connection, transaction, "SE_System", "ID", systemId, system, Mapped);
        files[GetJsonPath(systemId)] = ObjectPropertyColumns.SerializeObject(system);
        CommitWithJsonFiles(transaction, files);
    }

    private static void CommitWithJsonFiles(SqliteTransaction transaction, IReadOnlyDictionary<string, string> files)
    {
        var writes = new List<(string Path, string Temp, string Backup, bool HadFile)>();
        var replaced = new List<(string Path, string Temp, string Backup, bool HadFile)>();
        try
        {
            foreach (var file in files)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file.Key)!);
                var write = (Path: file.Key, Temp: file.Key + "." + Guid.NewGuid().ToString("N") + ".tmp",
                    Backup: file.Key + "." + Guid.NewGuid().ToString("N") + ".bak", HadFile: File.Exists(file.Key));
                writes.Add(write);
                File.WriteAllText(write.Temp, file.Value);
            }
            foreach (var write in writes)
            {
                if (write.HadFile) File.Replace(write.Temp, write.Path, write.Backup);
                else File.Move(write.Temp, write.Path);
                replaced.Add(write);
            }
            transaction.Commit();
        }
        catch
        {
            foreach (var write in replaced.AsEnumerable().Reverse())
            {
                if (write.HadFile) File.Move(write.Backup, write.Path, true);
                else File.Delete(write.Path);
            }
            throw;
        }
        finally
        {
            foreach (var write in writes) if (File.Exists(write.Temp)) File.Delete(write.Temp);
        }
        // A leftover backup is harmless if another process holds it open.
        foreach (var write in writes)
            try { if (File.Exists(write.Backup)) File.Delete(write.Backup); } catch (IOException) { }
    }

    public void AddToProject(string projectId, string systemId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(systemId);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO ProjectSystem(ProjectId,SystemId) VALUES($project,$system) ON CONFLICT(ProjectId,SystemId) DO NOTHING;";
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$system", systemId);
        command.ExecuteNonQuery();
    }

    public bool RemoveFromProject(string projectId, string systemId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(systemId);
        using var connection = Open();
        using var transaction = connection.BeginTransaction();

        static bool TableExists(SqliteConnection connection, SqliteTransaction transaction, string table)
        {
            using var check = connection.CreateCommand();
            check.Transaction = transaction;
            check.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name=$table";
            check.Parameters.AddWithValue("$table", table);
            return Convert.ToInt32(check.ExecuteScalar()) == 1;
        }

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        if (TableExists(connection, transaction, "SystemDesign"))
        {
            command.CommandText = "DELETE FROM SystemDesign WHERE ProjectId=$project AND SystemId=$system";
            command.Parameters.AddWithValue("$project", projectId);
            command.Parameters.AddWithValue("$system", systemId);
            command.ExecuteNonQuery();
            command.Parameters.Clear();
        }
        if (TableExists(connection, transaction, "WBS"))
        {
            command.CommandText = "UPDATE WBS SET SystemId=NULL WHERE ProjectId=$project AND SystemId=$system";
            command.Parameters.AddWithValue("$project", projectId);
            command.Parameters.AddWithValue("$system", systemId);
            command.ExecuteNonQuery();
            command.Parameters.Clear();
        }
        command.CommandText = "DELETE FROM ProjectSystem WHERE ProjectId=$project AND SystemId=$system";
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$system", systemId);
        var removed = command.ExecuteNonQuery() == 1;
        transaction.Commit();
        return removed;
    }

    public IReadOnlyList<SE_System> LoadSubsystems(string parentSystemId)
    {
        return LoadSystemReferences(parentSystemId, parents: false);
    }

    public IReadOnlyList<SE_System> LoadAvailableSubsystems(string parentSystemId, SE_System.SystemTypeEnum systemType)
    {
        ValidateSubsystemType(systemType);
        var linked = LoadSubsystems(parentSystemId).Select(system => system.ID).ToHashSet(StringComparer.Ordinal);
        return Load().Where(system => system.ID != parentSystemId && system.SystemType == systemType && !linked.Contains(system.ID)).ToList();
    }

    public void SaveNewSubsystem(string projectId, string parentSystemId, SE_System subsystem)
    {
        ArgumentNullException.ThrowIfNull(subsystem);
        ValidateSubsystemType(subsystem.SystemType);
        ValidateParent(projectId, parentSystemId);
        SaveNew(subsystem, projectId);
        AddSubsystem(projectId, parentSystemId, subsystem.ID!);
    }

    public void AddSubsystem(string projectId, string parentSystemId, string childSystemId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(parentSystemId);
        ArgumentException.ThrowIfNullOrWhiteSpace(childSystemId);
        if (parentSystemId == childSystemId) throw new ArgumentException("A system cannot contain itself.");

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT COUNT(*) FROM ProjectSystem WHERE ProjectId=$project AND SystemId=$parent;";
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$parent", parentSystemId);
        if (Convert.ToInt32(command.ExecuteScalar()) != 1)
            throw new InvalidOperationException("The selected parent system is no longer linked to this project.");

        command.Parameters.Clear();
        command.CommandText = "SELECT SystemType FROM SE_System WHERE ID=$child;";
        command.Parameters.AddWithValue("$child", childSystemId);
        var typeValue = command.ExecuteScalar();
        if (typeValue is null) throw new InvalidOperationException("The selected subsystem no longer exists.");
        ValidateSubsystemType((SE_System.SystemTypeEnum)Convert.ToInt32(typeValue));

        command.Parameters.Clear();
        command.CommandText = """
            WITH RECURSIVE Descendants(SystemId) AS (
                SELECT ChildSystemId FROM SystemSubsystem WHERE ParentSystemId=$child
                UNION
                SELECT link.ChildSystemId FROM SystemSubsystem link JOIN Descendants d ON link.ParentSystemId=d.SystemId
            )
            SELECT COUNT(*) FROM Descendants WHERE SystemId=$parent;
            """;
        command.Parameters.AddWithValue("$child", childSystemId);
        command.Parameters.AddWithValue("$parent", parentSystemId);
        if (Convert.ToInt32(command.ExecuteScalar()) != 0)
            throw new InvalidOperationException("That subsystem link would create a circular system hierarchy.");

        command.Parameters.Clear();
        command.CommandText = "INSERT INTO ProjectSystem(ProjectId,SystemId) VALUES($project,$child) ON CONFLICT(ProjectId,SystemId) DO NOTHING;";
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$child", childSystemId);
        command.ExecuteNonQuery();
        command.Parameters.Clear();
        command.CommandText = "INSERT INTO SystemSubsystem(ParentSystemId,ChildSystemId) VALUES($parent,$child) ON CONFLICT(ParentSystemId,ChildSystemId) DO NOTHING;";
        command.Parameters.AddWithValue("$parent", parentSystemId);
        command.Parameters.AddWithValue("$child", childSystemId);
        command.ExecuteNonQuery();
        transaction.Commit();

        WriteSystemJson(childSystemId);
        WriteSystemJson(parentSystemId);
    }

    private void ValidateParent(string projectId, string parentSystemId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(parentSystemId);
        using var db=Open(); using var command=db.CreateCommand();
        command.CommandText="SELECT COUNT(*) FROM ProjectSystem WHERE ProjectId=$p AND SystemId=$s";
        command.Parameters.AddWithValue("$p",projectId);command.Parameters.AddWithValue("$s",parentSystemId);
        if ((long)command.ExecuteScalar()! != 1)
            throw new InvalidOperationException("The selected parent system is no longer linked to this project.");
    }

    private static void ValidateSubsystemType(SE_System.SystemTypeEnum type)
    {
        if (type is not (SE_System.SystemTypeEnum.SoI or SE_System.SystemTypeEnum.Subsystem or SE_System.SystemTypeEnum.ConfigurationItem))
            throw new ArgumentException("Choose SoI, Subsystem, or Configuration.");
    }

    private void WriteSystemJson(string systemId)
    {
        var system = Load().Single(item => item.ID == systemId);
        var path = GetJsonPath(systemId);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, ObjectPropertyColumns.SerializeObject(system));
            File.Move(temp, path, true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
}
