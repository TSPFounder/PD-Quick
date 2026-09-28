using System.IO;
using Microsoft.Data.Sqlite;
using SE_Library;

namespace PDQStudio.Services;

/// <summary>Persists the editable identification and narrative fields of project Mission objects.</summary>
public sealed class MissionsStore
{
    private static readonly string[] Mapped = { "MissionID", "MissionName", "Description", "Narrative", "Theme", "Elements", "MissionRequirements" };
    public string DatabasePath { get; }
    public MissionsStore(string? databasePath = null) =>
        DatabasePath = Path.GetFullPath(databasePath ?? SystemsLibraryStore.DefaultPath);

    internal void EnsureSchema() { using var connection = Open(); }

    private SqliteConnection Open()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = DatabasePath, Pooling = false, ForeignKeys = true }.ToString());
        try
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS Missions (
                    MissionID TEXT NOT NULL PRIMARY KEY,
                    ProjectId TEXT NOT NULL,
                    MissionName TEXT NOT NULL CHECK(length(trim(MissionName)) > 0),
                    Description TEXT NOT NULL DEFAULT '',
                    Narrative TEXT NOT NULL DEFAULT '',
                    Theme TEXT NOT NULL DEFAULT ''
                );
                CREATE INDEX IF NOT EXISTS IX_Missions_ProjectId ON Missions(ProjectId);
                CREATE TABLE IF NOT EXISTS MissionElement (
                    MissionElementID TEXT NOT NULL PRIMARY KEY,
                    MissionID TEXT NOT NULL REFERENCES Missions(MissionID) ON DELETE CASCADE,
                    Name TEXT NOT NULL CHECK(length(trim(Name)) > 0),
                    Description TEXT NOT NULL DEFAULT '',
                    MyType INTEGER NOT NULL
                );
                CREATE INDEX IF NOT EXISTS IX_MissionElement_MissionID ON MissionElement(MissionID);
                """;
            command.ExecuteNonQuery();
            ObjectPropertyColumns.Ensure(connection, "Missions", typeof(Mission), Mapped);
            return connection;
        }
        catch { connection.Dispose(); throw; }
    }

    public IReadOnlyList<Mission> Load(string projectId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT MissionID,MissionName,Description,Narrative,Theme
            FROM Missions WHERE ProjectId=$project ORDER BY MissionName COLLATE NOCASE,MissionID;
            """;
        command.Parameters.AddWithValue("$project", projectId);
        using var reader = command.ExecuteReader();
        var missions = new List<Mission>();
        while (reader.Read())
            missions.Add(new Mission {
                MissionID = reader.GetString(0), MissionName = reader.GetString(1),
                Description = reader.GetString(2), Narrative = reader.GetString(3), Theme = reader.GetString(4)
            });
        reader.Close();
        foreach (var mission in missions) ObjectPropertyColumns.Restore(connection, "Missions", "MissionID", mission.MissionID, mission, Mapped);
        var byId = missions.ToDictionary(m => m.MissionID);
        using var elementsCommand = connection.CreateCommand();
        elementsCommand.CommandText = """
            SELECT e.MissionElementID,e.MissionID,e.Name,e.Description,e.MyType
            FROM MissionElement e JOIN Missions m ON m.MissionID=e.MissionID
            WHERE m.ProjectId=$project ORDER BY e.Name COLLATE NOCASE,e.MissionElementID;
            """;
        elementsCommand.Parameters.AddWithValue("$project", projectId);
        using var elementsReader = elementsCommand.ExecuteReader();
        while (elementsReader.Read())
        {
            var mission = byId[elementsReader.GetString(1)];
            var type = (MissionElement.ElementTypeEnum)elementsReader.GetInt32(4);
            if (!Enum.IsDefined(type)) throw new InvalidDataException("A saved mission element has an unsupported type.");
            mission.Elements.Add(new MissionElement {
                MissionElementID = elementsReader.GetString(0), MyMission = mission,
                Name = elementsReader.GetString(2), Description = elementsReader.GetString(3), MyType = type
            });
        }
        elementsReader.Close();
        foreach(var mission in missions)
        {
            if(mission.CurrentElement is { } selected)
                mission.CurrentElement=mission.Elements.FirstOrDefault(e=>e.MissionElementID==selected.MissionElementID);
        }
        return missions;
    }

    public void Create(string projectId, Mission mission) => Save(projectId, mission, false);
    public void Update(string projectId, Mission mission) => Save(projectId, mission, true);

    private void Save(string projectId, Mission mission, bool update)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentNullException.ThrowIfNull(mission);
        if (string.IsNullOrWhiteSpace(mission.MissionName)) throw new ArgumentException("Enter a mission name.");
        if (update) ArgumentException.ThrowIfNullOrWhiteSpace(mission.MissionID);
        var id = update ? mission.MissionID : Guid.NewGuid().ToString();
        using var connection = Open();
        using var command = connection.CreateCommand();
        using var transaction = connection.BeginTransaction();
        command.Transaction = transaction;
        command.CommandText = update ? """
            UPDATE Missions SET MissionName=$name,Description=$description,Narrative=$narrative,Theme=$theme
            WHERE MissionID=$id AND ProjectId=$project;
            """ : """
            INSERT INTO Missions(MissionID,ProjectId,MissionName,Description,Narrative,Theme)
            VALUES($id,$project,$name,$description,$narrative,$theme);
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$name", mission.MissionName.Trim());
        command.Parameters.AddWithValue("$description", mission.Description ?? "");
        command.Parameters.AddWithValue("$narrative", mission.Narrative ?? "");
        command.Parameters.AddWithValue("$theme", mission.Theme ?? "");
        if (command.ExecuteNonQuery() != 1)
            throw new InvalidOperationException("This mission is no longer in the current project. Refresh the list.");
        ObjectPropertyColumns.Save(connection, transaction, "Missions", "MissionID", id, mission, Mapped);
        transaction.Commit();
        mission.MissionID = id;
        mission.MissionName = mission.MissionName.Trim();
    }

    public void AddElement(string projectId, Mission mission, MissionElement element)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentNullException.ThrowIfNull(mission);
        ArgumentNullException.ThrowIfNull(element);
        ArgumentException.ThrowIfNullOrWhiteSpace(mission.MissionID);
        if (string.IsNullOrWhiteSpace(element.Name)) throw new ArgumentException("Enter an element name.");
        if (!Enum.IsDefined(element.MyType)) throw new ArgumentException("Choose a valid element type.");
        var id = Guid.NewGuid().ToString();
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO MissionElement(MissionElementID,MissionID,Name,Description,MyType)
            SELECT $id,MissionID,$name,$description,$type FROM Missions
            WHERE MissionID=$mission AND ProjectId=$project;
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$mission", mission.MissionID);
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$name", element.Name.Trim());
        command.Parameters.AddWithValue("$description", element.Description ?? "");
        command.Parameters.AddWithValue("$type", (int)element.MyType);
        if (command.ExecuteNonQuery() != 1)
            throw new InvalidOperationException("The selected mission is no longer in this project. Refresh the mission list.");
        element.MissionElementID = id;
        element.Name = element.Name.Trim();
        element.MyMission = mission;
        mission.Elements.Add(element);
        mission.CurrentElement = element;
    }
    public bool Remove(string projectId, string missionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(missionId);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Missions WHERE ProjectId=$project AND MissionID=$id;";
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$id", missionId);
        return command.ExecuteNonQuery() == 1;
    }
}
