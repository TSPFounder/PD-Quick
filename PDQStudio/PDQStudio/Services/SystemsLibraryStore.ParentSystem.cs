using Microsoft.Data.Sqlite;
using SE_Library;

namespace PDQStudio.Services;

public sealed partial class SystemsLibraryStore
{
    // Relationship pickers and saves need identity metadata, not every CAD graph in the library.
    public IReadOnlyList<SE_System> LoadParentSystems(string systemId) =>
        LoadSystemReferences(systemId, parents: true);

    private IReadOnlyList<SE_System> LoadSystemReferences(string systemId, bool parents)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(systemId);
        using var db = Open();
        return ReadSystemReferences(db,null,systemId,parents);
    }

    private static IReadOnlyList<SE_System> ReadSystemReferences(SqliteConnection db,SqliteTransaction? transaction,string systemId,bool parents)
    {
        using var command = db.CreateCommand();command.Transaction=transaction;
        command.CommandText = parents
            ? "SELECT s.ID,s.Name,s.Description,s.SystemType,COALESCE(s.WBS_Level,0) FROM SE_System s JOIN SystemSubsystem r ON r.ParentSystemId=s.ID WHERE r.ChildSystemId=$id ORDER BY s.Name COLLATE NOCASE,s.ID"
            : "SELECT s.ID,s.Name,s.Description,s.SystemType,COALESCE(s.WBS_Level,0) FROM SE_System s JOIN SystemSubsystem r ON r.ChildSystemId=s.ID WHERE r.ParentSystemId=$id ORDER BY s.Name COLLATE NOCASE,s.ID";
        command.Parameters.AddWithValue("$id",systemId);
        var items = new List<SE_System>();
        using(var reader = command.ExecuteReader())
            while(reader.Read()) items.Add(new SE_System { ID=reader.GetString(0),Name=reader.GetString(1),Description=reader.GetString(2),SystemType=(SE_System.SystemTypeEnum)reader.GetInt32(3),WBS_Level=reader.GetInt16(4) });
        if(!parents)
        {
            command.CommandText="SELECT COUNT(*) FROM SE_System WHERE ID=$id";
            if((long)command.ExecuteScalar()! == 0) throw new InvalidOperationException("The selected parent system no longer exists.");
        }
        return items;
    }

    public IReadOnlyList<SE_System> LoadAvailableParents(string projectId, string systemId)
    {
        ValidateParent(projectId, systemId);
        var systems = Load(projectId);
        var child = systems.Single(system => system.ID == systemId);
        var excluded = new HashSet<string>(StringComparer.Ordinal) { systemId };
        void Visit(SE_System system)
        {
            foreach (var descendant in system.Subsystems)
                if (excluded.Add(descendant.ID!)) Visit(descendant);
        }
        // Use the complete hierarchy, including systems linked to other projects.
        Visit(Load().Single(system => system.ID == child.ID));
        foreach (var parent in LoadParentSystems(systemId)) excluded.Add(parent.ID!);
        return systems.Where(system => !excluded.Contains(system.ID!)).ToList();
    }

    public void SetParentSystem(string projectId, SE_System child, string? parentId) =>
        ChangeParentSystem(projectId, child, parentId, null);

    public void SaveNewParentSystem(string projectId, SE_System child, SE_System parent) =>
        ChangeParentSystem(projectId, child, null, parent);

    private IReadOnlyList<SE_System> LoadAffectedParentSystems(SE_System child, string? parentId)
    {
        using var db=Open();using var command=db.CreateCommand();
        command.CommandText="""
            WITH RECURSIVE Affected(ID) AS (
              SELECT $child UNION SELECT $parent WHERE $parent IS NOT NULL UNION
              SELECT r.ParentSystemId FROM SystemSubsystem r JOIN Affected a ON r.ChildSystemId=a.ID
            ) SELECT s.ID,s.Name,s.Description,s.SystemType,COALESCE(s.WBS_Level,0)
              FROM SE_System s JOIN Affected a ON a.ID=s.ID WHERE s.ID<>$child;
            """;
        command.Parameters.AddWithValue("$child",child.ID!);command.Parameters.AddWithValue("$parent",(object?)parentId??DBNull.Value);
        var systems=new List<SE_System> { child };
        using(var reader=command.ExecuteReader())while(reader.Read())systems.Add(new SE_System { ID=reader.GetString(0),Name=reader.GetString(1),Description=reader.GetString(2),SystemType=(SE_System.SystemTypeEnum)reader.GetInt32(3),WBS_Level=reader.GetInt16(4) });
        foreach(var system in systems.Where(s=>s!=child))
        {
            ObjectPropertyColumns.Restore(db,"SE_System","ID",system.ID!,system,Mapped.Concat(new[] { nameof(SE_System.Components) }).ToArray());
            RefreshComponentReferences(db,null,system);
        }
        return systems;
    }

    private void ChangeParentSystem(string projectId, SE_System child, string? parentId, SE_System? newParent)
    {
        ValidateParent(projectId, child.ID!);
        var systems = LoadAffectedParentSystems(child,parentId).ToList();
        SE_System? parent = null;
        if (newParent is not null)
        {
            if (string.IsNullOrWhiteSpace(newParent.Name)) throw new ArgumentException("Enter a parent system name.");
            if (!Enum.IsDefined(newParent.SystemType)) throw new ArgumentException("Choose a valid system type.");
            newParent.Name = newParent.Name.Trim();
            newParent.ID = Guid.NewGuid().ToString();
            parent = newParent;
            systems.Add(parent);
        }
        else if (parentId is not null)
        {
            ValidateParent(projectId, parentId);
            parent = systems.Single(system => system.ID == parentId);
        }
        var previous = child.ParentSystem;
        var previousChildLevel = child.WBS_Level;
        var previousParentLevel = parent?.WBS_Level;
        var files = new Dictionary<string, string>();
        try
        {
            UpdateCore(projectId, child, (connection, transaction) =>
            {
                using var command = connection.CreateCommand();
                command.Transaction = transaction;
                if (parent is not null)
                {
                    command.CommandText = """
                        WITH RECURSIVE Descendants(ID) AS (
                          SELECT $child UNION
                          SELECT link.ChildSystemId FROM SystemSubsystem link JOIN Descendants d ON link.ParentSystemId=d.ID
                        ) SELECT COUNT(*) FROM Descendants WHERE ID=$parent;
                        """;
                    command.Parameters.AddWithValue("$child", child.ID!);
                    command.Parameters.AddWithValue("$parent", parent.ID!);
                    if (Convert.ToInt32(command.ExecuteScalar()) != 0)
                        throw new InvalidOperationException("A parent cannot be this system or one of its descendants.");
                    command.Parameters.Clear();
                    var level=SystemWbsLevel.GetLevel(child);
                    if(level<2 || level>short.MaxValue) throw new InvalidOperationException("Set the selected system's WBS level to at least 2 before assigning a parent. The parent must be one level above it.");
                    child.WBS_Level=(short)level;
                    parent.WBS_Level=(short)(level-1);
                }
                if (newParent is not null)
                {
                    command.CommandText = "INSERT INTO SE_System(ID,Name,Description,SystemType) VALUES($id,$name,$description,$type); INSERT INTO ProjectSystem(ProjectId,SystemId) VALUES($project,$id);";
                    command.Parameters.AddWithValue("$id", parent!.ID!);
                    command.Parameters.AddWithValue("$name", parent.Name);
                    command.Parameters.AddWithValue("$description", parent.Description ?? "");
                    command.Parameters.AddWithValue("$type", (int)parent.SystemType);
                    command.Parameters.AddWithValue("$project", projectId);
                    command.ExecuteNonQuery(); command.Parameters.Clear();
                    ObjectPropertyColumns.Save(connection, transaction, "SE_System", "ID", parent.ID!, parent, Mapped);
                }
                if(parent is not null)
                {
                    command.CommandText="UPDATE SE_System SET WBS_Level=$level WHERE ID=$parent";
                    command.Parameters.AddWithValue("$level",parent.WBS_Level);command.Parameters.AddWithValue("$parent",parent.ID!);
                    command.ExecuteNonQuery();command.Parameters.Clear();
                }
                command.CommandText = "DELETE FROM SystemSubsystem WHERE ChildSystemId=$child;";
                command.Parameters.AddWithValue("$child", child.ID!);
                command.ExecuteNonQuery();
                if (parent is not null)
                {
                    command.CommandText = "INSERT INTO SystemSubsystem(ParentSystemId,ChildSystemId) VALUES($parent,$child);";
                    command.Parameters.AddWithValue("$parent", parent.ID!);
                    command.ExecuteNonQuery();
                }
                child.ParentSystem = parent;
                // Only changed relationships and their ancestors need new snapshots.
                command.Parameters.Clear();command.CommandText="UPDATE SE_System SET WBS_Level=$level WHERE ID=$child";
                command.Parameters.AddWithValue("$level",child.WBS_Level);command.Parameters.AddWithValue("$child",child.ID!);command.ExecuteNonQuery();
                foreach(var system in systems)
                {
                    system.ParentSystem=ReadSystemReferences(connection,transaction,system.ID!,true).FirstOrDefault();
                    foreach(var old in system.Subsystems.ToList())system.RemoveSubsystem(old);
                    foreach(var reference in ReadSystemReferences(connection,transaction,system.ID!,false))system.AddSubsystem(reference);
                    files[GetJsonPath(system.ID!)]=ObjectPropertyColumns.SerializeObject(system);
                }
            }, files);
        }
        catch { child.ParentSystem = previous; child.WBS_Level=previousChildLevel; if(parent is not null && previousParentLevel is not null)parent.WBS_Level=previousParentLevel.Value; throw; }
    }
}