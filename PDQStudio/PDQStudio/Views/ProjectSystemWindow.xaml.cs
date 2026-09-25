using System.Windows;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Views;
public partial class ProjectSystemWindow : Window
{
    private readonly SystemsLibraryStore _store;
    private readonly string _projectId;
    private readonly bool _existing;
    public string? SavedSystemId { get; private set; }
    public ProjectSystemWindow(SystemsLibraryStore store, string projectId, bool existing)
    {
        InitializeComponent();
        _store = store; _projectId = projectId; _existing = existing;
        Title = Heading.Text = existing ? "Add System from DB" : "New System";
        SaveButton.Content = existing ? "Add to Project" : "Save";
        NewForm.Visibility = existing ? Visibility.Collapsed : Visibility.Visible;
        ExistingForm.Visibility = existing ? Visibility.Visible : Visibility.Collapsed;
        TypeInput.ItemsSource = Enum.GetValues<SE_System.SystemTypeEnum>();
        TypeInput.SelectedItem = SE_System.SystemTypeEnum.Other;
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
            if (_existing)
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
}