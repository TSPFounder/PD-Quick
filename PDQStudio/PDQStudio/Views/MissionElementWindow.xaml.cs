using System.Windows;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Views;
public partial class MissionElementWindow : Window
{
    private readonly MissionsStore _store;
    private readonly string _projectId;
    private readonly Mission _mission;
    public MissionElement? SavedElement { get; private set; }

    public MissionElementWindow(MissionsStore store, string projectId, Mission mission)
    {
        InitializeComponent();
        _store = store;
        _projectId = projectId;
        _mission = mission;
        MissionLabel.Text = "Mission: " + mission.MissionName;
        TypeInput.ItemsSource = Enum.GetValues<MissionElement.ElementTypeEnum>();
        TypeInput.SelectedItem = MissionElement.ElementTypeEnum.Other;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (TypeInput.SelectedItem is not MissionElement.ElementTypeEnum type)
                throw new ArgumentException("Choose an element type.");
            var element = new MissionElement {
                Name = NameInput.Text, Description = DescriptionInput.Text, MyType = type
            };
            _store.AddElement(_projectId, _mission, element);
            SavedElement = element;
            DialogResult = true;
        }
        catch (Exception ex) { ErrorText.Text = "Could not add mission element: " + ex.Message; }
    }
}
