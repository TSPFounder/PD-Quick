using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PDQStudio.Services;

namespace PDQStudio.Views;

internal sealed class MystranTextFileWindow : Window
{
    public MystranTextFileWindow(MystranTextFileSession session, string title)
    {
        Title = title;
        Width = 1000; Height = 760; MinWidth = 500; MinHeight = 400;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = (Brush)Application.Current.FindResource("DwmShellBrush");
        Foreground = Brushes.White;

        var root = new DockPanel { Margin = new Thickness(24) };
        Content = root;
        var heading = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        DockPanel.SetDock(heading, Dock.Top);
        root.Children.Add(heading);
        heading.Children.Add(new TextBlock { Text = session.Path, TextWrapping = TextWrapping.Wrap });
        heading.Children.Add(new TextBlock { Text = "Save writes directly to the selected model file.",
            Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap });

        var footer = new StackPanel();
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);
        var error = new TextBlock { Foreground = Brushes.Salmon, TextWrapping = TextWrapping.Wrap };
        footer.Children.Add(error);
        var buttons = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        footer.Children.Add(buttons);
        var save = new Button { Content = "Save", Margin = new Thickness(0, 0, 8, 0),
            Style = (Style)Application.Current.FindResource("PrimaryButtonStyle") };
        buttons.Children.Add(save);
        buttons.Children.Add(new Button { Content = "Cancel", IsCancel = true,
            Style = (Style)Application.Current.FindResource("GhostButtonStyle") });

        var text = new TextBox { Text = session.Text, AcceptsReturn = true, AcceptsTab = true,
            TextWrapping = TextWrapping.NoWrap, FontFamily = new FontFamily("Consolas"),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto };
        root.Children.Add(text);
        save.Click += (_, _) =>
        {
            try
            {
                session.Save(text.Text);
                DialogResult = true;
            }
            catch (Exception ex) { error.Text = "Could not save model: " + ex.Message; }
        };
    }
}
