using System.Windows;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Views;
public partial class MissionWindow : Window
{
    private readonly MissionsStore _store;
    private readonly string _projectId;
    private readonly string? _existingId;
    public string? SavedMissionId { get; private set; }

    public MissionWindow(MissionsStore store, string projectId, Mission? mission = null)
    {
        InitializeComponent();
        _store = store;
        _projectId = projectId;
        _existingId = mission?.MissionID;
        if (mission is not null)
        {
            Title = Heading.Text = "Edit Mission";
            NameInput.Text = mission.MissionName;
            DescriptionInput.Text = mission.Description;
            ThemeInput.Text = mission.Theme;
            NarrativeInput.Text = mission.Narrative;
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            // Use a copy so Cancel and failed saves cannot mutate the selected list item.
            var mission = _existingId is null ? new Mission() :
                _store.Load(_projectId).Single(m => m.MissionID == _existingId);
            mission.MissionName = NameInput.Text;
            mission.Description = DescriptionInput.Text;
            mission.Theme = ThemeInput.Text;
            mission.Narrative = NarrativeInput.Text;
            if (_existingId is null) _store.Create(_projectId, mission);
            else _store.Update(_projectId, mission);
            SavedMissionId = mission.MissionID;
            DialogResult = true;
        }
        catch (Exception ex) { ErrorText.Text = "Could not save mission: " + ex.Message; }
    }
}
