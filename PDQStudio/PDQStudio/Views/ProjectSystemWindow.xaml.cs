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
    private bool _saving;
    private readonly Action<SE_System>? _saveNew;
    public string? SavedSystemId { get; private set; }
    private void OpenObjectLinkedWork_Click(object sender, RoutedEventArgs e) => LinkedWorkLauncher.Show(this, _projectId, "System", _editSystemId, NameInput.Text);
    public ProjectSystemWindow(SystemsLibraryStore store, string projectId, bool existing, string? editSystemId = null, Action<SE_System>? saveNew = null)
    {
        InitializeComponent();
        Closing+=(_,e)=>{if(_saving)e.Cancel=true;};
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
                var system = store.LoadProjectSystem(projectId, editSystemId);
                _editingSystem = system;
                NameInput.Text = system.Name;
                DescriptionInput.Text = system.Description;
                TypeInput.SelectedItem = system.SystemType;
                SharedNotice.Visibility = Visibility.Visible;
                BuildPropertyFields(system);
                SubsystemSection.Visibility = Visibility.Visible;
                RefreshSubsystems();
                ComponentSection.Visibility = Visibility.Visible;
                RefreshComponents();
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
    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if(_saving)return;
        async Task Persist(Action action)
        {
            _saving=true;NewForm.IsEnabled=false;ExistingForm.IsEnabled=false;SaveButton.IsEnabled=false;CancelButton.IsEnabled=false;
            ErrorText.Text="Saving system…";
            await Task.Run(action);
        }
        try
        {
            if (_editSystemId is not null)
            {
                foreach (var field in _propertyFields) field.Apply();
                var system = _editingSystem ?? throw new InvalidOperationException("The selected system is no longer available.");
                system.Name = NameInput.Text;
                system.Description = DescriptionInput.Text;
                system.SystemType = (SE_System.SystemTypeEnum)TypeInput.SelectedItem;
                var parent=_store.LoadParentSystems(system.ID!).FirstOrDefault();
                if(parent is not null && (SystemWbsLevel.GetLevel(system)<2 || parent.WBS_Level!=SystemWbsLevel.GetLevel(system)-1))
                {
                    if(!EnsureParentWbsLevels(parent))return;
                    await Persist(()=>_store.SetParentSystem(_projectId,system,parent.ID));
                }
                else await Persist(()=>_store.Update(_projectId, system));
                SavedSystemId = _editSystemId;
            }
            else if (_existing)
            {
                if (ExistingSystems.SelectedItem is not SE_System system)
                    throw new ArgumentException("Select a system to add.");
                await Persist(()=>_store.AddToProject(_projectId, system.ID!));
                SavedSystemId = system.ID;
            }
            else
            {
                var system = new SE_System
                {
                    Name = NameInput.Text, Description = DescriptionInput.Text,
                    SystemType = (SE_System.SystemTypeEnum)TypeInput.SelectedItem
                };
                if (_saveNew is null) await Persist(()=>_store.SaveNew(system, _projectId)); else _saveNew(system);
                SavedSystemId = system.ID;
            }
            _saving=false;DialogResult = true;
        }
        catch (Exception ex) { ErrorText.Text = "Could not save system: " + ex.Message; }
        finally { _saving=false;NewForm.IsEnabled=true;ExistingForm.IsEnabled=true;SaveButton.IsEnabled=true;CancelButton.IsEnabled=true; }
    }

    private void BuildPropertyFields(SE_System system)
    {
        PropertyFieldsPanel.Children.Clear();
        _propertyFields.Clear();
        var omitted = new HashSet<string>(StringComparer.Ordinal) { nameof(SE_System.Name), nameof(SE_System.Description), nameof(SE_System.SystemType), nameof(SE_System.Subsystems), nameof(SE_System.MyWBS), nameof(SE_System.Subassemblies), nameof(SE_System.ParentSystem), nameof(SE_System.Components) };
        var ancestors = new HashSet<object>(ReferenceEqualityComparer.Instance) { system };
        foreach (var property in CadPropertyEditing.Properties(typeof(SE_System)).Where(property => !omitted.Contains(property.Name) && !property.Name.StartsWith("Current", StringComparison.OrdinalIgnoreCase)))
        {
            if (property.Name is "Analyses" or "Designs" or "InterfacingComponents")
            {
                PropertyFieldsPanel.Children.Add(SystemCollectionWindow.Group(_store, _projectId, system, property.Name));
                continue;
            }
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

    private bool EnsureParentWbsLevels(SE_System parent)
    {
        var level=SystemWbsLevel.GetLevel(_editingSystem!);
        if(level<2)
        {
            var popup=new ParentWbsLevelWindow(_editingSystem!.Name ?? "Selected system",parent.Name ?? "Parent system") { Owner=this };
            if(popup.ShowDialog()!=true)return false;
            level=popup.ChildLevel;
        }
        _editingSystem!.WBS_Level=checked((short)level);
        return true;
    }

    private void AddNewParent_Click(object sender, RoutedEventArgs e)
    {
        if (_editingSystem is null) return;
        try
        {
            var popup = new ProjectSystemWindow(_store, _projectId, false, saveNew: parent =>
            {
                PrepareParentChange();
                if(!EnsureParentWbsLevels(parent))throw new OperationCanceledException("Parent addition was cancelled; no relationship was saved.");
                _store.SaveNewParentSystem(_projectId, _editingSystem, parent);
            }) { Owner = this, Title = "Add New Parent System" };
            popup.Heading.Text = "Add New Parent System";
            if (popup.ShowDialog() == true) { SavedSystemId = _editSystemId; RefreshParentSystem(); BuildPropertyFields(_editingSystem!); ErrorText.Text = ""; }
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
                var selectedParent=(SE_System)choices.Single(choice=>choice.Id==id).Model;
                if(!EnsureParentWbsLevels(selectedParent))throw new OperationCanceledException("Parent addition was cancelled; no relationship was saved.");
                _store.SetParentSystem(_projectId, _editingSystem, id);
                return _editingSystem.ParentSystem!;
            }) { Owner = this };
            if (popup.ShowDialog() == true) { SavedSystemId = _editSystemId; RefreshParentSystem(); BuildPropertyFields(_editingSystem!); ErrorText.Text = ""; }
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
            "Remove Parent System", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        try { PrepareParentChange(); _store.SetParentSystem(_projectId, _editingSystem, null); SavedSystemId = _editSystemId; RefreshParentSystem(); BuildPropertyFields(_editingSystem!); ErrorText.Text = ""; }
        catch (Exception ex) { ErrorText.Text = "Could not remove parent: " + ex.Message; }
    }
    private void RefreshComponents()
    {
        if (_editSystemId is null) return;
        var selected = (ComponentsList.SelectedItem as SystemComponentItem)?.Id;
        var items = _store.LoadComponents(_projectId, _editSystemId);
        ComponentsList.ItemsSource = items;
        ComponentsList.SelectedItem = items.FirstOrDefault(c => c.Id == selected);
        NoComponentsText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (_editingSystem is not null)
        {
            _editingSystem.Components.Clear();
            foreach (var item in items) _editingSystem.Components.Add(new SE_Component { ID = item.Id, Name = item.Name, Description = item.Description, MyCAD_Model = null! });
        }
    }

    public void SelectComponent(string id)
    {
        if (ComponentsList.ItemsSource is not IEnumerable<SystemComponentItem> items) return;
        var selected = items.FirstOrDefault(item => item.Id == id);
        if (selected is null) return;
        ComponentsList.SelectedItem = selected;
        Loaded += (_, _) => { ComponentsList.BringIntoView(); ComponentsList.ScrollIntoView(selected); };
    }

    private void ComponentSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (EditComponentButton is null || RemoveComponentButton is null) return;
        EditComponentButton.IsEnabled = RemoveComponentButton.IsEnabled = ComponentsList.SelectedItem is SystemComponentItem;
    }

    private void AddComponent_Click(object sender, RoutedEventArgs e) => ShowComponentEditor(null);

    private void EditComponent_Click(object sender, RoutedEventArgs e)
    {
        if (ComponentsList.SelectedItem is SystemComponentItem item) ShowComponentEditor(item.Id);
    }

    private void ShowComponentEditor(string? componentId)
    {
        if (_editingSystem is null) return;
        try
        {
            var model = componentId is null ? null : _store.LoadComponent(_projectId, componentId);
            var popup = new SystemComponentWindow(model, component =>
            {
                PrepareParentChange();
                _store.SaveComponent(_projectId, _editingSystem, component, isNew: componentId is null);
                SavedSystemId = _editSystemId;
            }, _projectId) { Owner = this };
            if (popup.ShowDialog() == true) { RefreshComponents(); ErrorText.Text = ""; }
        }
        catch (Exception ex) { ErrorText.Text = "Could not edit component: " + ex.Message; }
    }

    private void AddExistingComponent_Click(object sender, RoutedEventArgs e)
    {
        if (_editingSystem is null) return;
        try
        {
            var choices = _store.LoadComponents(_projectId, available: true)
                .Select(item => new SystemPropertyItem(item.Id, item.Name + " (" + item.TypeName + ")", "", item)).ToList();
            var popup = new ExistingSystemPropertyWindow("Components", choices, id =>
            {
                var item = _store.LoadComponent(_projectId, id);
                PrepareParentChange();
                _store.SaveComponent(_projectId, _editingSystem, item);
                SavedSystemId = _editSystemId;
                return item;
            }) { Owner = this };
            if (popup.ShowDialog() == true) { RefreshComponents(); ErrorText.Text = ""; }
        }
        catch (Exception ex) { ErrorText.Text = "Could not add component: " + ex.Message; }
    }

    private void RemoveComponent_Click(object sender, RoutedEventArgs e)
    {
        if (_editingSystem is null || ComponentsList.SelectedItem is not SystemComponentItem selected) return;
        if (MessageBox.Show(this, "Remove " + selected.Name + " from this system? The component will remain available through Add Existing.",
            "Remove Component", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        try
        {
            var item = _store.LoadComponent(_projectId, selected.Id);
            PrepareParentChange();
            _store.SaveComponent(_projectId, _editingSystem, item, detach: true);
            SavedSystemId = _editSystemId; RefreshComponents(); ErrorText.Text = "";
        }
        catch (Exception ex) { ErrorText.Text = "Could not remove component: " + ex.Message; }
    }

    private void SubsystemSelectionChanged(object sender,SelectionChangedEventArgs e)
    {
        if(RemoveSubsystemButton is not null)RemoveSubsystemButton.IsEnabled=SubsystemsList.SelectedItem is SE_System;
    }

    private async void RemoveSubsystem_Click(object sender,RoutedEventArgs e)
    {
        if(_saving || _editingSystem is null || SubsystemsList.SelectedItem is not SE_System selected)return;
        if(!RemovalConfirmation.Confirm(this,$"Remove '{selected.Name}' from '{_editingSystem.Name}'? The subsystem will remain in the project and Systems Library.","Remove Subsystem"))return;
        try
        {
            PrepareParentChange();
            _saving=true;NewForm.IsEnabled=false;SaveButton.IsEnabled=false;CancelButton.IsEnabled=false;
            ErrorText.Text="Removing subsystem…";
            await Task.Run(()=>_store.RemoveSubsystem(_projectId,_editingSystem,selected.ID!));
            SavedSystemId=_editSystemId;RefreshSubsystems();ErrorText.Text="";
        }
        catch(Exception ex) { RefreshSubsystems();ErrorText.Text="Could not remove subsystem: "+ex.Message; }
        finally { _saving=false;NewForm.IsEnabled=true;SaveButton.IsEnabled=true;CancelButton.IsEnabled=true; }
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
