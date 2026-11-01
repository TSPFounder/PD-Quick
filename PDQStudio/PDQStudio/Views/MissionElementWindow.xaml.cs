using System.Windows;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Views;
public partial class MissionElementWindow : Window
{
    private readonly MissionsStore _store;
    private readonly string _projectId;
    private readonly Mission _mission;
    private Dictionary<string, string> _newDetails = new();
    private IReadOnlyList<StakeholderRoleProperty> _newStakeholderRoles = [];
    private IReadOnlyList<StakeholderNeedsStatementProperty> _newStakeholderNeeds = [];
    private readonly Dictionary<string, Dictionary<string, string>> _systemDraftDetails = new();
    private MissionElement.ElementTypeEnum? _newDetailsType;
    public MissionElement? SavedElement { get; private set; }

    public MissionElementWindow(MissionsStore store, string projectId, Mission mission)
    {
        InitializeComponent();
        _store = store;
        _projectId = projectId;
        _mission = mission;
        MissionLabel.Text = "Mission: " + mission.MissionName;
        TypeInput.ItemsSource = Enum.GetValues<MissionElement.ElementTypeEnum>().Where(x => x != MissionElement.ElementTypeEnum.Component).ToArray();
        TypeInput.SelectedItem = MissionElement.ElementTypeEnum.Other;
        ExistingTypeInput.ItemsSource = Enum.GetValues<MissionElement.ElementTypeEnum>().Where(x => x != MissionElement.ElementTypeEnum.Component).ToArray();
        ExistingTypeInput.SelectedItem = MissionElement.ElementTypeEnum.Other;
    }

    private void NewTypeChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (TypeInput.SelectedItem is not MissionElement.ElementTypeEnum type) return;
        if (_newDetailsType.HasValue && _newDetailsType != type)
        {
            _newDetails.Clear(); _newStakeholderRoles = []; _newStakeholderNeeds = [];
        }
        _newDetailsType = type;
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ElementTabs.SelectedIndex == 0)
            {
                if (TypeInput.SelectedItem is not MissionElement.ElementTypeEnum type)
                    throw new ArgumentException("Choose an element type.");
                var popup = new MissionElementDetailsWindow(type, NameInput.Text, DescriptionInput.Text, _newDetails,
                    type == MissionElement.ElementTypeEnum.UseCase ? _store.LoadActorChoices(_projectId) : null,
                    type == MissionElement.ElementTypeEnum.Stakeholder ? new StakeholderPropertyStore(_store.DatabasePath) : null,
                    type == MissionElement.ElementTypeEnum.Stakeholder ? _projectId : null)
                    { Owner = this };
                if (popup.ShowDialog() != true) return;
                NameInput.Text = popup.ElementName;
                DescriptionInput.Text = popup.ElementDescription;
                _newDetails = popup.Details;
                _newStakeholderRoles = popup.StakeholderRoles;
                _newStakeholderNeeds = popup.StakeholderNeeds;
                return;
            }

            if (ExistingElements.SelectedItem is not MissionElementChoice selected)
                throw new ArgumentException("Select an existing element or system.");
            var details = selected.IsSystem
                ? new Dictionary<string, string>()
                : new Dictionary<string, string>(_store.LoadElementDetails(_projectId, selected.Id));
            var editor = new MissionElementDetailsWindow(selected.Type, selected.Name, selected.Description, details,
                selected.Type == MissionElement.ElementTypeEnum.UseCase ? _store.LoadActorChoices(_projectId) : null,
                selected.Type == MissionElement.ElementTypeEnum.Stakeholder ? new StakeholderPropertyStore(_store.DatabasePath) : null,
                selected.Type == MissionElement.ElementTypeEnum.Stakeholder ? _projectId : null,
                selected.Type == MissionElement.ElementTypeEnum.Stakeholder ? selected.Id : null)
                { Owner = this };
            if (editor.ShowDialog() != true) return;
            if (selected.IsSystem)
            {
                var systemType = selected.Type switch
                {
                    MissionElement.ElementTypeEnum.SoI => SE_System.SystemTypeEnum.SoI,
                    MissionElement.ElementTypeEnum.SoS => SE_System.SystemTypeEnum.SoS,
                    MissionElement.ElementTypeEnum.FoS => SE_System.SystemTypeEnum.FoS,
                    MissionElement.ElementTypeEnum.Subsystem => SE_System.SystemTypeEnum.Subsystem,
                    MissionElement.ElementTypeEnum.ConfigurationItem => SE_System.SystemTypeEnum.ConfigurationItem,
                    _ => throw new InvalidOperationException("This item is not a system.")
                };
                new SystemsLibraryStore(_store.DatabasePath).Update(
                    _projectId, selected.Id, editor.ElementName, editor.ElementDescription, systemType);
                _systemDraftDetails[selected.Id] = editor.Details;
            }
            else _store.UpdateElement(_projectId, selected.Id, editor.ElementName, editor.ElementDescription, editor.Details);
            ExistingTypeChanged(ExistingTypeInput, new System.Windows.Controls.SelectionChangedEventArgs(
                System.Windows.Controls.Primitives.Selector.SelectionChangedEvent, Array.Empty<object>(), Array.Empty<object>()));
            ExistingElements.SelectedItem = (ExistingElements.ItemsSource as IEnumerable<MissionElementChoice>)?
                .FirstOrDefault(x => x.Id == selected.Id);
        }
        catch (Exception ex) { ErrorText.Text = "Could not edit mission element: " + ex.Message; }
    }

    private void ExistingTypeChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_store is null || ExistingTypeInput.SelectedItem is not MissionElement.ElementTypeEnum type) return;
        try
        {
            var rows = _store.LoadExistingChoices(_projectId, type);
            ExistingElements.ItemsSource = rows;
            ExistingElements.SelectedIndex = rows.Count > 0 ? 0 : -1;
            ExistingStatus.Text = rows.Count == 0 ? "No project mission elements or systems of this type." : $"{rows.Count} elements. Save links the selected element to this mission.";
            ErrorText.Text = "";
        }
        catch (Exception ex) { ErrorText.Text = "Could not load elements: " + ex.Message; }
    }
    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ElementTabs.SelectedIndex == 1)
            {
                if (ExistingElements.SelectedItem is not MissionElementChoice selected)
                    throw new ArgumentException("Select an existing element.");
                SavedElement = selected.IsSystem
                    ? _store.AddExistingSystemElement(_projectId, _mission, selected.Id, selected.Type,
                        _systemDraftDetails.TryGetValue(selected.Id, out var details) ? details : null)
                    : _store.AddExistingElement(_projectId, _mission, selected.Id);
                DialogResult = true;
                return;
            }
            if (TypeInput.SelectedItem is not MissionElement.ElementTypeEnum type)
                throw new ArgumentException("Choose an element type.");
            var element = new MissionElement {
                Name = NameInput.Text, Description = DescriptionInput.Text, MyType = type
            };
            _store.AddElement(_projectId, _mission, element, _newDetails);
            if (type == MissionElement.ElementTypeEnum.Stakeholder)
                new StakeholderPropertyStore(_store.DatabasePath).SaveCollections(
                    _projectId, element.MissionElementID!, _newStakeholderRoles, _newStakeholderNeeds);
            SavedElement = element;
            DialogResult = true;
        }
        catch (Exception ex) { ErrorText.Text = "Could not add mission element: " + ex.Message; }
    }
}
