using System.IO;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SE_Library;
using Documents;
using Mathematics;

namespace PDQStudio.Services;

public sealed record MissionElementChoice(
    string Id, string Name, string Description, MissionElement.ElementTypeEnum Type,
    string Source, bool IsSystem, string DetailsJson = "{}");

/// <summary>Persists the editable identification and narrative fields of project Mission objects.</summary>
public sealed class MissionsStore
{
    private static readonly string[] Mapped = { "MissionID", "MissionName", "Description", "Narrative", "Theme", "Elements", "MissionRequirements", "FlightPlan" };
    public string DatabasePath { get; }
    public MissionsStore(string? databasePath = null) =>
        DatabasePath = Path.GetFullPath(databasePath ?? SystemsLibraryStore.DefaultPath);

    internal void EnsureSchema() { using var connection = Open(); }

    public static string SerializeStakeholder(IReadOnlyDictionary<string, string> values, string description)
    {
        static string Value(IReadOnlyDictionary<string, string> source, string key) =>
            source.TryGetValue(key, out var value) ? value.Trim() : "";
        static double Number(IReadOnlyDictionary<string, string> source, string key)
        {
            var text = Value(source, key);
            if (double.TryParse(text, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var value)) return value;
            throw new ArgumentException($"{key} must be a number.");
        }
        static bool Boolean(IReadOnlyDictionary<string, string> source, string key)
        {
            var text = Value(source, key);
            if (bool.TryParse(text, out var value)) return value;
            throw new ArgumentException($"{key} must be true or false.");
        }
        if (Boolean(values, "IsAdversary"))
            throw new ArgumentException("SE_Stakeholder requires Is Adversary to be false.");
        var stakeholder = new SE_Stakeholder
        {
            FirstName = Value(values, "FirstName"), LastName = Value(values, "LastName"),
            UserName = Value(values, "UserName"), ID = Value(values, "ID"),
            Description = description, IsAdversary = false
        };
        var pointTypeText = Value(values, "MyPosition.MyType");
        if (!Enum.TryParse<Point.PointTypeEnum>(pointTypeText, true, out var pointType) || !Enum.IsDefined(pointType))
            throw new ArgumentException("My Position My Type must be Cartesian, Cylindrical, Spherical, or Complex.");
        stakeholder.MyPosition = new Point
        {
            PointID = Value(values, "MyPosition.PointID"), MyType = pointType,
            X_Value = Number(values, "MyPosition.X_Value"), Y_Value = Number(values, "MyPosition.Y_Value"),
            Z_Value_Cartesian = Number(values, "MyPosition.Z_Value_Cartesian"),
            Longitude = Number(values, "MyPosition.Longitude"), Latitude = Number(values, "MyPosition.Latitude"),
            Altitude = Number(values, "MyPosition.Altitude")
        };

        var roleRecords = values.TryGetValue("StakeholderRoles", out var roleRecordsJson)
            ? JsonConvert.DeserializeObject<List<StakeholderRoleProperty>>(roleRecordsJson) ?? [] : [];
        if (roleRecords.Count == 0 && !string.IsNullOrWhiteSpace(Value(values, "Role.Name")))
            roleRecords.Add(new StakeholderRoleProperty(Guid.NewGuid().ToString(), Value(values, "Role.Name"),
                Value(values, "Role.RoleID"), Value(values, "Role.RoleDescription"),
                Value(values, "Role.Group"), Value(values, "Role.DeveloperRole")));
        foreach (var roleRecord in roleRecords)
        {
            if (!Enum.TryParse<Role.RoleGroupEnum>(roleRecord.Group, true, out var group) || !Enum.IsDefined(group))
                throw new ArgumentException("Role Group must be one of the values in RoleGroupEnum.");
            if (!Enum.TryParse<Role.DeveloperRoleEnum>(roleRecord.DeveloperRole, true, out var developerRole) || !Enum.IsDefined(developerRole))
                throw new ArgumentException("Developer Role must be one of the values in DeveloperRoleEnum.");
            var role = new Role
            {
                Name = roleRecord.Name, RoleID = roleRecord.RoleID,
                RoleDescription = roleRecord.RoleDescription, Group = group, DeveloperRole = developerRole
            };
            stakeholder.Role ??= role;
            stakeholder.Roles.Add(role);
        }

        var needRecords = values.TryGetValue("StakeholderNeeds", out var needRecordsJson)
            ? JsonConvert.DeserializeObject<List<StakeholderNeedsStatementProperty>>(needRecordsJson) ?? [] : [];
        if (needRecords.Count == 0 && values.Any(x => x.Key.StartsWith("CurrentNeed.", StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(x.Value)))
            needRecords.Add(new StakeholderNeedsStatementProperty(Guid.NewGuid().ToString(), Value(values, "CurrentNeed.Name"),
                Value(values, "CurrentNeed.ID"), Value(values, "CurrentNeed.Description"),
                Value(values, "CurrentNeed.AsAStatements"), Value(values, "CurrentNeed.INeedStatements"),
                Value(values, "CurrentNeed.SoThatStatements"), Boolean(values, "CurrentNeed.IsSatisfied"),
                Value(values, "CurrentNeed.RoleNames"), Value(values, "CurrentNeed.AssociatedRequirementID"),
                Value(values, "CurrentNeed.AssociatedRequirementTitle")));
        foreach (var needRecord in needRecords)
        {
            var need = new NeedsStatement
            {
                Name = needRecord.Name, ID = needRecord.NeedID,
                Description = needRecord.Description, IsSatisfied = needRecord.IsSatisfied
            };
            need.AsAStatements.AddRange(needRecord.AsAStatements.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
            need.INeedStatements.AddRange(needRecord.INeedStatements.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
            need.SoThatStatements.AddRange(needRecord.SoThatStatements.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
            foreach (var roleNameItem in needRecord.RoleNames.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                need.MyRoles.Add(new Role { Name = roleNameItem });
            var requirementId = needRecord.AssociatedRequirementID;
            var requirementTitle = needRecord.AssociatedRequirementTitle;
            if (!string.IsNullOrWhiteSpace(requirementId) || !string.IsNullOrWhiteSpace(requirementTitle))
                need.AssociatedRequirement = new MissionRequirement(requirementId, requirementTitle);
            stakeholder.CurrentNeed ??= need;
            stakeholder.MyNeeds.Add(need);
        }
        static JObject RoleJson(Role role) => new()
        {
            ["Name"] = role.Name, ["RoleID"] = role.RoleID,
            ["RoleDescription"] = role.RoleDescription,
            ["Group"] = role.Group.ToString(), ["DeveloperRole"] = role.DeveloperRole.ToString()
        };
        static JObject NeedJson(NeedsStatement need) => new()
        {
            ["Name"] = need.Name, ["ID"] = need.ID, ["Description"] = need.Description,
            ["AsAStatements"] = JArray.FromObject(need.AsAStatements),
            ["INeedStatements"] = JArray.FromObject(need.INeedStatements),
            ["SoThatStatements"] = JArray.FromObject(need.SoThatStatements),
            ["IsSatisfied"] = need.IsSatisfied,
            ["MyRoles"] = new JArray(need.MyRoles.Select(x => new JObject { ["Name"] = x.Name })),
            ["AssociatedRequirement"] = need.AssociatedRequirement is null ? null : new JObject
            {
                ["ID"] = need.AssociatedRequirement.ID, ["Title"] = need.AssociatedRequirement.Title
            }
        };
        var roleJson = stakeholder.Role is null ? null : RoleJson(stakeholder.Role);
        var needJson = stakeholder.CurrentNeed is null ? null : NeedJson(stakeholder.CurrentNeed);
        var snapshot = new JObject
        {
            ["$type"] = typeof(SE_Stakeholder).FullName,
            ["FirstName"] = stakeholder.FirstName, ["LastName"] = stakeholder.LastName,
            ["UserName"] = stakeholder.UserName, ["ID"] = stakeholder.ID,
            ["FullName"] = stakeholder.FullName, ["IsAdversary"] = stakeholder.IsAdversary,
            ["Description"] = stakeholder.Description,
            ["MyPosition"] = new JObject
            {
                ["PointID"] = stakeholder.MyPosition.PointID,
                ["MyType"] = stakeholder.MyPosition.MyType.ToString(),
                ["X_Value"] = stakeholder.MyPosition.X_Value,
                ["Y_Value"] = stakeholder.MyPosition.Y_Value,
                ["Z_Value_Cartesian"] = stakeholder.MyPosition.Z_Value_Cartesian,
                ["Longitude"] = stakeholder.MyPosition.Longitude,
                ["Latitude"] = stakeholder.MyPosition.Latitude,
                ["Altitude"] = stakeholder.MyPosition.Altitude
            },
            ["Role"] = roleJson, ["Roles"] = new JArray(stakeholder.Roles.Select(RoleJson)),
            ["CurrentNeed"] = needJson,
            ["MyNeeds"] = new JArray(stakeholder.MyNeeds.Select(NeedJson)),
            ["CurrentMission"] = null, ["MyMissions"] = new JArray()
        };
        return snapshot.ToString(Formatting.Indented);
    }

    private SqliteConnection Open()
    {
        new SystemsLibraryStore(DatabasePath).EnsureSchema();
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
                    ProjectId TEXT NOT NULL,
                    Name TEXT NOT NULL CHECK(length(trim(Name)) > 0),
                    Description TEXT NOT NULL DEFAULT '',
                    MyType INTEGER NOT NULL,
                    DetailsJson TEXT NOT NULL DEFAULT '{}'
                );
                CREATE TABLE IF NOT EXISTS SysML_UseCase (
                    MissionElementID TEXT NOT NULL PRIMARY KEY REFERENCES MissionElement(MissionElementID) ON DELETE CASCADE,
                    Id TEXT NOT NULL UNIQUE,
                    Name TEXT NOT NULL,
                    Description TEXT NOT NULL DEFAULT '',
                    CreatedOn TEXT NOT NULL,
                    LastUpdatedOn TEXT NOT NULL,
                    TagsJson TEXT NOT NULL DEFAULT '[]',
                    MetadataJson TEXT NOT NULL DEFAULT '{}',
                    StepsJson TEXT NOT NULL DEFAULT '[]',
                    AssociatedRequirementsJson TEXT NOT NULL DEFAULT '[]'
                );
                CREATE TABLE IF NOT EXISTS MissionElementMembership (
                    MissionID TEXT NOT NULL REFERENCES Missions(MissionID) ON DELETE CASCADE,
                    MissionElementID TEXT NOT NULL REFERENCES MissionElement(MissionElementID) ON DELETE CASCADE,
                    PRIMARY KEY(MissionID,MissionElementID));
                CREATE TABLE IF NOT EXISTS MissionElementSystem (
                    MissionElementID TEXT NOT NULL PRIMARY KEY REFERENCES MissionElement(MissionElementID) ON DELETE CASCADE,
                    SystemId TEXT NOT NULL REFERENCES SE_System(ID));
                """;
            command.ExecuteNonQuery();
            EnsureColumn(connection, "MissionElement", "DetailsJson", "TEXT NOT NULL DEFAULT '{}'");
            MigrateMissionElementOwnership(connection);
            command.CommandText = """
                CREATE INDEX IF NOT EXISTS IX_MissionElement_ProjectId ON MissionElement(ProjectId);
                CREATE INDEX IF NOT EXISTS IX_MissionElementMembership_ElementId ON MissionElementMembership(MissionElementID);
                CREATE INDEX IF NOT EXISTS IX_MissionElementSystem_SystemLookup ON MissionElementSystem(SystemId);
                DROP INDEX IF EXISTS IX_MissionElementSystem_SystemId;
                """;
            command.ExecuteNonQuery();
            ObjectPropertyColumns.Ensure(connection, "Missions", typeof(Mission), Mapped);
            return connection;
        }
        catch { connection.Dispose(); throw; }
    }

    private static void MigrateMissionElementOwnership(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        const string hasProject = "SELECT COUNT(*) FROM pragma_table_info('MissionElement') WHERE name='ProjectId'";
        command.CommandText = hasProject;
        if ((long)command.ExecuteScalar()! != 0) return;

        // Keep child rows intact during the table replacement. The migration is rerunnable
        // and backfills old owner links once, so removing a link remains permanent.
        command.CommandText = "PRAGMA foreign_keys=OFF";
        command.ExecuteNonQuery();
        try
        {
            using var transaction = connection.BeginTransaction();
            command.Transaction = transaction;
            command.CommandText = hasProject;
            if ((long)command.ExecuteScalar()! != 0) return;

            command.CommandText = """
                INSERT OR IGNORE INTO MissionElementMembership(MissionID,MissionElementID)
                    SELECT MissionID,MissionElementID FROM MissionElement;
                CREATE TABLE MissionElement_ProjectOwned (
                    MissionElementID TEXT NOT NULL PRIMARY KEY,
                    ProjectId TEXT NOT NULL,
                    Name TEXT NOT NULL CHECK(length(trim(Name)) > 0),
                    Description TEXT NOT NULL DEFAULT '',
                    MyType INTEGER NOT NULL,
                    DetailsJson TEXT NOT NULL DEFAULT '{}'
                );
                INSERT INTO MissionElement_ProjectOwned(MissionElementID,ProjectId,Name,Description,MyType,DetailsJson)
                    SELECT e.MissionElementID,m.ProjectId,e.Name,e.Description,e.MyType,e.DetailsJson
                    FROM MissionElement e LEFT JOIN Missions m ON m.MissionID=e.MissionID;
                DROP TABLE MissionElement;
                ALTER TABLE MissionElement_ProjectOwned RENAME TO MissionElement;
                """;
            command.ExecuteNonQuery();
            transaction.Commit();
        }
        finally
        {
            command.Transaction = null;
            command.CommandText = "PRAGMA foreign_keys=ON";
            command.ExecuteNonQuery();
        }
    }

    private static void EnsureColumn(SqliteConnection connection, string table, string column, string definition)
    {
        using var info = connection.CreateCommand();
        info.CommandText = $"PRAGMA table_info({table})";
        using var reader = info.ExecuteReader();
        while (reader.Read()) if (reader.GetString(1) == column) return;
        reader.Close();
        using var alter = connection.CreateCommand();
        alter.CommandText = $"ALTER TABLE {table} ADD COLUMN {column} {definition}";
        alter.ExecuteNonQuery();
    }

    public IReadOnlyList<Mission> Load(string projectId)
    {
        var rows = LoadCore(projectId);
        var plans = new FlightPlanStore(DatabasePath);
        foreach (var mission in rows) mission.FlightPlan = plans.Load(mission.MissionID);
        return rows;
    }
    private IReadOnlyList<Mission> LoadCore(string projectId)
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
            SELECT e.MissionElementID,m.MissionID,e.Name,e.Description,e.MyType
            FROM MissionElement e JOIN MissionElementMembership link ON link.MissionElementID=e.MissionElementID
            JOIN Missions m ON m.MissionID=link.MissionID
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

    public void AddElement(string projectId, Mission? mission, MissionElement element,
        IReadOnlyDictionary<string, string>? details = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentNullException.ThrowIfNull(element);
        if (mission is not null) ArgumentException.ThrowIfNullOrWhiteSpace(mission.MissionID);
        if (string.IsNullOrWhiteSpace(element.Name)) throw new ArgumentException("Enter an element name.");
        if (!Enum.IsDefined(element.MyType)) throw new ArgumentException("Choose a valid element type.");
        var id = Guid.NewGuid().ToString();
        new SystemsLibraryStore(DatabasePath).EnsureSchema();
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO MissionElement(MissionElementID,ProjectId,Name,Description,MyType,DetailsJson)
            SELECT $id,$project,$name,$description,$type,$details
            WHERE $mission IS NULL OR EXISTS(SELECT 1 FROM Missions WHERE MissionID=$mission AND ProjectId=$project);
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$mission", (object?)mission?.MissionID ?? DBNull.Value);
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$name", element.Name.Trim());
        command.Parameters.AddWithValue("$description", element.Description ?? "");
        command.Parameters.AddWithValue("$type", (int)element.MyType);
        command.Parameters.AddWithValue("$details", JsonConvert.SerializeObject(details ?? new Dictionary<string, string>()));
        if (command.ExecuteNonQuery() != 1)
            throw new InvalidOperationException("The selected mission is no longer in this project. Refresh the mission list.");
        if (element.MyType == MissionElement.ElementTypeEnum.UseCase)
            SaveUseCase(connection, transaction, id, element.Name.Trim(), element.Description ?? "", details ?? new Dictionary<string, string>());
        if (mission is not null) LinkElement(connection, transaction, mission.MissionID, id);
        EnsureElementSystem(connection, transaction, projectId, id, element.Name.Trim(), element.Description ?? "", element.MyType);
        transaction.Commit();
        element.MissionElementID = id;
        element.Name = element.Name.Trim();
        element.MyMission = mission;
        if (mission is not null)
        {
            mission.Elements.Add(element);
            mission.CurrentElement = element;
        }
    }
    public IReadOnlyList<MissionElement> LoadProjectElements(string projectId, MissionElement.ElementTypeEnum type) =>
        LoadExistingChoices(projectId, type).Where(choice => !choice.IsSystem).Select(choice => new MissionElement
        {
            MissionElementID = choice.Id, Name = choice.Name, Description = choice.Description, MyType = choice.Type
        }).ToList();

    public IReadOnlyList<MissionElementChoice> LoadExistingChoices(
        string projectId, MissionElement.ElementTypeEnum type)
    {
        using var connection = Open();
        using var elementCommand = connection.CreateCommand();
        elementCommand.CommandText = """
            SELECT DISTINCT e.MissionElementID,e.Name,e.Description,e.MyType,e.DetailsJson
            FROM MissionElement e
            WHERE e.ProjectId=$project AND e.MyType=$type ORDER BY e.Name COLLATE NOCASE;
            """;
        elementCommand.Parameters.AddWithValue("$project", projectId);
        elementCommand.Parameters.AddWithValue("$type", (int)type);
        var choices = new List<MissionElementChoice>();
        using (var elementReader = elementCommand.ExecuteReader())
            while (elementReader.Read()) choices.Add(new MissionElementChoice(
                elementReader.GetString(0), elementReader.GetString(1), elementReader.GetString(2),
                (MissionElement.ElementTypeEnum)elementReader.GetInt32(3), "Mission element", false,
                elementReader.GetString(4)));

        var systemType = ToSystemType(type);
        if (systemType is null) return choices;

        using var mappedCommand = connection.CreateCommand();
        mappedCommand.CommandText = """
            SELECT mes.SystemId FROM MissionElementSystem mes
            JOIN MissionElement e ON e.MissionElementID=mes.MissionElementID
            WHERE e.ProjectId=$project;
            """;
        mappedCommand.Parameters.AddWithValue("$project", projectId);
        using var reader = mappedCommand.ExecuteReader();
        var mappedSystemIds = new HashSet<string>();
        while (reader.Read()) mappedSystemIds.Add(reader.GetString(0));

        choices.AddRange(new SystemsLibraryStore(DatabasePath).Load(projectId)
            .Where(s => s.SystemType == systemType && !mappedSystemIds.Contains(s.ID!))
            .Select(s => new MissionElementChoice(
                s.ID!, s.Name ?? "", s.Description ?? "", type, "System", true)));
        return choices.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Source).ToList();
    }

    public IReadOnlyList<MissionElementChoice> LoadActorChoices(string projectId) =>
        LoadExistingChoices(projectId, MissionElement.ElementTypeEnum.Stakeholder)
            .Concat(LoadExistingChoices(projectId, MissionElement.ElementTypeEnum.User))
            .Where(x => !x.IsSystem)
            .DistinctBy(x => x.Id)
            .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Type)
            .ToList();

    public IReadOnlyDictionary<string, string> LoadElementDetails(string projectId, string elementId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT e.DetailsJson FROM MissionElement e WHERE e.ProjectId=$project AND e.MissionElementID=$element";
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$element", elementId);
        var json = command.ExecuteScalar() as string
            ?? throw new InvalidOperationException("The selected mission element is no longer in this project.");
        var details = JsonConvert.DeserializeObject<Dictionary<string, string>>(json) ?? new Dictionary<string, string>();
        using var useCase = connection.CreateCommand();
        useCase.CommandText = """
            SELECT u.Id,u.CreatedOn,u.LastUpdatedOn,u.TagsJson,u.MetadataJson,u.StepsJson,u.AssociatedRequirementsJson
            FROM SysML_UseCase u JOIN MissionElement e ON e.MissionElementID=u.MissionElementID
            WHERE e.ProjectId=$project AND u.MissionElementID=$element;
            """;
        useCase.Parameters.AddWithValue("$project", projectId);
        useCase.Parameters.AddWithValue("$element", elementId);
        using var reader = useCase.ExecuteReader();
        if (reader.Read())
        {
            details["SysML.Id"] = reader.GetString(0);
            details["SysML.CreatedOn"] = reader.GetString(1);
            details["SysML.LastUpdatedOn"] = reader.GetString(2);
            details["SysML.Tags"] = string.Join(Environment.NewLine, JArray.Parse(reader.GetString(3)).Values<string>());
            details["SysML.Metadata"] = string.Join(Environment.NewLine, JObject.Parse(reader.GetString(4)).Properties().Select(x => $"{x.Name}={x.Value}"));
            details["SysML.Steps"] = string.Join(Environment.NewLine, JArray.Parse(reader.GetString(5)).Children<JObject>().Select(x => (string?)x["Description"] ?? ""));
            details["SysML.AssociatedRequirements"] = string.Join(Environment.NewLine,
                JArray.Parse(reader.GetString(6)).Children<JObject>().Select(x =>
                    string.Join(" | ", new[] { (string?)x["RequirementId"] ?? "", (string?)x["Name"] ?? "", (string?)x["Text"] ?? "" }).TrimEnd(' ', '|')));
        }
        return details;
    }

    public void UpdateElement(string projectId, string elementId, string name, string description,
        IReadOnlyDictionary<string, string> details)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE MissionElement SET Name=$name,Description=$description,DetailsJson=$details
            WHERE MissionElementID=$element AND ProjectId=$project;
            """;
        command.Parameters.AddWithValue("$name", name.Trim());
        command.Parameters.AddWithValue("$description", description ?? "");
        command.Parameters.AddWithValue("$details", JsonConvert.SerializeObject(details));
        command.Parameters.AddWithValue("$element", elementId);
        command.Parameters.AddWithValue("$project", projectId);
        if (command.ExecuteNonQuery() != 1)
            throw new InvalidOperationException("The selected mission element is no longer in this project.");
        using (var typeCommand = connection.CreateCommand())
        {
            typeCommand.Transaction = transaction;
            typeCommand.CommandText = "SELECT MyType FROM MissionElement WHERE MissionElementID=$element";
            typeCommand.Parameters.AddWithValue("$element", elementId);
            if ((MissionElement.ElementTypeEnum)Convert.ToInt32(typeCommand.ExecuteScalar()) == MissionElement.ElementTypeEnum.UseCase)
                SaveUseCase(connection, transaction, elementId, name.Trim(), description ?? "", details);
        }
        transaction.Commit();
        using var mapped = connection.CreateCommand();
        mapped.CommandText = "SELECT SystemId FROM MissionElementSystem WHERE MissionElementID=$element";
        mapped.Parameters.AddWithValue("$element", elementId);
        if (mapped.ExecuteScalar() is string systemId)
        {
            var system = new SystemsLibraryStore(DatabasePath).Load(projectId).Single(s => s.ID == systemId);
            new SystemsLibraryStore(DatabasePath).Update(projectId, systemId, name, description ?? "", system.SystemType);
        }
    }

    private static void SaveUseCase(SqliteConnection connection, SqliteTransaction transaction,
        string elementId, string name, string description, IReadOnlyDictionary<string, string> details)
    {
        static string Value(IReadOnlyDictionary<string, string> source, string key, string fallback = "") =>
            source.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : fallback;
        static IEnumerable<string> Lines(string text) => text.Split(new[] { '\r', '\n' },
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var idText = Value(details, "SysML.Id", Guid.NewGuid().ToString());
        if (!Guid.TryParse(idText, out var id)) throw new ArgumentException("SysML Use Case Id must be a GUID.");
        var createdText = Value(details, "SysML.CreatedOn", DateTimeOffset.UtcNow.ToString("O"));
        var updatedText = Value(details, "SysML.LastUpdatedOn", DateTimeOffset.UtcNow.ToString("O"));
        if (!DateTimeOffset.TryParse(createdText, out var created)) throw new ArgumentException("Created On must be a date and time.");
        if (!DateTimeOffset.TryParse(updatedText, out var updated)) throw new ArgumentException("Last Updated On must be a date and time.");

        var tags = Lines(Value(details, "SysML.Tags")).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var metadata = new JObject();
        foreach (var line in Lines(Value(details, "SysML.Metadata")))
        {
            var split = line.IndexOf('=');
            if (split < 1) throw new ArgumentException("Each metadata entry must use key=value format.");
            metadata[line[..split].Trim()] = line[(split + 1)..].Trim();
        }
        var steps = new JArray(Lines(Value(details, "SysML.Steps")).Select((text, index) =>
            new JObject { ["StepNumber"] = index + 1, ["Description"] = text }));
        var requirements = new JArray(Lines(Value(details, "SysML.AssociatedRequirements")).Select(line =>
        {
            var parts = line.Split('|', 3, StringSplitOptions.TrimEntries);
            if (string.IsNullOrWhiteSpace(parts[0])) throw new ArgumentException("Each associated requirement needs an ID.");
            return new JObject
            {
                ["RequirementId"] = parts[0],
                ["Name"] = parts.Length > 1 ? parts[1] : "",
                ["Text"] = parts.Length > 2 ? parts[2] : ""
            };
        }));

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO SysML_UseCase(MissionElementID,Id,Name,Description,CreatedOn,LastUpdatedOn,TagsJson,MetadataJson,StepsJson,AssociatedRequirementsJson)
            VALUES($element,$id,$name,$description,$created,$updated,$tags,$metadata,$steps,$requirements)
            ON CONFLICT(MissionElementID) DO UPDATE SET
                Id=excluded.Id,Name=excluded.Name,Description=excluded.Description,
                LastUpdatedOn=excluded.LastUpdatedOn,TagsJson=excluded.TagsJson,
                MetadataJson=excluded.MetadataJson,StepsJson=excluded.StepsJson,
                AssociatedRequirementsJson=excluded.AssociatedRequirementsJson;
            """;
        command.Parameters.AddWithValue("$element", elementId);
        command.Parameters.AddWithValue("$id", id.ToString());
        command.Parameters.AddWithValue("$name", name);
        command.Parameters.AddWithValue("$description", description);
        command.Parameters.AddWithValue("$created", created.ToString("O"));
        command.Parameters.AddWithValue("$updated", updated.ToString("O"));
        command.Parameters.AddWithValue("$tags", JsonConvert.SerializeObject(tags));
        command.Parameters.AddWithValue("$metadata", metadata.ToString(Formatting.None));
        command.Parameters.AddWithValue("$steps", steps.ToString(Formatting.None));
        command.Parameters.AddWithValue("$requirements", requirements.ToString(Formatting.None));
        command.ExecuteNonQuery();
    }

    public MissionElement AddExistingElement(string projectId, Mission? mission, string elementId)
    {
        new SystemsLibraryStore(DatabasePath).EnsureSchema();
        using var connection = Open();
        using var tx = connection.BeginTransaction();
        using var command = connection.CreateCommand(); command.Transaction = tx;
        command.CommandText = "SELECT e.Name,e.Description,e.MyType FROM MissionElement e WHERE e.MissionElementID=$element AND e.ProjectId=$project AND ($mission IS NULL OR EXISTS(SELECT 1 FROM Missions WHERE MissionID=$mission AND ProjectId=$project))";
        command.Parameters.AddWithValue("$element", elementId);
        command.Parameters.AddWithValue("$mission", (object?)mission?.MissionID ?? DBNull.Value);
        command.Parameters.AddWithValue("$project", projectId);
        MissionElement element;
        using (var reader = command.ExecuteReader())
        {
            if (!reader.Read()) throw new InvalidOperationException("The mission or element is no longer in this project. Refresh the list.");
            element = new MissionElement { MissionElementID = elementId, Name = reader.GetString(0), Description = reader.GetString(1), MyType = (MissionElement.ElementTypeEnum)reader.GetInt32(2), MyMission = mission };
        }
        if (mission is not null) LinkElement(connection, tx, mission.MissionID, elementId);
        EnsureElementSystem(connection, tx, projectId, elementId, element.Name!, element.Description!, element.MyType);
        tx.Commit();
        if (mission is null) return element;
        var existing = mission.Elements.FirstOrDefault(e => e.MissionElementID == elementId);
        if (existing is null) mission.Elements.Add(element);
        mission.CurrentElement = existing ?? element;
        return mission.CurrentElement;
    }

    public MissionElement AddExistingSystemElement(
        string projectId, Mission? mission, string systemId, MissionElement.ElementTypeEnum type,
        IReadOnlyDictionary<string, string>? details = null)
    {
        var expectedSystemType = ToSystemType(type)
            ?? throw new ArgumentException("The selected element type is not a system type.");
        new SystemsLibraryStore(DatabasePath).EnsureSchema();
        using var connection = Open();

        using var tx = connection.BeginTransaction();
        using (var existingCommand = connection.CreateCommand())
        {
            existingCommand.Transaction = tx;
            existingCommand.CommandText = """
                SELECT e.MissionElementID FROM MissionElementSystem mapping
                JOIN MissionElement e ON e.MissionElementID=mapping.MissionElementID
                WHERE mapping.SystemId=$system AND e.ProjectId=$project;
                """;
            existingCommand.Parameters.AddWithValue("$project", projectId);
            existingCommand.Parameters.AddWithValue("$system", systemId);
            if (existingCommand.ExecuteScalar() is string existingElementId)
            {
                tx.Commit();
                return AddExistingElement(projectId, mission, existingElementId);
            }
        }

        using var command = connection.CreateCommand();
        command.Transaction = tx;
        command.CommandText = """
            SELECT s.Name,s.Description,s.SystemType FROM SE_System s
            JOIN ProjectSystem ps ON ps.SystemId=s.ID
            WHERE ps.ProjectId=$project AND s.ID=$system
              AND ($mission IS NULL OR EXISTS(SELECT 1 FROM Missions WHERE MissionID=$mission AND ProjectId=$project));
            """;
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$system", systemId);
        command.Parameters.AddWithValue("$mission", (object?)mission?.MissionID ?? DBNull.Value);
        string name, description;
        using (var reader = command.ExecuteReader())
        {
            if (!reader.Read())
                throw new InvalidOperationException("The selected system or mission is no longer in this project. Refresh the list.");
            if ((SE_System.SystemTypeEnum)reader.GetInt32(2) != expectedSystemType)
                throw new InvalidOperationException("The selected system no longer matches the selected element type.");
            name = reader.GetString(0);
            description = reader.GetString(1);
        }

        var elementId = Guid.NewGuid().ToString();
        command.Parameters.Clear();
        command.CommandText = "INSERT INTO MissionElement(MissionElementID,ProjectId,Name,Description,MyType,DetailsJson) VALUES($id,$project,$name,$description,$type,$details)";
        command.Parameters.AddWithValue("$id", elementId);
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$name", name);
        command.Parameters.AddWithValue("$description", description);
        command.Parameters.AddWithValue("$type", (int)type);
        command.Parameters.AddWithValue("$details", JsonConvert.SerializeObject(details ?? new Dictionary<string, string>()));
        command.ExecuteNonQuery();
        if (mission is not null) LinkElement(connection, tx, mission.MissionID, elementId);
        command.Parameters.Clear();
        command.CommandText = "INSERT INTO MissionElementSystem(MissionElementID,SystemId) VALUES($element,$system)";
        command.Parameters.AddWithValue("$element", elementId);
        command.Parameters.AddWithValue("$system", systemId);
        command.ExecuteNonQuery();
        tx.Commit();

        var element = new MissionElement
        {
            MissionElementID = elementId, Name = name, Description = description,
            MyType = type, MyMission = mission
        };
        if (mission is not null)
        {
            mission.Elements.Add(element);
            mission.CurrentElement = element;
        }
        return element;
    }

    private static void LinkElement(SqliteConnection db, SqliteTransaction tx, string mission, string element)
    {
        using var cmd = db.CreateCommand(); cmd.Transaction = tx;
        cmd.CommandText = "INSERT OR IGNORE INTO MissionElementMembership(MissionID,MissionElementID) VALUES($mission,$element)";
        cmd.Parameters.AddWithValue("$mission", mission); cmd.Parameters.AddWithValue("$element", element);
        cmd.ExecuteNonQuery();
    }

    private static void EnsureElementSystem(SqliteConnection db, SqliteTransaction tx, string project, string element, string name, string description, MissionElement.ElementTypeEnum type)
    {
        var systemType = ToSystemType(type);
        if (systemType is null) return;
        using var cmd = db.CreateCommand(); cmd.Transaction = tx;
        cmd.CommandText = "SELECT SystemId FROM MissionElementSystem WHERE MissionElementID=$element";
        cmd.Parameters.AddWithValue("$element", element);
        var id = cmd.ExecuteScalar() as string;
        if (id is null)
        {
            id = Guid.NewGuid().ToString();
            cmd.CommandText = "INSERT INTO SE_System(ID,Name,Description,SystemType) VALUES($id,$name,$description,$type); INSERT INTO MissionElementSystem(MissionElementID,SystemId) VALUES($element,$id)";
            cmd.Parameters.AddWithValue("$id", id); cmd.Parameters.AddWithValue("$name", name);
            cmd.Parameters.AddWithValue("$description", description); cmd.Parameters.AddWithValue("$type", (int)systemType.Value);
            cmd.ExecuteNonQuery();
        }
        else cmd.Parameters.AddWithValue("$id", id);
        cmd.CommandText = "INSERT OR IGNORE INTO ProjectSystem(ProjectId,SystemId) VALUES($project,$id)";
        cmd.Parameters.AddWithValue("$project", project); cmd.ExecuteNonQuery();
    }

    private static SE_System.SystemTypeEnum? ToSystemType(MissionElement.ElementTypeEnum type) => type switch
        {
            MissionElement.ElementTypeEnum.SoI => SE_System.SystemTypeEnum.SoI,
            MissionElement.ElementTypeEnum.SoS => SE_System.SystemTypeEnum.SoS,
            MissionElement.ElementTypeEnum.FoS => SE_System.SystemTypeEnum.FoS,
            MissionElement.ElementTypeEnum.Subsystem => SE_System.SystemTypeEnum.Subsystem,
            MissionElement.ElementTypeEnum.ConfigurationItem => SE_System.SystemTypeEnum.ConfigurationItem,
            _ => null
        };

    public bool RemoveElementFromMission(string projectId, string missionId, string elementId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            DELETE FROM MissionElementMembership
            WHERE MissionID=$mission AND MissionElementID=$element
                AND EXISTS(SELECT 1 FROM Missions WHERE MissionID=$mission AND ProjectId=$project)
                AND EXISTS(SELECT 1 FROM MissionElement WHERE MissionElementID=$element AND ProjectId=$project);
            """;
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$mission", missionId);
        command.Parameters.AddWithValue("$element", elementId);
        return command.ExecuteNonQuery() == 1;
    }

    public bool RemoveElementFromProject(string projectId, string elementId)
    {
        new StakeholderPropertyStore(DatabasePath).Initialize();
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "DELETE FROM MissionElement WHERE ProjectId=$project AND MissionElementID=$element";
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$element", elementId);
        if (command.ExecuteNonQuery() != 1) return false;

        command.CommandText = """
            DELETE FROM StakeholderRoleProperty WHERE ProjectId=$project AND StakeholderElementId=$element;
            DELETE FROM StakeholderNeedsStatementProperty WHERE ProjectId=$project AND StakeholderElementId=$element;
            """;
        command.ExecuteNonQuery();
        transaction.Commit();
        return true;
    }

    public bool Remove(string projectId, string missionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(missionId);
        using var connection = Open();
        using var command = connection.CreateCommand();
        using var transaction = connection.BeginTransaction();
        command.Transaction = transaction;
        command.CommandText = "DELETE FROM Missions WHERE ProjectId=$project AND MissionID=$id;";
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$id", missionId);
        var removed = command.ExecuteNonQuery() == 1;
        transaction.Commit();
        return removed;
    }
}
