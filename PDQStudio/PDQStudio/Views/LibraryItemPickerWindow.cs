using System.Windows;
using System.Windows.Controls;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Views;

internal sealed class LibraryItemPickerWindow : Window
{
    private readonly record struct Role(string Name, SE_System.SystemTypeEnum? SystemType)
    {
        public override string ToString() => Name;
    }

    private static readonly Role[] SystemRoles =
    [
        new("Configuration Item", SE_System.SystemTypeEnum.ConfigurationItem),
        new("Subsystem", SE_System.SystemTypeEnum.Subsystem)
    ];

    private static readonly Role ComponentRole = new("Component", null);

    public string? SavedId { get; private set; }
    public bool SavedAsComponent { get; private set; }

    public LibraryItemPickerWindow(SystemsLibraryStore store, string projectId, SE_System? parent = null)
    {
        Title = parent is null ? "System Libraries" : "Item Libraries";
        Width = 820;
        Height = 660;
        MinWidth = 540;
        MinHeight = 470;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "DwmShellBrush");
        SetResourceReference(ForegroundProperty, "DwmTextBrush");

        var layout = new DockPanel { Margin = new Thickness(24) };
        Content = layout;
        var top = new StackPanel();
        DockPanel.SetDock(top, Dock.Top);
        layout.Children.Add(top);
        top.Children.Add(new TextBlock { Text = Title, FontSize = 24, FontWeight = FontWeights.SemiBold });
        top.Children.Add(new TextBlock
        {
            Text = parent is null ? "Destination: Project" : $"Destination: {parent.Name}",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 12)
        });
        var libraries = new ComboBox
        {
            ItemsSource = SystemLibraryCatalog.Load().Where(library =>
                !string.Equals(library.Assembly, "SolidPropulsionToolkit", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(library.Assembly, "MissileDatcomLibrary2", StringComparison.OrdinalIgnoreCase)).ToArray(),
            DisplayMemberPath = nameof(SystemLibraryDefinition.Name)
        };
        Field(top, "Library", libraries);
        var search = new TextBox();
        Field(top, "Search library classes", search);

        var bottom = new StackPanel();
        DockPanel.SetDock(bottom, Dock.Bottom);
        layout.Children.Add(bottom);
        var name = new TextBox();
        var description = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 60 };
        var roles = new ComboBox();
        Field(bottom, "Name", name);
        Field(bottom, "Description", description);
        Field(bottom, "Add as", roles);
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
        status.SetResourceReference(TextBlock.ForegroundProperty, "DwmErrorBrush");
        bottom.Children.Add(status);
        var actions = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        bottom.Children.Add(actions);
        var edit = Button("Edit Properties…", "GhostButtonStyle");
        var add = Button("Add", "PrimaryButtonStyle");
        add.IsDefault = true;
        var cancel = Button("Cancel", "GhostButtonStyle");
        cancel.IsCancel = true;
        actions.Children.Add(edit);
        actions.Children.Add(add);
        actions.Children.Add(cancel);

        var list = new ListBox { DisplayMemberPath = nameof(SystemLibraryType.Name), Margin = new Thickness(0, 8, 0, 0) };
        System.Windows.Automation.AutomationProperties.SetName(list, "Library classes");
        layout.Children.Add(list);
        IReadOnlyList<SystemLibraryType> available = [];
        object? model = null;
        bool restoringSelection = false;

        void UpdateActions()
        {
            edit.IsEnabled = list.SelectedItem is SystemLibraryType && roles.SelectedItem is Role;
            add.IsEnabled = edit.IsEnabled && !string.IsNullOrWhiteSpace(name.Text);
        }

        void Filter()
        {
            var selected = list.SelectedItem;
            var query = search.Text.Trim();
            var matches = available.Where(item => (item.Type.FullName ?? item.Name)
                .Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
            restoringSelection = selected is SystemLibraryType item && matches.Contains(item);
            list.ItemsSource = matches;
            if (restoringSelection) list.SelectedItem = selected;
            restoringSelection = false;
        }

        libraries.SelectionChanged += (_, _) =>
        {
            available = [];
            status.Text = "";
            try
            {
                if (libraries.SelectedItem is SystemLibraryDefinition library)
                    available = SystemLibraryCatalog.Types(library)
                        .Where(item => !typeof(SE_Component).IsAssignableFrom(item.Type) || SystemsLibraryStore.ComponentTypes.Values.Contains(item.Type))
                        .ToArray();
                if (available.Count == 0) status.Text = "No supported classes in this library.";
            }
            catch (Exception ex) { status.Text = ex.GetBaseException().Message; }
            Filter();
        };
        search.TextChanged += (_, _) => Filter();
        list.SelectionChanged += (_, _) =>
        {
            if (restoringSelection) return;
            model = null;
            if (list.SelectedItem is SystemLibraryType item)
            {
                status.Text = "";
                name.Text = item.Name;
                description.Text = "";
                roles.ItemsSource = typeof(SE_Component).IsAssignableFrom(item.Type)
                    ? new[] { ComponentRole }
                    : parent is not null && SystemsLibraryStore.CanUseLibraryComponent(item.Type)
                        ? [.. SystemRoles, ComponentRole] : SystemRoles;
                roles.SelectedIndex = 0;
            }
            else
            {
                name.Clear();
                description.Clear();
                roles.ItemsSource = null;
            }
            UpdateActions();
        };
        name.TextChanged += (_, _) => UpdateActions();
        edit.Click += (_, _) =>
        {
            if (list.SelectedItem is not SystemLibraryType item) return;
            try
            {
                var draft = model is null ? CadPropertyEditing.Create(item.Type)
                    : ObjectPropertyColumns.DeserializeObject(ObjectPropertyColumns.SerializeObject(model), item.Type);
                var popup = new LibraryObjectWindow(item.Name, draft, name.Text, editLibraryItem: true) { Owner = this };
                if (popup.ShowDialog() == true) model = draft;
            }
            catch (Exception ex) { status.Text = ex.GetBaseException().Message; }
        };
        add.Click += async (_, _) =>
        {
            if (list.SelectedItem is not SystemLibraryType item || roles.SelectedItem is not Role role) return;
            var itemName = name.Text.Trim();
            var itemDescription = description.Text.Trim();
            if (itemName.Length == 0) return;
            status.Text = "";
            layout.IsEnabled = false;
            try
            {
                var instance = model ?? CadPropertyEditing.Create(item.Type);
                SavedId = await Task.Run(() =>
                {
                    if (role.SystemType is { } systemType)
                        return store.CreateLibrarySystem(projectId, item, instance, itemName, itemDescription, systemType, parent);

                    var owner = parent?.ID is { } id ? store.LoadProjectSystem(projectId, id) : null;
                    return store.CreateLibraryComponent(projectId, item, instance, itemName, itemDescription, owner);
                });
                SavedAsComponent = role.SystemType is null;
                DialogResult = true;
            }
            catch (Exception ex) { status.Text = ex.GetBaseException().Message; }
            finally { layout.IsEnabled = true; }
        };
        Closing += (_, e) => { if (!layout.IsEnabled && DialogResult != true) e.Cancel = true; };
        libraries.SelectedIndex = 0;
        UpdateActions();
    }

    private Button Button(string text, string style) => new()
    {
        Content = text, Style = (Style)FindResource(style), Margin = new Thickness(0, 0, 8, 0)
    };

    private static void Field(Panel panel, string label, Control input)
    {
        panel.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 6, 0, 4) });
        System.Windows.Automation.AutomationProperties.SetName(input, label);
        panel.Children.Add(input);
    }
}
