using System.Windows;
using System.Windows.Controls;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Views;

public partial class SystemSubsystemWindow : Window
{
    private sealed record SystemTypeChoice(string Label, SE_System.SystemTypeEnum Type);

    private static readonly SystemTypeChoice[] Choices =
    {
        new("SoI", SE_System.SystemTypeEnum.SoI),
        new("Subsystem", SE_System.SystemTypeEnum.Subsystem),
        new("Configuration", SE_System.SystemTypeEnum.ConfigurationItem)
    };

    private readonly SystemsLibraryStore _store;
    private readonly string _projectId;
    private readonly string _parentSystemId;
    private readonly bool _existing;
    private short _selectedWbsLevel;
    public string? SavedSubsystemId { get; private set; }

    public SystemSubsystemWindow(SystemsLibraryStore store, string projectId, string parentSystemId, bool existing)
    {
        InitializeComponent();
        _store = store;
        _projectId = projectId;
        _parentSystemId = parentSystemId;
        _existing = existing;
        Title = Heading.Text = existing ? "Add Existing Subsystem" : "Add New Subsystem";
        NewForm.Visibility = existing ? Visibility.Collapsed : Visibility.Visible;
        ExistingForm.Visibility = existing ? Visibility.Visible : Visibility.Collapsed;
        TypeInput.ItemsSource = Choices;
        TypeInput.SelectedIndex = 0;
    }

    private SystemTypeChoice SelectedType => (SystemTypeChoice)TypeInput.SelectedItem;

    private void TypeInput_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_existing && IsInitialized && TypeInput.SelectedItem is SystemTypeChoice) RefreshAvailable();
    }

    private void RefreshAvailable()
    {
        try
        {
            var available = _store.LoadAvailableSubsystems(_parentSystemId, SelectedType.Type);
            AvailableSubsystems.ItemsSource = available;
            EmptyText.Visibility = available.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            ErrorText.Text = "";
        }
        catch (Exception ex)
        {
            ErrorText.Text = "Could not load available subsystems: " + ex.Message;
        }
    }

    private void GetFromWbs_Click(object sender, RoutedEventArgs e)
    {
        var popup = new WbsElementPickerWindow(new WbsElementStore(_store.DatabasePath), _projectId) { Owner = this };
        if (popup.ShowDialog() != true || popup.SelectedElement is not { } element) return;
        _selectedWbsLevel = checked((short)element.Level);
        NameInput.Text = element.Name;
        DescriptionInput.Text = element.Description;
        var systemType = element.ElementType switch
        {
            MissionElement.ElementTypeEnum.SoI => SE_System.SystemTypeEnum.SoI,
            MissionElement.ElementTypeEnum.Subsystem => SE_System.SystemTypeEnum.Subsystem,
            MissionElement.ElementTypeEnum.ConfigurationItem => SE_System.SystemTypeEnum.ConfigurationItem,
            _ => (SE_System.SystemTypeEnum?)null
        };
        if (systemType.HasValue) TypeInput.SelectedItem = Choices.First(choice => choice.Type == systemType.Value);
        ErrorText.Text = "";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_existing)
            {
                if (AvailableSubsystems.SelectedItem is not SE_System selected)
                    throw new ArgumentException("Select an available subsystem.");
                _store.AddSubsystem(_projectId, _parentSystemId, selected.ID!);
                SavedSubsystemId = selected.ID;
            }
            else
            {
                var subsystem = new SE_System
                {
                    Name = NameInput.Text,
                    Description = DescriptionInput.Text,
                    WBS_Level = _selectedWbsLevel,
                    SystemType = SelectedType.Type
                };
                _store.SaveNewSubsystem(_projectId, _parentSystemId, subsystem);
                SavedSubsystemId = subsystem.ID;
            }
            DialogResult = true;
        }
        catch (Exception ex)
        {
            ErrorText.Text = "Could not save subsystem: " + ex.Message;
        }
    }
}
