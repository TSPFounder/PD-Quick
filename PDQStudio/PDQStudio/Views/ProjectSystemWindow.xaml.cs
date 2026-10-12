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
    private readonly Action<SE_System>? _saveNew;
    public string? SavedSystemId { get; private set; }
    public ProjectSystemWindow(SystemsLibraryStore store, string projectId, bool existing, string? editSystemId = null, Action<SE_System>? saveNew = null)
    {
        InitializeComponent();
        _saveNew = saveNew;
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
                ParentSystemSection.Visibility = Visibility.Visible;
                RefreshParentSystem();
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
                if (_saveNew is null) _store.SaveNew(system, _projectId); else _saveNew(system);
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
        var omitted = new HashSet<string>(StringComparer.Ordinal) { nameof(SE_System.Name), nameof(SE_System.Description), nameof(SE_System.SystemType), nameof(SE_System.Subsystems), nameof(SE_System.MyWBS), nameof(SE_System.Subassemblies), nameof(SE_System.ParentSystem) };
        var ancestors = new HashSet<object>(ReferenceEqualityComparer.Instance) { system };
        foreach (var property in CadPropertyEditing.Properties(typeof(SE_System)).Where(property => !omitted.Contains(property.Name) && !property.Name.StartsWith("Current", StringComparison.OrdinalIgnoreCase)))
        {
            var setter = property.GetSetMethod(true);
            var field = new CadPropertyFields(property.Name, property.PropertyType, () => property.GetValue(system),
                setter is null ? null : value => property.SetValue(system, value), ancestors, selectExisting: property.Name == "MyAssembly" ? type => AddExistingProjectItem(system, property.Name) : null, showFusionActions: false,
                addNewItem: SystemsLibraryStore.ListItemTypes.ContainsKey(property.Name)
                    ? type => AddNewListItem(system, property.Name, type) : null,
                addExistingItem: SystemsLibraryStore.IsProjectSelection(property.Name) ? type => AddExistingProjectItem(system, property.Name) : SystemsLibraryStore.ListItemTypes.ContainsKey(property.Name)
                    ? type => AddExistingListItem(system, property.Name) : null, existingItemLabel: SystemsLibraryStore.IsProjectSelection(property.Name) ? "Add Existing" : "Add Existing Item");
            _propertyFields.Add(field);
            PropertyFieldsPanel.Children.Add(field.View is Border ? field.View : new Border
            {
                BorderBrush = new SolidColorBrush(Color.FromRgb(75, 88, 105)), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4), Padding = new Thickness(12), Margin = new Thickness(0, 8, 0, 4), Child = field.View
            });
        }
        PropertyFieldsPanel.Visibility = Visibility.Visible;
    }

    private object? AddExistingProjectItem(SE_System system, string propertyName)
    {
        foreach (var field in _propertyFields) field.Apply();
        var available = _store.LoadProjectPropertyItems(_projectId, propertyName);
        var popup = new ExistingSystemPropertyWindow(propertyName, available, id =>
        {
            system.Name = NameInput.Text;
            system.Description = DescriptionInput.Text;
            system.SystemType = (SE_System.SystemTypeEnum)TypeInput.SelectedItem;
            var item = _store.AddExistingProjectProperty(_projectId, system, propertyName, id);
            SavedSystemId = system.ID;
            return item;
        }) { Owner = this };
        return popup.ShowDialog() == true ? popup.SavedItem : null;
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

    private void RefreshParentSystem()
    {
        if (_editSystemId is null) return;
        var parents = _store.LoadParentSystems(_editSystemId);
        ParentSystemsList.ItemsSource = parents;
        if (parents.Count > 0) ParentSystemsList.SelectedIndex = 0;
        NoParentText.Visibility = parents.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EditParentButton.IsEnabled = RemoveParentButton.IsEnabled = parents.Count > 0;
        if (_editingSystem is not null) _editingSystem.ParentSystem = parents.FirstOrDefault();
    }

    private void PrepareParentChange()
    {
        foreach (var field in _propertyFields) field.Apply();
        _editingSystem!.Name = NameInput.Text;
        _editingSystem.Description = DescriptionInput.Text;
        _editingSystem.SystemType = (SE_System.SystemTypeEnum)TypeInput.SelectedItem;
    }

    private void AddNewParent_Click(object sender, RoutedEventArgs e)
    {
        if (_editingSystem is null) return;
        try
        {
            var popup = new ProjectSystemWindow(_store, _projectId, false, saveNew: parent =>
            {
                PrepareParentChange();
                _store.SaveNewParentSystem(_projectId, _editingSystem, parent);
            }) { Owner = this, Title = "Add New Parent System" };
            popup.Heading.Text = "Add New Parent System";
            if (popup.ShowDialog() == true) { SavedSystemId = _editSystemId; RefreshParentSystem(); ErrorText.Text = ""; }
        }
        catch (Exception ex) { ErrorText.Text = "Could not add parent: " + ex.Message; }
    }

    private void AddExistingParent_Click(object sender, RoutedEventArgs e)
    {
        if (_editingSystem is null) return;
        try
        {
            var choices = _store.LoadAvailableParents(_projectId, _editSystemId!)
                .Select(system => new SystemPropertyItem(system.ID!, system.Name + " (" + system.SystemType + ")", system.ID!, system)).ToList();
            var popup = new ExistingSystemPropertyWindow("Parent Systems", choices, id =>
            {
                PrepareParentChange();
                _store.SetParentSystem(_projectId, _editingSystem, id);
                return _editingSystem.ParentSystem!;
            }) { Owner = this };
            if (popup.ShowDialog() == true) { SavedSystemId = _editSystemId; RefreshParentSystem(); ErrorText.Text = ""; }
        }
        catch (Exception ex) { ErrorText.Text = "Could not add parent: " + ex.Message; }
    }

    private void EditParent_Click(object sender, RoutedEventArgs e)
    {
        if (ParentSystemsList.SelectedItem is not SE_System parent) return;
        var popup = new ProjectSystemWindow(_store, _projectId, false, parent.ID) { Owner = this };
        if (popup.ShowDialog() == true) { SavedSystemId = _editSystemId; RefreshParentSystem(); RefreshSubsystems(); }
    }

    private void RemoveParent_Click(object sender, RoutedEventArgs e)
    {
        if (_editingSystem is null || ParentSystemsList.SelectedItem is not SE_System parent) return;
        if (MessageBox.Show(this, "Remove the parent relationship to " + parent.Name + "? The system objects will be kept."
            + (_store.LoadParentSystems(_editSystemId!).Count > 1 ? " All existing parent links will be cleared." : ""),
            "Remove Parent System", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try { PrepareParentChange(); _store.SetParentSystem(_projectId, _editingSystem, null); SavedSystemId = _editSystemId; RefreshParentSystem(); ErrorText.Text = ""; }
        catch (Exception ex) { ErrorText.Text = "Could not remove parent: " + ex.Message; }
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
