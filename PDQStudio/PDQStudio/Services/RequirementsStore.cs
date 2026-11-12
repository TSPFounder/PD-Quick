using System.IO;
using Microsoft.Data.Sqlite;
using SE_Library;

namespace PDQStudio.Services;
public enum RequirementKind { MissionRequirement, SystemRequirement }
public sealed record ProjectRequirements(IReadOnlyList<MissionRequirement> MissionRequirements,
    IReadOnlyList<SystemRequirement> SystemRequirements);
/// <summary>Where a requirement lives, for opening it from outside (a pdq: link from Simulink).</summary>
public sealed record RequirementLocation(string ProjectId, string MissionId, RequirementKind Kind, string Title);

public sealed class RequirementsStore
{
    private sealed record StoredKey(string Id);
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SystemRequirement, StoredKey> Keys = new();
    public static string GetRecordId(SystemRequirement model) => Keys.TryGetValue(model, out var key) ? key.Id : model.RequirementId;
    private static readonly string[] Mapped = { "ID", "Title" };
    public string DatabasePath { get; }
    public RequirementsStore(string? databasePath = null) =>
        DatabasePath = Path.GetFullPath(databasePath ?? SystemsLibraryStore.DefaultPath);

    internal void EnsureSchema() { using var connection = Open(); }
    private SqliteConnection Open()
    {
        new MissionsStore(DatabasePath).EnsureSchema();
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder {
            DataSource = DatabasePath, Pooling = false, ForeignKeys = true
        }.ToString());
        try
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS Requirements (
                    RequirementID TEXT NOT NULL PRIMARY KEY,
                    MissionID TEXT NOT NULL REFERENCES Missions(MissionID) ON DELETE CASCADE,
                    RequirementKind TEXT NOT NULL CHECK(RequirementKind IN ('MissionRequirement','SystemRequirement')),
                    Title TEXT NOT NULL CHECK(length(trim(Title)) > 0)
                );
                CREATE INDEX IF NOT EXISTS IX_Requirements_MissionKind ON Requirements(MissionID,RequirementKind);
                """;
            command.ExecuteNonQuery();
            ObjectPropertyColumns.Ensure(connection, "Requirements", typeof(MissionRequirement), Mapped);
            ObjectPropertyColumns.Ensure(connection, "Requirements", typeof(SystemRequirement), Mapped);
            using var identity = connection.CreateCommand();
            identity.CommandText = "UPDATE Requirements SET ObjectRequirementId=RequirementID WHERE ObjectRequirementId IS NULL";
            identity.ExecuteNonQuery();
            return connection;
        }
        catch { connection.Dispose(); throw; }
    }

    public ProjectRequirements Load(string projectId, string missionId)
    {
        ValidateScope(projectId, missionId);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT r.RequirementID,r.RequirementKind,r.Title
            FROM Requirements r JOIN Missions m ON m.MissionID=r.MissionID
            WHERE m.ProjectId=$project AND r.MissionID=$mission ORDER BY r.Title COLLATE NOCASE,r.RequirementID;
            """;
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$mission", missionId);
        using var reader = command.ExecuteReader();
        var missions = new List<MissionRequirement>();
        var systems = new List<SystemRequirement>();
        while (reader.Read())
        {
            var id = reader.GetString(0);
            var title = reader.GetString(2);
            if (reader.GetString(1) == nameof(RequirementKind.MissionRequirement))
                missions.Add(new MissionRequirement(id, title) {
                    RequirementId = id, Name = title, MyType = Requirement.RequirementTypeEnum.Mission
                });
            else systems.Add(new SystemRequirement(id, title, string.Empty));
        }
        reader.Close();
        foreach (var model in missions) ObjectPropertyColumns.Restore(connection, "Requirements", "RequirementID", model.ID!, model, Mapped);
        foreach (var model in systems)
        {
            var key=model.RequirementNumber;
            ObjectPropertyColumns.Restore(connection, "Requirements", "RequirementID", key, model, Mapped);
            Keys.Add(model,new StoredKey(key));
        }
        return new(missions, systems);
    }

    internal IReadOnlyList<(string Id, string Title)> ListProjectIndex(string projectId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT r.RequirementID, r.Title
            FROM Requirements r JOIN Missions m ON m.MissionID = r.MissionID
            WHERE m.ProjectId = $project ORDER BY r.Title COLLATE NOCASE, r.RequirementID;
            """;
        command.Parameters.AddWithValue("$project", projectId);
        using var reader = command.ExecuteReader();
        var requirements = new List<(string Id, string Title)>();
        while (reader.Read()) requirements.Add((reader.GetString(0), reader.GetString(1)));
        return requirements;
    }

    /// <summary>Find a requirement by its RequirementID across every project; null when no row has that ID.</summary>
    public RequirementLocation? Locate(string requirementId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(requirementId);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT m.ProjectId,r.MissionID,r.RequirementKind,r.Title
            FROM Requirements r JOIN Missions m ON m.MissionID=r.MissionID
            WHERE r.RequirementID=$id;
            """;
        command.Parameters.AddWithValue("$id", requirementId);
        using var reader = command.ExecuteReader();
        if (!reader.Read()) return null;
        return new(reader.GetString(0), reader.GetString(1), Enum.Parse<RequirementKind>(reader.GetString(2)), reader.GetString(3));
    }

    public string Save(string projectId, string missionId, RequirementKind kind, string title, string? existingId = null, object? properties = null)
    {
        ValidateScope(projectId, missionId);
        if (!Enum.IsDefined(kind)) throw new ArgumentException("Invalid requirement kind.");
        if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("Enter a requirement title.");
        if (existingId is not null) ArgumentException.ThrowIfNullOrWhiteSpace(existingId);
        var id = existingId ?? (properties as MissionRequirement)?.ID ?? (properties as SystemRequirement)?.RequirementId ?? Guid.NewGuid().ToString();
        if (properties is not null && ((kind == RequirementKind.MissionRequirement && properties is not MissionRequirement) ||
            (kind == RequirementKind.SystemRequirement && properties is not SystemRequirement)))
            throw new ArgumentException("The properties must match the requirement kind.");
        // Construct the requested library type, using its public constructor for ID/Title.
        var savedTitle = kind == RequirementKind.MissionRequirement
            ? new MissionRequirement(id, title.Trim()).Title
            : new SystemRequirement(id, title.Trim(), string.Empty).Title;
        using var connection = Open();
        using var command = connection.CreateCommand();
        using var transaction = connection.BeginTransaction();
        command.Transaction = transaction;
        command.CommandText = existingId is null ? """
            INSERT INTO Requirements(RequirementID,MissionID,RequirementKind,Title)
            SELECT $id,MissionID,$kind,$title FROM Missions
            WHERE MissionID=$mission AND ProjectId=$project;
            """ : """
            UPDATE Requirements SET Title=$title
            WHERE RequirementID=$id AND MissionID=$mission AND RequirementKind=$kind
              AND EXISTS(SELECT 1 FROM Missions WHERE MissionID=$mission AND ProjectId=$project);
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$mission", missionId);
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$kind", kind.ToString());
        command.Parameters.AddWithValue("$title", savedTitle!);
        if (command.ExecuteNonQuery() != 1)
            throw new InvalidOperationException("The mission or requirement is no longer available in this project. Refresh the list.");
        if (properties is not null || existingId is null)
        {
            properties ??= kind == RequirementKind.MissionRequirement
                ? new MissionRequirement(id, savedTitle) { RequirementId=id, Name=savedTitle, MyType=Requirement.RequirementTypeEnum.Mission }
                : new SystemRequirement(id, savedTitle!, "");
            ObjectPropertyColumns.Save(connection, transaction, "Requirements", "RequirementID", id, properties, Mapped);
        }
        transaction.Commit();
        return id;
    }

    public bool Remove(string projectId, string missionId, RequirementKind kind, string id)
    {
        ValidateScope(projectId, missionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        if (!Enum.IsDefined(kind)) throw new ArgumentException("Invalid requirement kind.");
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            DELETE FROM Requirements WHERE RequirementID=$id AND MissionID=$mission AND RequirementKind=$kind
            AND EXISTS(SELECT 1 FROM Missions WHERE MissionID=$mission AND ProjectId=$project);
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$mission", missionId);
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$kind", kind.ToString());
        return command.ExecuteNonQuery() == 1;
    }

    private static void ValidateScope(string projectId, string missionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(missionId);
    }
}
