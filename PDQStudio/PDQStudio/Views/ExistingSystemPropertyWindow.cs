using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PDQStudio.Services;

namespace PDQStudio.Views;

internal sealed class ExistingSystemPropertyWindow : Window
{
    public object? SavedItem { get; private set; }

    public ExistingSystemPropertyWindow(string listName, IReadOnlyList<SystemPropertyItem> available, Func<string, object> save)
    {
        Title = "Add Existing Item — " + listName;
        Width = 650; Height = 550; MinWidth = 460; MinHeight = 360;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = (Brush)Application.Current.FindResource("DwmShellBrush");
        var layout = new DockPanel { Margin = new Thickness(24) };
        var heading = new TextBlock { Text = Title, FontSize = 22, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,0,0,16) };
        DockPanel.SetDock(heading, Dock.Top); layout.Children.Add(heading);
        var footer = new StackPanel { Margin = new Thickness(0,12,0,0) };
        DockPanel.SetDock(footer, Dock.Bottom); layout.Children.Add(footer);
        var status = new TextBlock { Foreground = Brushes.LightGray, TextWrapping = TextWrapping.Wrap,
            Text = available.Count == 0 ? "No saved items are available to add." : "Select an item, then click Save to add it to this system." };
        footer.Children.Add(status);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        var ok = new Button { Content = "Save", IsEnabled = false, Style = (Style)Application.Current.FindResource("PrimaryButtonStyle"), Margin = new Thickness(0,12,8,0) };
        buttons.Children.Add(ok);
        buttons.Children.Add(new Button { Content = "Cancel", IsCancel = true, Style = (Style)Application.Current.FindResource("GhostButtonStyle"), Margin = new Thickness(0,12,0,0) });
        footer.Children.Add(buttons);
        var body = new DockPanel();
        var label = new TextBlock { Text = "Available " + listName, Foreground = Brushes.White, Margin = new Thickness(0,0,0,8) };
        DockPanel.SetDock(label, Dock.Top); body.Children.Add(label);
        var list = new ListBox { ItemsSource = available, DisplayMemberPath = "Name", Background = Brushes.Transparent, Foreground = Brushes.White };
        System.Windows.Automation.AutomationProperties.SetName(list, "Available " + listName);
        StackPanel? properties = null;
        if (listName is "Controllers" or "Plants")
        {
            Width = 760; Height = 700;
            list.Height = 150;
            DockPanel.SetDock(list, Dock.Top);
            body.Children.Add(list);
            properties = new StackPanel();
            var boundary = new Border { BorderBrush = Brushes.SlateGray, BorderThickness = new Thickness(1),
                Padding = new Thickness(12), Margin = new Thickness(0,12,0,0),
                Child = new ScrollViewer { Content = properties, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } };
            body.Children.Add(boundary);
            properties.Children.Add(new TextBlock { Text = "Select an item to view its properties.", Foreground = Brushes.LightGray });
        }
        else body.Children.Add(list);
        layout.Children.Add(body); Content = layout;
        list.SelectionChanged += (_,_) =>
        {
            ok.IsEnabled = list.SelectedItem is SystemPropertyItem;
            if (properties is null) return;
            properties.Children.Clear();
            if (list.SelectedItem is not SystemPropertyItem selected) return;
            properties.Children.Add(new TextBlock { Text = selected.Model.GetType().Name + " Properties",
                FontSize = 18, Foreground = Brushes.White, Margin = new Thickness(0,0,0,8) });
            foreach (var property in CadPropertyEditing.SystemListItemProperties(selected.Model.GetType()))
            {
                var field = new CadPropertyFields(property.Name, property.PropertyType,
                    () => property.GetValue(selected.Model), null, showFusionActions: false);
                properties.Children.Add(field.View);
            }
        };
        ok.Click += (_,_) =>
        {
            if (list.SelectedItem is not SystemPropertyItem selected) return;
            try { SavedItem = save(selected.Id); DialogResult = true; }
            catch (Exception ex) { status.Text = "Could not add item: " + ex.Message; }
        };
    }
}
