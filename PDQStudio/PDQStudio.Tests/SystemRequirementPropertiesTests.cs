using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Tests;
public sealed class SystemRequirementPropertiesTests
{
    [Fact]
    public void CreateAndEditKeepPropertiesAndRelatedRequirements()
    {
        var directory = Path.Combine(Path.GetTempPath(), "system-requirement-" + Guid.NewGuid());
        try
        {
            var db = Path.Combine(directory, "test.db");
            var mission = new Mission { MissionName = "Mission" };
            new MissionsStore(db).Create("project", mission);
            var store = new RequirementsStore(db);
            var model = new SystemRequirement("SYS-001", "Performance", "The system shall meet its target.", SE_RequirementType.Performance)
            { Priority = RequirementPriority.Should, Verification = VerificationMethod.Test, UModelDiagramRef = "model.ump#requirements" };
            model.DerivedRequirements.Add(new SystemRequirement("SYS-002", "Child", "Child requirement"));
            model.DerivedFrom.Add(new UseCase("Launch", new HumanActor("Operator")));
            model.DerivedFrom.Add(new UseCase("Monitor", new SystemActor("Controller")));
            model.DerivedFrom.Add(new UseCase("Track", new ExternalSystemActor("Ground station")));
            model.AllocatedToLogical.Add(new LogicalComponent("Guidance"));
            model.AllocatedToPhysical.Add(new PhysicalComponent("Flight computer"));
            model.RecordVerification(VerificationResult.Inconclusive, "Pending evidence");
            var id = store.Save("project", mission.MissionID, RequirementKind.SystemRequirement, model.Title, properties: model);
            var loaded = Assert.Single(store.Load("project", mission.MissionID).SystemRequirements);
            Assert.Equal(id, RequirementsStore.GetRecordId(loaded));
            Assert.Equal(model.RequirementId, loaded.RequirementId);
            Assert.Equal("SYS-001", loaded.RequirementNumber);
            Assert.Equal(model.Text, loaded.Text);
            Assert.Equal(model.Type, loaded.Type);
            Assert.Equal(model.Priority, loaded.Priority);
            Assert.Equal(model.Verification, loaded.Verification);
            Assert.Equal(model.CreatedAt, loaded.CreatedAt);
            Assert.Equal(model.UpdatedAt, loaded.UpdatedAt);
            Assert.Equal(model.VerificationNotes, loaded.VerificationNotes);
            Assert.Equal(model.VerificationResultValue, loaded.VerificationResultValue);
            Assert.Equal(model.UModelDiagramRef, loaded.UModelDiagramRef);
            Assert.Equal("Child", Assert.Single(loaded.DerivedRequirements).Title);
            Assert.Equal(3, loaded.DerivedFrom.Count);
            Assert.IsType<HumanActor>(loaded.DerivedFrom[0].PrimaryActor);
            Assert.IsType<SystemActor>(loaded.DerivedFrom[1].PrimaryActor);
            Assert.IsType<ExternalSystemActor>(loaded.DerivedFrom[2].PrimaryActor);
            Assert.Equal("Operator", loaded.DerivedFrom[0].PrimaryActor.Name);
            Assert.Equal("Guidance", Assert.Single(loaded.AllocatedToLogical).Name);
            Assert.Equal("Flight computer", Assert.Single(loaded.AllocatedToPhysical).Name);
            loaded.Text = "Edited";
            store.Save("project", mission.MissionID, RequirementKind.SystemRequirement, "Renamed", id, loaded);
            loaded = Assert.Single(store.Load("project", mission.MissionID).SystemRequirements);
            Assert.Equal("Edited", loaded.Text);
            Assert.Equal("Renamed", loaded.Title);
            Assert.Single(loaded.DerivedRequirements);
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
    }
}
