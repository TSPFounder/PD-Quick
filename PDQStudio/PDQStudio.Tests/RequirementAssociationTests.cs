using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Tests;
public sealed class RequirementAssociationTests
{
    [Fact]
    public void AddedDocumentAndSystemRequirementSurviveSaveAndReopen()
    {
        var directory = Path.Combine(Path.GetTempPath(), "requirement-associations-" + Guid.NewGuid());
        try
        {
            var database = Path.Combine(directory, "test.db");
            var mission = new Mission { MissionName = "Test" };
            new MissionsStore(database).Create("project", mission);
            var store = new RequirementsStore(database);
            var id = store.Save("project", mission.MissionID, RequirementKind.MissionRequirement, "Mission requirement");
            var requirement = Assert.Single(store.Load("project", mission.MissionID).MissionRequirements);
            requirement.SourceDocument = new RequirementsDocument("doc-1", "Source") { FilePath = "C:\\Documents\\source.pdf", DocumentType = RequirementsDocument.RequirementsDocType.PDF };
            requirement.AddSystemRequirement(new SystemRequirement("SYS-001", "Associated", "The system shall…"));
            store.Save("project", mission.MissionID, RequirementKind.MissionRequirement, requirement.Title!, id, requirement);
            var reopened = Assert.Single(store.Load("project", mission.MissionID).MissionRequirements);
            Assert.Equal("Source", reopened.SourceDocument!.Title);
            Assert.Equal("C:\\Documents\\source.pdf", reopened.SourceDocument.FilePath);
            Assert.Equal("SYS-001", Assert.Single(reopened.AssociatedSystemRequirements).RequirementNumber);
            store.Save("project", mission.MissionID, RequirementKind.MissionRequirement, "Renamed", id, reopened);
            Assert.Single(Assert.Single(store.Load("project", mission.MissionID).MissionRequirements).AssociatedSystemRequirements);
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
    }
}
