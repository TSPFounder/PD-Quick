using System.Collections;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PDQStudio.Services;

namespace PDQStudio.Views;

/// <summary>Read-only inspection of related mission objects without traversing cycles.</summary>
internal sealed class MissionPropertyDetailsWindow : Window
{
    public MissionPropertyDetailsWindow(string title, object value)
    {
        Title = title; Width = 680; Height = 600; MinWidth = 420; MinHeight = 300;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = (Brush)Application.Current.FindResource("DwmShellBrush");
        var panel = new StackPanel { Margin = new Thickness(24) };
        panel.Children.Add(new TextBlock { Text = title, FontSize = 22, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap });
        AddProperties(panel, value, new HashSet<object>(ReferenceEqualityComparer.Instance));
        var close = new Button { Content = "Close", IsCancel = true, Margin = new Thickness(0, 16, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Style = (Style)Application.Current.FindResource("GhostButtonStyle") };
        panel.Children.Add(close);
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }
    private static void AddProperties(StackPanel panel, object value, HashSet<object> ancestors)
    {
        var next = new HashSet<object>(ancestors, ReferenceEqualityComparer.Instance) { value };
        foreach (var p in CadPropertyEditing.Properties(value.GetType()))
            AddValue(panel, p.Name, p.GetValue(value), next);
    }
    private static void AddValue(StackPanel panel, string name, object? value, HashSet<object> ancestors)
    {
        if (value is null || CadPropertyEditing.IsScalar(value.GetType()) || ancestors.Contains(value))
        {
            panel.Children.Add(new TextBlock { Text = name, Foreground = Brushes.LightGray, Margin = new Thickness(0, 12, 0, 4) });
            panel.Children.Add(new TextBox { Text = value is null ? "Not set" : ancestors.Contains(value) ? "Reference to enclosing object" : value.ToString(), IsReadOnly = true, TextWrapping = TextWrapping.Wrap });
            return;
        }
        var body = new StackPanel();
        var expander = new Expander { Header = name, Content = body, Foreground = Brushes.White };
        panel.Children.Add(new Border { Child = expander, BorderBrush = Brushes.SlateGray, BorderThickness = new Thickness(1), Padding = new Thickness(10), Margin = new Thickness(0, 10, 0, 0) });
        var built = false;
        expander.Expanded += (_, e) =>
        {
            if (built || !ReferenceEquals(e.OriginalSource, expander)) return;
            built = true;
            if (value is IEnumerable items)
            {
                var next = new HashSet<object>(ancestors, ReferenceEqualityComparer.Instance) { value };
                var index = 0;
                foreach (var item in items) AddValue(body, $"Item {++index}", item, next);
                if (index == 0) body.Children.Add(new TextBlock { Text = "No items", Foreground = Brushes.LightGray });
            }
            else AddProperties(body, value, ancestors);
        };
    }
}
