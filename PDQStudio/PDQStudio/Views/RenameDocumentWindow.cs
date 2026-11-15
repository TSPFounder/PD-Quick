using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PDQStudio.Views;

internal sealed class RenameDocumentWindow : Window
{
    private readonly TextBox name = new();
    public string DocumentName => name.Text;

    public RenameDocumentWindow(string currentName)
    {
        Title = "Rename Document";
        Width = 520;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = (Brush)Application.Current.FindResource("DwmShellBrush");
        var panel = new StackPanel { Margin = new Thickness(24) };
        panel.Children.Add(new TextBlock { Text = "Document name", Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 6) });
        name.Text = Path.GetFileNameWithoutExtension(currentName);
        panel.Children.Add(name);
        panel.Children.Add(new TextBlock
        {
            Text = "Save and close the document in Word before renaming.",
            TextWrapping = TextWrapping.Wrap, Foreground = Brushes.LightGray, Margin = new Thickness(0, 8, 0, 0)
        });
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 16, 0, 0) };
        var rename = new Button { Content = "Rename", IsDefault = true, Style = (Style)FindResource("PrimaryButtonStyle") };
        rename.Click += (_, _) => { if (!string.IsNullOrWhiteSpace(name.Text)) DialogResult = true; };
        buttons.Children.Add(rename);
        buttons.Children.Add(new Button { Content = "Cancel", IsCancel = true, Margin = new Thickness(10, 0, 0, 0),
            Style = (Style)FindResource("GhostButtonStyle") });
        panel.Children.Add(buttons);
        Content = panel;
        Loaded += (_, _) => { name.Focus(); name.SelectAll(); };
    }
}
