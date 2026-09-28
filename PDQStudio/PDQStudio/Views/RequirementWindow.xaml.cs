using System.Windows;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Views;
public partial class RequirementWindow : Window
{
    private readonly RequirementsStore _store;
    private readonly string _projectId;
    private readonly string _missionId;
    private readonly RequirementKind _kind;
    private readonly string? _existingId;
    public string? SavedRequirementId { get; private set; }

    public RequirementWindow(RequirementsStore store, string projectId, Mission mission,
        RequirementKind kind, string? existingId = null, string? title = null)
    {
        InitializeComponent();
        _store = store; _projectId = projectId; _missionId = mission.MissionID;
        _kind = kind; _existingId = existingId;
        var type = kind == RequirementKind.MissionRequirement ? "Mission Requirement" : "System Requirement";
        Title = Heading.Text = (existingId is null ? "New " : "Edit ") + type;
        MissionLabel.Text = "Mission: " + mission.MissionName;
        IdLabel.Text = existingId is null ? "ID will be assigned when saved." : "ID: " + existingId;
        TitleInput.Text = title ?? "";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SavedRequirementId = _store.Save(_projectId, _missionId, _kind, TitleInput.Text, _existingId);
            DialogResult = true;
        }
        catch (Exception ex) { ErrorText.Text = "Could not save requirement: " + ex.Message; }
    }
}
