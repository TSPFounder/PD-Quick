using Microsoft.Data.Sqlite;
using SE_Library;

namespace PDQStudio.Services;

public sealed partial class SystemsLibraryStore
{
    public IReadOnlyList<SE_System> LoadParentSystems(string systemId) =>
        Load().Where(parent => parent.Subsystems.Any(child => child.ID == systemId)).ToList();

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

    private void ChangeParentSystem(string projectId, SE_System child, string? parentId, SE_System? newParent)
    {
        ValidateParent(projectId, child.ID!);
        var systems = Load().ToList();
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
                // Rebuild snapshots so old parents, new parents and ancestors agree with the relation table.
                foreach (var system in systems)
                    foreach (var old in system.Subsystems.Where(item => item.ID == child.ID).ToList()) system.RemoveSubsystem(old);
                parent?.AddSubsystem(child);
                var storedChild = systems.Single(system => system.ID == child.ID);
                storedChild.ParentSystem = parent;
                foreach (var system in systems)
                    files[GetJsonPath(system.ID!)] = ObjectPropertyColumns.SerializeObject(system.ID == child.ID ? child : system);
            }, files);
        }
        catch { child.ParentSystem = previous; throw; }
    }
}