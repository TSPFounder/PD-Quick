using Microsoft.Data.Sqlite;
using PDQStudio.Services;
using SE_Library;
using Documents;
namespace PDQStudio.Tests;
public sealed class MissionElementMembershipTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mission-links-" + Guid.NewGuid());
    private string Db => Path.Combine(_dir, "test.db");
    private Mission Create(MissionsStore store, string project, string name) { var m = new Mission { MissionName = name }; store.Create(project, m); return m; }
    [Theory]
    [InlineData(MissionElement.ElementTypeEnum.SoI, SE_System.SystemTypeEnum.SoI)]
    [InlineData(MissionElement.ElementTypeEnum.SoS, SE_System.SystemTypeEnum.SoS)]
    [InlineData(MissionElement.ElementTypeEnum.FoS, SE_System.SystemTypeEnum.FoS)]
    [InlineData(MissionElement.ElementTypeEnum.Subsystem, SE_System.SystemTypeEnum.Subsystem)]
    [InlineData(MissionElement.ElementTypeEnum.ConfigurationItem, SE_System.SystemTypeEnum.ConfigurationItem)]
    public void SystemElementsAreLinkedOnceAndSurviveOriginalMissionRemoval(MissionElement.ElementTypeEnum type, SE_System.SystemTypeEnum systemType)
    {
        var store = new MissionsStore(Db); var first = Create(store, "p", "First"); var second = Create(store, "p", "Second");
        var e = new MissionElement { Name = "Element", Description = "Description", MyType = type };
        store.AddElement("p", first, e);
        var systems = new SystemsLibraryStore(Db);
        var system = Assert.Single(systems.Load("p")); Assert.Equal(systemType, system.SystemType);
        store.AddExistingElement("p", second, e.MissionElementID!);
        store.AddExistingElement("p", second, e.MissionElementID!);
        Assert.Equal(system.ID, Assert.Single(systems.Load("p")).ID);
        Assert.Single(store.LoadProjectElements("p", type));
        Assert.All(store.Load("p"), m => Assert.Single(m.Elements));
        Assert.True(store.Remove("p", first.MissionID));
        Assert.Equal(e.MissionElementID, Assert.Single(Assert.Single(store.Load("p")).Elements).MissionElementID);
        Assert.Single(systems.Load("p"));
    }
    [Fact]
    public void SelectionIsProjectScopedAndNonSystemsStayOutOfSystems()
    {
        var store = new MissionsStore(Db); var a = Create(store, "a", "A"); var b = Create(store, "b", "B");
        var element = new MissionElement { Name = "Person", MyType = MissionElement.ElementTypeEnum.User }; store.AddElement("a", a, element);
        Assert.Empty(store.LoadProjectElements("b", MissionElement.ElementTypeEnum.User));
        Assert.Empty(store.LoadProjectElements("a", MissionElement.ElementTypeEnum.SoI));
        Assert.Throws<InvalidOperationException>(() => store.AddExistingElement("b", b, element.MissionElementID!));
        Assert.Empty(new SystemsLibraryStore(Db).Load());
        Assert.Empty(Assert.Single(store.Load("b")).Elements);
    }
    [Fact]
    public void ExistingProjectSystemAppearsAndCanBecomeMissionElementWithoutDuplicatingSystem()
    {
        var missions = new MissionsStore(Db);
        var mission = Create(missions, "p", "Mission");
        var systems = new SystemsLibraryStore(Db);
        var system = new SE_System { Name = "PDQ Test", Description = "Existing", SystemType = SE_System.SystemTypeEnum.Subsystem };
        systems.SaveNew(system, "p");

        var choice = Assert.Single(missions.LoadExistingChoices("p", MissionElement.ElementTypeEnum.Subsystem));
        Assert.True(choice.IsSystem);
        Assert.Equal(system.ID, choice.Id);
        Assert.Equal("System", choice.Source);

        var element = missions.AddExistingSystemElement("p", mission, choice.Id, choice.Type,
            new Dictionary<string, string> { ["Function"] = "Guidance" });
        Assert.Equal("PDQ Test", element.Name);
        Assert.Equal(MissionElement.ElementTypeEnum.Subsystem, element.MyType);
        Assert.Single(systems.Load("p"));
        Assert.Single(missions.LoadProjectElements("p", MissionElement.ElementTypeEnum.Subsystem));
        Assert.Equal("Guidance", missions.LoadElementDetails("p", element.MissionElementID!)["Function"]);

        var linkedChoice = Assert.Single(missions.LoadExistingChoices("p", MissionElement.ElementTypeEnum.Subsystem));
        Assert.False(linkedChoice.IsSystem);
        Assert.Equal("Mission element", linkedChoice.Source);
    }

    [Fact]
    public void ExistingSystemSelectionRejectsTypeMismatchAndAnotherProjectsSystem()
    {
        var missions = new MissionsStore(Db);
        var mission = Create(missions, "p", "Mission");
        var systems = new SystemsLibraryStore(Db);
        var subsystem = new SE_System { Name = "Subsystem", SystemType = SE_System.SystemTypeEnum.Subsystem };
        var foreign = new SE_System { Name = "Foreign", SystemType = SE_System.SystemTypeEnum.Subsystem };
        systems.SaveNew(subsystem, "p");
        systems.SaveNew(foreign, "other");

        Assert.Throws<InvalidOperationException>(() => missions.AddExistingSystemElement(
            "p", mission, subsystem.ID!, MissionElement.ElementTypeEnum.SoI));
        Assert.Throws<InvalidOperationException>(() => missions.AddExistingSystemElement(
            "p", mission, foreign.ID!, MissionElement.ElementTypeEnum.Subsystem));
        Assert.Empty(mission.Elements);
        Assert.Empty(missions.LoadProjectElements("p", MissionElement.ElementTypeEnum.Subsystem));
    }
    [Fact]
    public void TailoredDetailsPersistAndEditingSystemElementUpdatesLinkedSystem()
    {
        var store = new MissionsStore(Db); var mission = Create(store, "p", "Mission");
        var element = new MissionElement { Name = "Scenario", MyType = MissionElement.ElementTypeEnum.MissionScenario };
        store.AddElement("p", mission, element, new Dictionary<string, string> { ["Action"] = "Launch" });
        Assert.Equal("Launch", store.LoadElementDetails("p", element.MissionElementID!)["Action"]);
        store.UpdateElement("p", element.MissionElementID!, "Scenario 2", "Edited", new Dictionary<string, string> { ["Action"] = "Orbit" });
        Assert.Equal("Orbit", store.LoadElementDetails("p", element.MissionElementID!)["Action"]);
        Assert.Equal("Scenario 2", Assert.Single(store.LoadProjectElements("p", MissionElement.ElementTypeEnum.MissionScenario)).Name);

        var subsystem = new MissionElement { Name = "Subsystem", MyType = MissionElement.ElementTypeEnum.Subsystem };
        store.AddElement("p", mission, subsystem);
        store.UpdateElement("p", subsystem.MissionElementID!, "Renamed", "Changed", new Dictionary<string, string> { ["Function"] = "Control" });
        var linked = Assert.Single(new SystemsLibraryStore(Db).Load("p"));
        Assert.Equal("Renamed", linked.Name);
        Assert.Equal("Changed", linked.Description);
        Assert.Equal("Control", store.LoadElementDetails("p", subsystem.MissionElementID!)["Function"]);
    }
    [Fact]
    public void StakeholderDetailsSerializeTheRealStakeholderAndNestedNeedsStatement()
    {
        var values = new Dictionary<string, string>
        {
            ["FirstName"] = "Ada", ["LastName"] = "Lovelace", ["UserName"] = "ada",
            ["ID"] = "stakeholder-1", ["IsAdversary"] = "false",
            ["Role.Name"] = "Operator", ["Role.RoleID"] = "role-1",
            ["Role.RoleDescription"] = "Operates the system", ["Role.Group"] = "User",
            ["Role.DeveloperRole"] = "Other", ["MyPosition.PointID"] = "point-1",
            ["MyPosition.MyType"] = "Cartesian", ["MyPosition.X_Value"] = "1.5",
            ["MyPosition.Y_Value"] = "2.5", ["MyPosition.Z_Value_Cartesian"] = "3.5",
            ["MyPosition.Longitude"] = "0", ["MyPosition.Latitude"] = "0", ["MyPosition.Altitude"] = "0",
            ["CurrentNeed.Name"] = "Rapid response", ["CurrentNeed.ID"] = "need-1",
            ["CurrentNeed.Description"] = "Operational need", ["CurrentNeed.AsAStatements"] = "operator",
            ["CurrentNeed.INeedStatements"] = "rapid launch", ["CurrentNeed.SoThatStatements"] = "the mission succeeds",
            ["CurrentNeed.IsSatisfied"] = "false", ["CurrentNeed.RoleNames"] = "Operator",
            ["CurrentNeed.AssociatedRequirementID"] = "MR-1", ["CurrentNeed.AssociatedRequirementTitle"] = "Launch rapidly"
        };
        var json = MissionsStore.SerializeStakeholder(values, "Primary stakeholder");
        var stakeholder = Newtonsoft.Json.Linq.JObject.Parse(json);
        Assert.Equal(typeof(SE_Stakeholder).FullName, (string?)stakeholder["$type"]);
        Assert.Equal("Ada Lovelace", (string?)stakeholder["FullName"]);
        Assert.Equal("Primary stakeholder", (string?)stakeholder["Description"]);
        Assert.Equal(1.5, (double?)stakeholder["MyPosition"]!["X_Value"]);
        Assert.Equal("Operator", (string?)stakeholder["Role"]!["Name"]);
        Assert.Equal("Rapid response", (string?)stakeholder["CurrentNeed"]!["Name"]);
        Assert.Equal("rapid launch", (string?)stakeholder["CurrentNeed"]!["INeedStatements"]![0]);
        Assert.Equal("MR-1", (string?)stakeholder["CurrentNeed"]!["AssociatedRequirement"]!["ID"]);
        Assert.Single((Newtonsoft.Json.Linq.JArray)stakeholder["MyNeeds"]!);
    }
    [Fact]
    public void ActorChoicesContainOnlyCurrentProjectsStakeholdersAndUsers()
    {
        var store = new MissionsStore(Db);
        var current = Create(store, "p", "Current");
        var other = Create(store, "other", "Other");
        store.AddElement("p", current, new MissionElement { Name = "Stakeholder A", MyType = MissionElement.ElementTypeEnum.Stakeholder });
        store.AddElement("p", current, new MissionElement { Name = "User A", MyType = MissionElement.ElementTypeEnum.User });
        store.AddElement("p", current, new MissionElement { Name = "Subsystem A", MyType = MissionElement.ElementTypeEnum.Subsystem });
        store.AddElement("other", other, new MissionElement { Name = "Foreign Actor", MyType = MissionElement.ElementTypeEnum.User });

        var actors = store.LoadActorChoices("p");
        Assert.Equal(["Stakeholder A", "User A"], actors.Select(x => x.Name).OrderBy(x => x).ToArray());
        var allowedTypes = new[]
        {
            MissionElement.ElementTypeEnum.Stakeholder,
            MissionElement.ElementTypeEnum.User
        };
        Assert.All(actors, x => Assert.Contains(x.Type, allowedTypes));
    }
    [Fact]
    public void StakeholderRoleAndNeedPropertiesPersistToTablesAndJsonFiles()
    {
        var missions = new MissionsStore(Db); var mission = Create(missions, "p", "Mission");
        var stakeholder = new MissionElement { Name = "Operator", MyType = MissionElement.ElementTypeEnum.Stakeholder };
        missions.AddElement("p", mission, stakeholder);
        var properties = new StakeholderPropertyStore(Db);
        var role = new StakeholderRoleProperty(Guid.NewGuid().ToString(), "Flight Operator", "role-1",
            "Operates the vehicle", "User", "Other");
        var need = new StakeholderNeedsStatementProperty(Guid.NewGuid().ToString(), "Rapid response", "need-1",
            "Launch promptly", "operator", "rapid launch", "protect the mission", false, "Flight Operator", "MR-1", "Response time");

        properties.SaveRole("p", stakeholder.MissionElementID!, role);
        properties.SaveNeed("p", stakeholder.MissionElementID!, need);
        Assert.Equal(role, Assert.Single(properties.LoadRoles("p", stakeholder.MissionElementID!)));
        Assert.Equal(need, Assert.Single(properties.LoadNeeds("p", stakeholder.MissionElementID!)));

        using var db = new SqliteConnection($"Data Source={Db};Pooling=False"); db.Open();
        using var command = db.CreateCommand();
        command.CommandText = "SELECT JsonPath FROM StakeholderRoleProperty WHERE ProjectId='p' AND Id=$id";
        command.Parameters.AddWithValue("$id", role.Id); var rolePath = Assert.IsType<string>(command.ExecuteScalar());
        command.CommandText = "SELECT JsonPath FROM StakeholderNeedsStatementProperty WHERE ProjectId='p' AND Id=$id";
        command.Parameters.Clear(); command.Parameters.AddWithValue("$id", need.Id);
        var needPath = Assert.IsType<string>(command.ExecuteScalar());
        Assert.True(File.Exists(rolePath)); Assert.True(File.Exists(needPath));

        Assert.True(properties.RemoveRole("p", stakeholder.MissionElementID!, role.Id));
        Assert.True(properties.RemoveNeed("p", stakeholder.MissionElementID!, need.Id));
        Assert.False(File.Exists(rolePath)); Assert.False(File.Exists(needPath));
        Assert.Empty(properties.LoadRoles("p", stakeholder.MissionElementID!));
        Assert.Empty(properties.LoadNeeds("p", stakeholder.MissionElementID!));
    }
    [Fact]
    public void StakeholderSnapshotIncludesAllRoleAndNeedsStatementProperties()
    {
        var roles = new[]
        {
            new StakeholderRoleProperty(Guid.NewGuid().ToString(), "Operator", "r1", "Operates", "User", "Other"),
            new StakeholderRoleProperty(Guid.NewGuid().ToString(), "Reviewer", "r2", "Reviews", "Regulator", "Other")
        };
        var needs = new[]
        {
            new StakeholderNeedsStatementProperty(Guid.NewGuid().ToString(), "Speed", "n1", "Fast", "operator", "speed", "respond", false, "Operator", "MR-1", "Fast response"),
            new StakeholderNeedsStatementProperty(Guid.NewGuid().ToString(), "Safety", "n2", "Safe", "reviewer", "safety", "avoid harm", true, "Reviewer", "MR-2", "Safe operation")
        };
        var values = new Dictionary<string, string>
        {
            ["IsAdversary"] = "false", ["MyPosition.MyType"] = "Cartesian",
            ["MyPosition.X_Value"] = "0", ["MyPosition.Y_Value"] = "0", ["MyPosition.Z_Value_Cartesian"] = "0",
            ["MyPosition.Longitude"] = "0", ["MyPosition.Latitude"] = "0", ["MyPosition.Altitude"] = "0",
            ["StakeholderRoles"] = Newtonsoft.Json.JsonConvert.SerializeObject(roles),
            ["StakeholderNeeds"] = Newtonsoft.Json.JsonConvert.SerializeObject(needs)
        };
        var json = Newtonsoft.Json.Linq.JObject.Parse(MissionsStore.SerializeStakeholder(values, "Description"));
        Assert.Equal(2, ((Newtonsoft.Json.Linq.JArray)json["Roles"]!).Count);
        Assert.Equal("Operator", (string?)json["Role"]!["Name"]);
        Assert.Equal(2, ((Newtonsoft.Json.Linq.JArray)json["MyNeeds"]!).Count);
        Assert.Equal("Speed", (string?)json["CurrentNeed"]!["Name"]);
    }
    [Fact]
    public void SysMlUseCasePropertiesPersistInDedicatedTableAndReloadForEditing()
    {
        var store = new MissionsStore(Db);
        var mission = Create(store, "p", "Mission");
        var sysmlId = Guid.NewGuid().ToString();
        var created = "2026-10-06T12:00:00.0000000+00:00";
        var details = new Dictionary<string, string>
        {
            ["SysML.Id"] = sysmlId,
            ["SysML.CreatedOn"] = created,
            ["SysML.LastUpdatedOn"] = "2026-10-06T12:01:00.0000000+00:00",
            ["SysML.Tags"] = "flight\nsafety\nflight",
            ["SysML.Metadata"] = "owner=Systems\nstatus=Draft",
            ["SysML.Steps"] = "Power on\nRun self-test",
            ["SysML.AssociatedRequirements"] = "REQ-1 | Startup | The system shall start",
            ["PrimaryActor"] = "Operator", ["Preconditions"] = "Power available", ["Postconditions"] = "Ready"
        };
        var element = new MissionElement { Name = "Start System", Description = "Startup", MyType = MissionElement.ElementTypeEnum.UseCase };
        store.AddElement("p", mission, element, details);

        var loaded = store.LoadElementDetails("p", element.MissionElementID!);
        Assert.Equal(sysmlId, loaded["SysML.Id"]);
        Assert.Equal("flight" + Environment.NewLine + "safety", loaded["SysML.Tags"]);
        Assert.Equal("Power on" + Environment.NewLine + "Run self-test", loaded["SysML.Steps"]);
        Assert.Equal("Operator", loaded["PrimaryActor"]);

        using var db = new SqliteConnection($"Data Source={Db};Pooling=False");
        db.Open(); using var command = db.CreateCommand();
        command.CommandText = "SELECT Name,Description,CreatedOn,TagsJson,MetadataJson,StepsJson,AssociatedRequirementsJson FROM SysML_UseCase WHERE MissionElementID=$id";
        command.Parameters.AddWithValue("$id", element.MissionElementID);
        using var reader = command.ExecuteReader(); Assert.True(reader.Read());
        Assert.Equal("Start System", reader.GetString(0)); Assert.Equal("Startup", reader.GetString(1));
        Assert.Equal(created, reader.GetString(2)); Assert.Contains("flight", reader.GetString(3));
        Assert.Contains("Systems", reader.GetString(4)); Assert.Contains("StepNumber", reader.GetString(5));
        Assert.Contains("REQ-1", reader.GetString(6));
    }
    [Fact]
    public void FoSMigrationPreservesLegacySystemColumnsAndProjectLinks()
    {
        Directory.CreateDirectory(_dir);
        using (var db = new SqliteConnection($"Data Source={Db};Pooling=False"))
        {
            db.Open(); using var cmd = db.CreateCommand();
            cmd.CommandText = "CREATE TABLE SE_System (ID TEXT PRIMARY KEY,Name TEXT NOT NULL,Description TEXT NOT NULL DEFAULT '',SystemType INTEGER NOT NULL CHECK(SystemType IN (0,1,2,3,4)),Extra TEXT); CREATE TABLE ProjectSystem(ProjectId TEXT NOT NULL,SystemId TEXT NOT NULL REFERENCES SE_System(ID),PRIMARY KEY(ProjectId,SystemId)); INSERT INTO SE_System VALUES('old','Old','keep',1,'preserved'); INSERT INTO ProjectSystem VALUES('p','old');"; cmd.ExecuteNonQuery();
        }
        var systems = new SystemsLibraryStore(Db); Assert.Equal("old", Assert.Single(systems.Load("p")).ID);
        systems.SaveNew(new SE_System { Name = "Family", SystemType = SE_System.SystemTypeEnum.FoS }, "p");
        Assert.Equal(2, systems.Load("p").Count);
        using var connection = new SqliteConnection($"Data Source={Db};Pooling=False"); connection.Open();
        using var check = connection.CreateCommand(); check.CommandText = "SELECT Extra FROM SE_System WHERE ID='old'";
        Assert.Equal("preserved", check.ExecuteScalar());
        check.CommandText = "PRAGMA foreign_key_check"; using var reader = check.ExecuteReader(); Assert.False(reader.Read());
    }
    public void Dispose() { if(Directory.Exists(_dir)) Directory.Delete(_dir,true); }
}
