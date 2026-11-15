using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace PDQStudio.Views;

/// <summary>Adds a non-filtering find control to list boxes hosted by popup windows.</summary>
internal static class PopupListSearch
{
    private static readonly DependencyProperty InstalledProperty = DependencyProperty.RegisterAttached(
        "Installed", typeof(bool), typeof(PopupListSearch), new PropertyMetadata(false));
    private static readonly string[] SearchProperties = { "Name", "Display", "Title", "Code", "Description", "Label", "Text", "Id" };

    private static DispatcherTimer? _timer;
    public static void Register()
    {
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Scan();
        _timer.Start();
    }

    internal static void Scan()
    {
        foreach (Window window in Application.Current.Windows)
            if (window != Application.Current.MainWindow && window.IsVisible) Visit(window);
    }

    private static void Visit(DependencyObject parent)
    {
        if (parent is ListBox list && !(bool)list.GetValue(InstalledProperty))
        {
            list.SetValue(InstalledProperty, true);
            list.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => Install(list)));
        }
        int count=VisualTreeHelper.GetChildrenCount(parent);
        for(int i=0;i<count;i++) Visit(VisualTreeHelper.GetChild(parent,i));
    }

    private static void Install(ListBox list)
    {
        if (!list.IsLoaded) { list.ClearValue(InstalledProperty); return; }
        var parent = LogicalTreeHelper.GetParent(list);
        var panel = parent as Panel;
        var content = parent as ContentControl;
        var decorator = parent as Decorator;
        int index = panel?.Children.IndexOf(list) ?? -1;
        if (index < 0 && content?.Content != list && decorator?.Child != list) return;

        var wrapper = new DockPanel { LastChildFill = true, Margin = list.Margin,
            HorizontalAlignment = list.HorizontalAlignment, VerticalAlignment = list.VerticalAlignment };
        Grid.SetRow(wrapper, Grid.GetRow(list)); Grid.SetColumn(wrapper, Grid.GetColumn(list));
        Grid.SetRowSpan(wrapper, Grid.GetRowSpan(list)); Grid.SetColumnSpan(wrapper, Grid.GetColumnSpan(list));
        DockPanel.SetDock(wrapper, DockPanel.GetDock(list));
        Panel.SetZIndex(wrapper, Panel.GetZIndex(list));
        // The wrapper takes the list's place in the layout, so it must be hidden whenever the
        // list is. Lists that share a Grid cell and are switched by Visibility (the tool
        // workspace Contents panel) would otherwise each leave a visible search bar stacked
        // over whatever is showing in that cell.
        wrapper.SetBinding(UIElement.VisibilityProperty,
            new Binding(nameof(UIElement.Visibility)) { Source = list, Mode = BindingMode.OneWay });
        var bar = new DockPanel { Margin = new Thickness(0, 0, 0, 5), LastChildFill = true };
        var search = new TextBox { MinWidth = 50, ToolTip = "Enter a name, code, or other visible item text." };
        AutomationProperties.SetName(search, "Search list");
        var find = new Button { Content = "Search", Margin = new Thickness(6, 0, 0, 0), MinWidth = 65,
            ToolTip = "Select the next matching item in this list." };
        DockPanel.SetDock(find, Dock.Right); bar.Children.Add(find); bar.Children.Add(search);
        var status = new TextBlock { Foreground = Brushes.Orange, TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
        DockPanel.SetDock(bar, Dock.Top); DockPanel.SetDock(status, Dock.Bottom);
        wrapper.Children.Add(bar); wrapper.Children.Add(status);
        if (index >= 0) panel!.Children.RemoveAt(index);
        else if (content?.Content == list) content.Content = null;
        else decorator!.Child = null;
        list.Margin = new Thickness(0); Grid.SetRow(list,0); Grid.SetColumn(list,0); Grid.SetRowSpan(list,1); Grid.SetColumnSpan(list,1);
        wrapper.Children.Add(list);
        if(index >= 0) panel!.Children.Insert(index, wrapper);
        else if(content is not null) content.Content=wrapper;
        else decorator!.Child=wrapper;

        void Find()
        {
            string term = search.Text.Trim();
            if (term.Length == 0) { status.Text = "Enter text to search."; status.Visibility=Visibility.Visible; return; }
            int count = list.Items.Count, start = list.SelectedIndex < 0 ? 0 : (list.SelectedIndex + 1) % Math.Max(count, 1);
            for (int offset = 0; offset < count; offset++)
            {
                int candidate = (start + offset) % count;
                if (!Matches(list.Items[candidate], list.DisplayMemberPath, term)) continue;
                list.SelectedIndex = candidate; list.ScrollIntoView(list.Items[candidate]);
                status.Visibility=Visibility.Collapsed; return;
            }
            status.Text = "No matching items in the current list."; status.Visibility=Visibility.Visible;
        }
        find.Click += (_, _) => Find();
        search.KeyDown += (_, args) => { if(args.Key == Key.Enter) { Find(); args.Handled=true; } };
    }

    internal static bool Matches(object? item, string? displayPath, string term)
    {
        if (item is null) return false;
        static bool Contains(object? value, string query) => Convert.ToString(value, CultureInfo.CurrentCulture)?.Contains(query, StringComparison.CurrentCultureIgnoreCase) == true;
        if (item is ContentControl control && Contains(control.Content, term)) return true;
        if (Contains(item, term)) return true;
        foreach (string name in SearchProperties.Prepend(displayPath ?? "").Distinct())
        {
            if (string.IsNullOrWhiteSpace(name) || name.Contains('.')) continue;
            var property = item.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
            if (property is null || property.GetIndexParameters().Length != 0) continue;
            try { if (Contains(property.GetValue(item), term)) return true; } catch (Exception) { }
        }
        return false;
    }
}
