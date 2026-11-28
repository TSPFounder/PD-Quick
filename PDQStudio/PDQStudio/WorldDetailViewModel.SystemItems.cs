using System.Windows;
using System.Windows.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PDQStudio.Services;
using PDQStudio.Views;
using SE_Library;

namespace PDQStudio.ViewModels;

public sealed partial class WorldDetailViewModel
{
    public sealed record SystemItemRow(string Id, string Name, string? Description, string TypeLabel, bool IsComponent);

    [ObservableProperty] private IReadOnlyList<SystemItemRow> _systemItems = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EditSelectedSystemItemCommand))]
    [NotifyCanExecuteChangedFor(nameof(RemoveSelectedSystemItemCommand))]
    private SystemItemRow? _selectedSystemItem;

    [ObservableProperty] private string _systemItemsStatus = "Select a system to see its subsystems and components.";

    partial void OnSelectedProjectSystemChanged(SE_System? value) => LoadSystemItems();

    private bool HasSystemItemParent() => SelectedProjectSystem?.ID is not null;
    private bool HasSelectedSystemItem() => HasSystemItemParent() && SelectedSystemItem is not null;

    [RelayCommand(CanExecute = nameof(HasSystemItemParent))]
    private void RefreshSystemItems() => LoadSystemItems(SelectedSystemItem);

    private void LoadSystemItems(SystemItemRow? selection = null)
    {
        SelectedSystemItem = null;
        SystemItems = [];
        if (SelectedProjectSystem is not { ID: { } parentId } parent)
        {
            SystemItemsStatus = "Select a system to see its subsystems and components.";
            return;
        }

        try
        {
            var subsystems = _projectSystemsStore.LoadSubsystems(parentId)
                .Select(item => new SystemItemRow(item.ID!, item.Name ?? "", item.Description,
                    item.SystemType == SE_System.SystemTypeEnum.Subsystem ? "Subsystem" : $"Subsystem · {item.SystemType}", false));
            var components = _projectSystemsStore.LoadComponents(World.WorldId.ToString(), parentId)
                .Select(item => new SystemItemRow(item.Id, item.Name, item.Description,
                    item.TypeName == nameof(SE_Component) ? "Component" : $"Component · {item.TypeName}", true));
            SystemItems = subsystems.Concat(components).OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
            SelectedSystemItem = SystemItems.FirstOrDefault(item => selection is not null && item.Id == selection.Id && item.IsComponent == selection.IsComponent);
            SystemItemsStatus = SystemItems.Count == 0
                ? $"No subsystems or components attached to {parent.Name}."
                : $"Items attached to {parent.Name}.";
        }
        catch (Exception ex) { SystemItemsStatus = "Could not load system items: " + ex.Message; }
    }

    [RelayCommand(CanExecute = nameof(HasSystemItemParent))]
    private void NewSystemItem() => ShowSystemItemPicker(existing: false);

    [RelayCommand(CanExecute = nameof(HasSystemItemParent))]
    private void AddSystemItemFromDb() => ShowSystemItemPicker(existing: true);

    private void ShowSystemItemPicker(bool existing)
    {
        if (SelectedProjectSystem is not { ID: { } parentId } parent) return;
        var title = existing ? "Add from DB" : "New Item";
        var chooser = new Window
        {
            Title = title, Width = 410, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
            Owner = Application.Current?.MainWindow, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        chooser.SetResourceReference(Window.BackgroundProperty, "DwmShellBrush");
        chooser.SetResourceReference(Window.ForegroundProperty, "DwmTextBrush");
        var panel = new StackPanel { Margin = new Thickness(20) };
        chooser.Content = panel;
        panel.Children.Add(new TextBlock { Text = $"Choose an item type for {parent.Name}.", TextWrapping = TextWrapping.Wrap });
        var buttons = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        panel.Children.Add(buttons);
        bool component = false;
        foreach (var label in new[] { "Subsystem", "Component", "Cancel" })
        {
            var button = new Button { Content = label, IsCancel = label == "Cancel", Margin = new Thickness(0, 0, 8, 0) };
            if (!button.IsCancel)
                button.Click += (_, _) => { component = label == "Component"; chooser.DialogResult = true; };
            buttons.Children.Add(button);
        }
        if (chooser.ShowDialog() != true) return;

        RunSystemItemAction(() =>
        {
            var projectId = World.WorldId.ToString();
            if (!component)
            {
                var popup = new SystemSubsystemWindow(_projectSystemsStore, projectId, parentId, existing) { Owner = Application.Current?.MainWindow };
                if (popup.ShowDialog() == true && popup.SavedSubsystemId is { } id)
                    RefreshAfterSystemItemChange(id);
            }
            else if (existing)
            {
                var choices = _projectSystemsStore.LoadComponents(projectId, available: true)
                    .Select(item => new SystemPropertyItem(item.Id, $"{item.Name} ({item.TypeName})", "", item)).ToArray();
                var picker = new ExistingSystemPropertyWindow("Components", choices, id =>
                {
                    var item = _projectSystemsStore.LoadComponent(projectId, id);
                    _projectSystemsStore.SaveComponent(projectId, _projectSystemsStore.LoadProjectSystem(projectId, parentId), item);
                    return item;
                }) { Owner = Application.Current?.MainWindow };
                if (picker.ShowDialog() == true && picker.SavedItem is SE_Component { ID: { } id })
                    RefreshAfterSystemItemChange(id, isComponent: true);
            }
            else ShowSystemItemComponent(parentId, null);
        });
    }

    [RelayCommand(CanExecute = nameof(HasSystemItemParent))]
    private void SystemItemLibraries()
    {
        if (SelectedProjectSystem is not { ID: not null } parent) return;
        RunSystemItemAction(() =>
        {
            var popup = new LibraryItemPickerWindow(_projectSystemsStore, World.WorldId.ToString(), parent)
            { Owner = Application.Current?.MainWindow };
            if (popup.ShowDialog() == true)
                RefreshAfterSystemItemChange(popup.SavedId, popup.SavedAsComponent);
        });
    }

    [RelayCommand(CanExecute = nameof(HasSelectedSystemItem))]
    private void EditSelectedSystemItem()
    {
        if (SelectedProjectSystem is not { ID: { } parentId } || SelectedSystemItem is not { } item) return;
        RunSystemItemAction(() =>
        {
            if (item.IsComponent) ShowSystemItemComponent(parentId, item.Id);
            else
            {
                var popup = new ProjectSystemWindow(_projectSystemsStore, World.WorldId.ToString(), false, item.Id)
                { Owner = Application.Current?.MainWindow };
                if (popup.ShowDialog() == true || popup.SavedSystemId is not null)
                    RefreshAfterSystemItemChange(item.Id, item.IsComponent);
            }
        });
    }

    private bool ShowSystemItemComponent(string parentId, string? componentId, Window? owner = null)
    {
        var projectId = World.WorldId.ToString();
        var model = componentId is null ? null : _projectSystemsStore.LoadComponent(projectId, componentId);
        string? savedId = null;
        var popup = new SystemComponentWindow(model, component =>
        {
            _projectSystemsStore.SaveComponent(projectId, _projectSystemsStore.LoadProjectSystem(projectId, parentId),
                component, isNew: componentId is null);
            savedId = component.ID;
        }, projectId) { Owner = owner ?? Application.Current?.MainWindow };
        if (popup.ShowDialog() != true || savedId is null) return false;
        RefreshAfterSystemItemChange(savedId, isComponent: true);
        return true;
    }

    [RelayCommand(CanExecute = nameof(HasSelectedSystemItem))]
    private async Task RemoveSelectedSystemItem()
    {
        if (SelectedProjectSystem is not { ID: { } parentId } parent || SelectedSystemItem is not { } item) return;
        if (MessageBox.Show($"Detach '{item.Name}' from '{parent.Name}'? It will remain available through Add from DB.",
            "Remove Item", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;

        try
        {
            var projectId = World.WorldId.ToString();
            await Task.Run(() =>
            {
                var system = _projectSystemsStore.LoadProjectSystem(projectId, parentId);
                if (item.IsComponent)
                    _projectSystemsStore.SaveComponent(projectId, system, _projectSystemsStore.LoadComponent(projectId, item.Id), detach: true);
                else _projectSystemsStore.RemoveSubsystem(projectId, system, item.Id);
            });
            RefreshAfterSystemItemChange();
        }
        catch (Exception ex) { SystemItemsStatus = "Could not remove item: " + ex.Message; }
    }

    private void RefreshAfterSystemItemChange(string? itemId = null, bool isComponent = false)
    {
        RefreshProjectSystems();
        if (itemId is not null)
            SelectedSystemItem = SystemItems.FirstOrDefault(item => item.Id == itemId && item.IsComponent == isComponent);
        RefreshDesigns();
    }

    private void RunSystemItemAction(Action action)
    {
        try { action(); }
        catch (Exception ex) { SystemItemsStatus = ex.GetBaseException().Message; }
    }
}
