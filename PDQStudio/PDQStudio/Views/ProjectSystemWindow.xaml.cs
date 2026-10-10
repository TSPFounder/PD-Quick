using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Views;
public partial class ProjectSystemWindow : Window
{
    private readonly SystemsLibraryStore _store;
    private readonly string _projectId;
    private readonly bool _existing;
    private readonly string? _editSystemId;
    private readonly List<CadPropertyFields> _propertyFields = [];
    private SE_System? _editingSystem;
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
                _editingSystem = system;
                NameInput.Text = system.Name;
                DescriptionInput.Text = system.Description;
                TypeInput.SelectedItem = system.SystemType;
                SharedNotice.Visibility = Visibility.Visible;
                BuildPropertyFields(system);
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
                foreach (var field in _propertyFields) field.Apply();
                var system = _editingSystem ?? throw new InvalidOperationException("The selected system is no longer available.");
                system.Name = NameInput.Text;
                system.Description = DescriptionInput.Text;
                system.SystemType = (SE_System.SystemTypeEnum)TypeInput.SelectedItem;
                _store.Update(_projectId, system);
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

    private void BuildPropertyFields(SE_System system)
    {
        PropertyFieldsPanel.Children.Clear();
        _propertyFields.Clear();
        var omitted = new HashSet<string>(StringComparer.Ordinal) { nameof(SE_System.Name), nameof(SE_System.Description), nameof(SE_System.SystemType), nameof(SE_System.Subsystems) };
        var ancestors = new HashSet<object>(ReferenceEqualityComparer.Instance) { system };
        foreach (var property in CadPropertyEditing.Properties(typeof(SE_System)).Where(property => !omitted.Contains(property.Name) && !property.Name.StartsWith("Current", StringComparison.OrdinalIgnoreCase)))
        {
            var setter = property.GetSetMethod(true);
            var field = new CadPropertyFields(property.Name, property.PropertyType, () => property.GetValue(system),
                setter is null ? null : value => property.SetValue(system, value), ancestors, showFusionActions: false,
                addNewItem: SystemsLibraryStore.ListItemTypes.ContainsKey(property.Name)
                    ? type => AddNewListItem(system, property.Name, type) : null,
                addExistingItem: SystemsLibraryStore.ListItemTypes.ContainsKey(property.Name)
                    ? type => AddExistingListItem(system, property.Name) : null);
            _propertyFields.Add(field);
            PropertyFieldsPanel.Children.Add(field.View is Border ? field.View : new Border
            {
                BorderBrush = new SolidColorBrush(Color.FromRgb(75, 88, 105)), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4), Padding = new Thickness(12), Margin = new Thickness(0, 8, 0, 4), Child = field.View
            });
        }
        PropertyFieldsPanel.Visibility = Visibility.Visible;
    }

    private object? AddNewListItem(SE_System system, string propertyName, Type type)
    {
        var popup = new SystemListItemWindow(type, item =>
        {
            foreach (var field in _propertyFields) field.Apply();
            system.Name = NameInput.Text;
            system.Description = DescriptionInput.Text;
            system.SystemType = (SE_System.SystemTypeEnum)TypeInput.SelectedItem;
            _store.SaveNewListItem(_projectId, system, propertyName, item);
            SavedSystemId = system.ID;
        }) { Owner = this };
        return popup.ShowDialog() == true ? popup.SavedItem : null;
    }

    private void AddNewSubsystem_Click(object sender, RoutedEventArgs e) => ShowSubsystemPopup(false);

    private object? AddExistingListItem(SE_System system, string propertyName)
    {
        foreach (var field in _propertyFields) field.Apply();
        var available = _store.LoadListItems(propertyName)
            .Where(item => !_store.ContainsListItem(system, propertyName, item.Model)).ToList();
        var popup = new ExistingSystemPropertyWindow(propertyName, available, id =>
        {
            system.Name = NameInput.Text;
            system.Description = DescriptionInput.Text;
            system.SystemType = (SE_System.SystemTypeEnum)TypeInput.SelectedItem;
            var item = _store.AddExistingListItem(_projectId, system, propertyName, id);
            SavedSystemId = system.ID;
            return item;
        }) { Owner = this };
        return popup.ShowDialog() == true ? popup.SavedItem : null;
    }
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
            if (_editingSystem is not null)
            {
                foreach (var existing in _editingSystem.Subsystems.ToList()) _editingSystem.RemoveSubsystem(existing);
                foreach (var subsystem in subsystems) _editingSystem.AddSubsystem(subsystem);
            }
            NoSubsystemsText.Visibility = subsystems.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (Exception ex)
        {
            ErrorText.Text = "Could not load subsystems: " + ex.Message;
        }
    }
}
