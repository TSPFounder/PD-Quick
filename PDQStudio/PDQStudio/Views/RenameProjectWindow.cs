using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PDQStudio.Views;

public sealed class RenameProjectWindow : Window
{
    private readonly TextBox _name = new();
    public string ProjectName => _name.Text;

    public RenameProjectWindow(string currentName)
    {
        Title = "Rename Project";
        Width = 520; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = (Brush)Application.Current.FindResource("DwmShellBrush");
        var panel = new StackPanel { Margin = new Thickness(24) };
        panel.Children.Add(new TextBlock { Text = "Rename Project", FontSize = 22, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White });
        panel.Children.Add(new TextBlock { Text = "Project name", Foreground = Brushes.LightGray, Margin = new Thickness(0, 16, 0, 5) });
        _name.Text = currentName; _name.SelectAll(); panel.Children.Add(_name);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 20, 0, 0) };
        var rename = new Button { Content = "Rename", IsDefault = true, Style = (Style)FindResource("PrimaryButtonStyle") };
        rename.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(_name.Text))
            {
                MessageBox.Show(this, "Enter a project name.", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            DialogResult = true;
        };
        buttons.Children.Add(rename);
        buttons.Children.Add(new Button { Content = "Cancel", IsCancel = true, Margin = new Thickness(10, 0, 0, 0), Style = (Style)FindResource("GhostButtonStyle") });
        panel.Children.Add(buttons); Content = panel;
        Loaded += (_, _) => _name.Focus();
    }
}
