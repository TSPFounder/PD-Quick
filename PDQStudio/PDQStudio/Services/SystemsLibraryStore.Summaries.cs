using System.IO;
using Microsoft.Data.Sqlite;
using SE_Library;

namespace PDQStudio.Services;

public sealed partial class SystemsLibraryStore
{
    /// <summary>Project list and hierarchy data only. These objects are not complete editing models.</summary>
    public IReadOnlyList<SE_System> LoadProjectSummaries(string projectId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT s.ID,s.Name,s.Description,s.SystemType,COALESCE(s.WBS_Level,0)
            FROM SE_System s JOIN ProjectSystem p ON p.SystemId=s.ID
            WHERE p.ProjectId=$project ORDER BY s.Name COLLATE NOCASE,s.ID;
            """;
        cmd.Parameters.AddWithValue("$project", projectId);
        var systems = new List<SE_System>();
        using (var reader = cmd.ExecuteReader())
            while (reader.Read())
            {
                var type = (SE_System.SystemTypeEnum)reader.GetInt32(3);
                if (!Enum.IsDefined(type)) throw new InvalidDataException("A saved system has an unsupported SystemType.");
                systems.Add(new SE_System { ID=reader.GetString(0), Name=reader.GetString(1), Description=reader.GetString(2), SystemType=type, WBS_Level=checked((short)reader.GetInt32(4)) });
            }
        var byId = systems.ToDictionary(s => s.ID!, StringComparer.Ordinal);
        using var links = db.CreateCommand();
        links.CommandText = "SELECT ParentSystemId,ChildSystemId FROM SystemSubsystem ORDER BY ParentSystemId,ChildSystemId";
        using (var reader = links.ExecuteReader())
            while (reader.Read())
                if (byId.TryGetValue(reader.GetString(0), out var parent) && byId.TryGetValue(reader.GetString(1), out var child))
                { parent.AddSubsystem(child); child.ParentSystem ??= parent; }
        using var components = db.CreateCommand();
        components.CommandText = """
            SELECT c.ID,c.Name,c.Description,c.OwnerSystemId FROM SE_Component c
            JOIN ProjectComponent p ON p.ComponentId=c.ID WHERE p.ProjectId=$project;
            """;
        components.Parameters.AddWithValue("$project", projectId);
        using (var reader = components.ExecuteReader())
            while (reader.Read())
                if (!reader.IsDBNull(3) && byId.TryGetValue(reader.GetString(3), out var owner))
                    owner.Components.Add(new SE_Component { ID=reader.GetString(0), Name=reader.IsDBNull(1)?null:reader.GetString(1), Description=reader.IsDBNull(2)?null:reader.GetString(2) });
        return systems;
    }

    /// <summary>Loads full properties only for the system being edited.</summary>
    public SE_System LoadProjectSystem(string projectId, string systemId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(systemId);
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT s.ID,s.Name,s.Description,s.SystemType FROM SE_System s
            JOIN ProjectSystem p ON p.SystemId=s.ID WHERE p.ProjectId=$project AND s.ID=$id;
            """;
        cmd.Parameters.AddWithValue("$project", projectId); cmd.Parameters.AddWithValue("$id", systemId);
        SE_System system;
        using (var reader = cmd.ExecuteReader())
        {
            if (!reader.Read()) throw new InvalidOperationException("The system is no longer linked to this project.");
            var type = (SE_System.SystemTypeEnum)reader.GetInt32(3);
            if (!Enum.IsDefined(type)) throw new InvalidDataException("A saved system has an unsupported SystemType.");
            system = new SE_System { ID=reader.GetString(0), Name=reader.GetString(1), Description=reader.GetString(2), SystemType=type };
        }
        ObjectPropertyColumns.Restore(db, "SE_System", "ID", systemId, system, Mapped.Concat(new[] { nameof(SE_System.Components) }).ToArray());
        system.MyUsers ??= [];
        system.ParentSystem = ReadSystemReferences(db, null, systemId, true).FirstOrDefault();
        foreach (var child in ReadSystemReferences(db, null, systemId, false)) system.AddSubsystem(child);
        RefreshComponentReferences(db, null, system);
        return system;
    }
}
