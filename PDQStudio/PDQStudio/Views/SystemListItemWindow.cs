using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PDQStudio.Services;

namespace PDQStudio.Views;

/// <summary>Creates a detached list item; persistence and membership begin only on Save.</summary>
internal sealed class SystemListItemWindow : Window
{
    public object? SavedItem { get; private set; }

    public SystemListItemWindow(Type type, Action<object> save, object? editingModel = null)
    {
        var model = editingModel ?? CadPropertyEditing.Create(type);
        Title = (editingModel is null ? "Create " : "Edit ") + type.Name;
        Width = 760; Height = 700; MinWidth = 460; MinHeight = 360;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = (Brush)Application.Current.FindResource("DwmShellBrush");
        var layout = new DockPanel { Margin = new Thickness(24) };
        var heading = new TextBlock { Text = Title, FontSize = 24, Foreground = Brushes.White, Margin = new Thickness(0,0,0,16) };
        DockPanel.SetDock(heading, Dock.Top); layout.Children.Add(heading);
        var footer = new StackPanel { Margin = new Thickness(0,16,0,0) };
        DockPanel.SetDock(footer, Dock.Bottom); layout.Children.Add(footer);
        var error = new TextBlock { Foreground = Brushes.Salmon, TextWrapping = TextWrapping.Wrap };
        footer.Children.Add(error);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        var saveButton = new Button { Content = "Save", Style = (Style)Application.Current.FindResource("PrimaryButtonStyle"), Margin = new Thickness(0,8,8,0) };
        buttons.Children.Add(saveButton);
        buttons.Children.Add(new Button { Content = "Cancel", IsCancel = true, Style = (Style)Application.Current.FindResource("GhostButtonStyle"), Margin = new Thickness(0,8,0,0) });
        footer.Children.Add(buttons);
        var panel = new StackPanel();
        var fields = new List<CadPropertyFields>();
        var ancestors = new HashSet<object>(ReferenceEqualityComparer.Instance) { model };
        foreach (var property in CadPropertyEditing.SystemListItemProperties(type))
        {
            var setter = property.GetSetMethod(true);
            var field = new CadPropertyFields(property.Name, property.PropertyType, () => property.GetValue(model),
                setter is null ? null : value => property.SetValue(model, value), ancestors, showFusionActions: false);
            fields.Add(field); panel.Children.Add(field.View);
        }
        layout.Children.Add(new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = layout;
        saveButton.Click += (_,_) =>
        {
            try
            {
                foreach (var field in fields) field.Apply();
                save(model);
                SavedItem = model; DialogResult = true;
            }
            catch (Exception ex) { error.Text = "Could not save: " + ex.Message; }
        };
    }
}
