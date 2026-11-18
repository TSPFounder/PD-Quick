using System.Collections;
using System.Windows;
using System.Windows.Controls;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Views;

internal sealed class SystemCollectionWindow : Window
{
    private readonly SystemCollectionSession session;
    private readonly ListBox list = new() { MinHeight = 160, DisplayMemberPath = "Name" };
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap };
    private sealed record ItemRow(string Name, object Model);
    public SystemCollectionWindow(string propertyName, Type itemType, IList source, Func<IReadOnlyList<SystemPropertyItem>> available)
    {
        session = new(itemType, source);
        Title = "Manage " + (propertyName == "InterfacingComponents" ? "Interfacing Components" : propertyName);
        Width = 820; Height = 600; MinWidth = 520; MinHeight = 400; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "DwmShellBrush"); SetResourceReference(ForegroundProperty, "DwmTextBrush");
        list.SetResourceReference(Control.BackgroundProperty, "DwmInputBrush"); list.SetResourceReference(Control.ForegroundProperty, "DwmTextBrush");
        var root = new DockPanel { Margin = new Thickness(24) }; Content = root;
        var header = new StackPanel(); DockPanel.SetDock(header, Dock.Top); root.Children.Add(header);
        header.Children.Add(new TextBlock { Text = Title, FontSize = 24, Margin = new Thickness(0, 0, 0, 12) });
        header.Children.Add(new TextBlock { Text = "Save returns this list to Edit System. Use the main Save button to persist it. Reset restores the list from when this popup opened.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) });
        var footer = new StackPanel { Margin = new Thickness(0, 12, 0, 0) }; DockPanel.SetDock(footer, Dock.Bottom); root.Children.Add(footer);
        footer.Children.Add(status);
        var actions = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) }; footer.Children.Add(actions);
        void Button(string label, Action action, bool primary = false)
        {
            var button = new Button { Content = label, Style = (Style)Application.Current.FindResource(primary ? "PrimaryButtonStyle" : "GhostButtonStyle"), Margin = new Thickness(0, 0, 8, 8) };
            button.Click += (_, _) => { try { status.Text = ""; action(); } catch (Exception ex) { status.Text = ex.Message; } }; actions.Children.Add(button);
        }
        Button("Create", () =>
        {
            var popup = new SystemListItemWindow(itemType, item => { RequireName(item); session.Add(item); }) { Owner = this };
            if (popup.ShowDialog() == true) Refresh();
        });
        Button("Add Existing", () =>
        {
            var choices = available().Where(choice => !session.Items.Any(item => SystemCollectionSession.Identity(item) == SystemCollectionSession.Identity(choice.Model))).ToArray();
            var popup = new ExistingSystemPropertyWindow(propertyName, choices, id =>
            {
                var item = choices.Single(choice => choice.Id == id).Model; session.Add(item); return item;
            }) { Owner = this };
            if (popup.ShowDialog() == true) Refresh();
        });
        Button("Edit", () =>
        {
            if (list.SelectedItem is not ItemRow row) throw new ArgumentException("Select an object to edit.");
            var index = list.SelectedIndex;
            var popup = new SystemListItemWindow(row.Model.GetType(), item => { RequireName(item); session.Replace(index, item); }, SystemCollectionSession.Clone(row.Model)) { Owner = this };
            if (popup.ShowDialog() == true) Refresh(index);
        });
        Button("Remove", () => { if (list.SelectedIndex < 0) throw new ArgumentException("Select an object to remove."); session.Items.RemoveAt(list.SelectedIndex); Refresh(); });
        Button("Reset", () => { session.Reset(); Refresh(); });
        Button("Save", () => { session.ApplyTo(source); DialogResult = true; }, true);
        var cancel = new Button { Content = "Cancel", IsCancel = true, Margin = new Thickness(0, 0, 0, 8) }; actions.Children.Add(cancel);
        root.Children.Add(list); Refresh();
    }
    private static void RequireName(object item)
    {
        var name = CadPropertyEditing.Properties(item.GetType()).FirstOrDefault(p => p.Name == "Name");
        if (name is not null && string.IsNullOrWhiteSpace(name.GetValue(item)?.ToString())) throw new ArgumentException("Enter an object name.");
    }
    private void Refresh(int index = -1)
    {
        list.ItemsSource = session.Items.Select((item, i) => new ItemRow(CadPropertyFields.ItemLabel(item, i), item)).ToArray();
        if (session.Items.Count > 0) list.SelectedIndex = index >= 0 ? Math.Min(index, session.Items.Count - 1) : session.Items.Count - 1;
        status.Text = session.Items.Count + " objects";
    }

    public static FrameworkElement Group(SystemsLibraryStore store, string projectId, SE_System system, string propertyName)
    {
        var property = typeof(SE_System).GetProperty(propertyName)!;
        var items = (IList)property.GetValue(system)!;
        var itemType = property.PropertyType.GetGenericArguments()[0];
        var panel = new StackPanel();
        var preview = new ListBox { MinHeight = 90, MaxHeight = 180 };
        preview.SetResourceReference(Control.BackgroundProperty, "DwmInputBrush"); preview.SetResourceReference(Control.ForegroundProperty, "DwmTextBrush");
        void Refresh() => preview.ItemsSource = items.Cast<object>().Select((item, i) => CadPropertyFields.ItemLabel(item, i)).ToArray();
        panel.Children.Add(preview);
        var add = new Button { Content = "Add item", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 0) };
        panel.Children.Add(add);
        var error = new TextBlock { TextWrapping = TextWrapping.Wrap }; panel.Children.Add(error);
        add.Click += (_, _) =>
        {
            try
            {
                var popup = new SystemCollectionWindow(propertyName, itemType, items, () => Candidates(store, projectId, propertyName, itemType)) { Owner = Window.GetWindow(panel) };
                if (popup.ShowDialog() == true) Refresh();
                error.Text = "";
            }
            catch (Exception ex) { error.Text = ex.Message; }
        };
        Refresh();
        return new GroupBox { Header = propertyName == "InterfacingComponents" ? "Interfacing Components" : propertyName, Content = panel, Padding = new Thickness(12), Margin = new Thickness(0, 8, 0, 4) };
    }
    private static IReadOnlyList<SystemPropertyItem> Candidates(SystemsLibraryStore store, string projectId, string propertyName, Type itemType)
    {
        var result = new List<SystemPropertyItem>();
        foreach (var owner in store.Load(projectId))
        {
            var collection = (IEnumerable)typeof(SE_System).GetProperty(propertyName)!.GetValue(owner)!;
            foreach (var item in collection.Cast<object>().Where(itemType.IsInstanceOfType))
                result.Add(new(owner.ID + ":" + result.Count, CadPropertyFields.ItemLabel(item, result.Count), owner.ID!, item));
        }
        if (propertyName == "InterfacingComponents")
            foreach (var row in store.LoadComponents(projectId, available: true))
            {
                var item = store.LoadComponent(projectId, row.Id);
                if (itemType.IsInstanceOfType(item)) result.Add(new(row.Id, row.Name, "", item));
            }
        return result.GroupBy(row => SystemCollectionSession.Identity(row.Model)).Select(group => group.First()).ToArray();
    }
}
