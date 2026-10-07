using System.Windows;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Views;
public partial class ProjectSystemWindow : Window
{
    private readonly SystemsLibraryStore _store;
    private readonly string _projectId;
    private readonly bool _existing;
    private readonly string? _editSystemId;
    public string? SavedSystemId { get; private set; }
    public ProjectSystemWindow(SystemsLibraryStore store, string projectId, bool existing, string? editSystemId = null)
    {
        InitializeComponent();
        _store = store; _projectId = projectId; _existing = existing; _editSystemId = editSystemId;
        Title = Heading.Text = editSystemId is not null ? "Edit System" : existing ? "Add System from DB" : "New System";
        SaveButton.Content = existing ? "Add to Project" : "Save";
        NewForm.Visibility = existing ? Visibility.Collapsed : Visibility.Visible;
        ExistingForm.Visibility = existing ? Visibility.Visible : Visibility.Collapsed;
        TypeInput.ItemsSource = Enum.GetValues<SE_System.SystemTypeEnum>();
        TypeInput.SelectedItem = SE_System.SystemTypeEnum.Other;
        if (editSystemId is not null)
        {
            try
            {
                var system = store.Load(projectId).Single(s => s.ID == editSystemId);
                NameInput.Text = system.Name;
                DescriptionInput.Text = system.Description;
                TypeInput.SelectedItem = system.SystemType;
                SharedNotice.Visibility = Visibility.Visible;
                SubsystemSection.Visibility = Visibility.Visible;
                RefreshSubsystems();
            }
            catch (Exception ex) { ErrorText.Text = "Could not load system: " + ex.Message; SaveButton.IsEnabled = false; }
        }
        if (existing)
        {
            try
            {
                var linked = store.Load(projectId).Select(s => s.ID).ToHashSet();
                var available = store.Load().Where(s => !linked.Contains(s.ID)).ToList();
                ExistingSystems.ItemsSource = available;
                EmptyText.Visibility = available.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            catch (Exception ex) { ErrorText.Text = "Could not load systems: " + ex.Message; SaveButton.IsEnabled = false; }
        }
    }
    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_editSystemId is not null)
            {
                _store.Update(_projectId, _editSystemId, NameInput.Text, DescriptionInput.Text,
                    (SE_System.SystemTypeEnum)TypeInput.SelectedItem);
                SavedSystemId = _editSystemId;
            }
            else if (_existing)
            {
                if (ExistingSystems.SelectedItem is not SE_System system)
                    throw new ArgumentException("Select a system to add.");
                _store.AddToProject(_projectId, system.ID);
                SavedSystemId = system.ID;
            }
            else
            {
                var system = new SE_System
                {
                    Name = NameInput.Text, Description = DescriptionInput.Text,
                    SystemType = (SE_System.SystemTypeEnum)TypeInput.SelectedItem
                };
                _store.SaveNew(system, _projectId);
                SavedSystemId = system.ID;
            }
            DialogResult = true;
        }
        catch (Exception ex) { ErrorText.Text = "Could not save system: " + ex.Message; }
    }

    private void AddNewSubsystem_Click(object sender, RoutedEventArgs e) => ShowSubsystemPopup(false);
    private void AddExistingSubsystem_Click(object sender, RoutedEventArgs e) => ShowSubsystemPopup(true);

    private void ShowSubsystemPopup(bool existing)
    {
        if (_editSystemId is null) return;
        var popup = new SystemSubsystemWindow(_store, _projectId, _editSystemId, existing) { Owner = this };
        if (popup.ShowDialog() != true) return;
        RefreshSubsystems();
        ErrorText.Text = "";
    }

    private void RefreshSubsystems()
    {
        if (_editSystemId is null) return;
        try
        {
            var subsystems = _store.LoadSubsystems(_editSystemId);
            SubsystemsList.ItemsSource = subsystems;
            NoSubsystemsText.Visibility = subsystems.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (Exception ex)
        {
            ErrorText.Text = "Could not load subsystems: " + ex.Message;
        }
    }
}
