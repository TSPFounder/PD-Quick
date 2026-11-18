using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PDQStudio.Views;

// Add Resources/ComponentImages/<component class name>.png to extend the catalog.
internal sealed class ComponentImageWindow : Window
{
    public static void ShowFor(Window owner, string componentType)
    {
        var uri = new Uri($"pack://application:,,,/Resources/ComponentImages/{componentType}.png");
        try
        {
            var resource = Application.GetResourceStream(uri);
            if (resource == null) throw new System.IO.FileNotFoundException();
            using var stream = resource.Stream;
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            bitmap.Freeze();
            new ComponentImageWindow(componentType, bitmap) { Owner = owner }.Show();
        }
        catch (Exception ex) when (ex is System.IO.IOException or System.NotSupportedException or System.FormatException)
        {
            MessageBox.Show(owner, $"No image is available for {componentType} yet.", "Component Image", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private ComponentImageWindow(string componentType, BitmapSource bitmap)
    {
        Title = $"{componentType} — Property Image";
        Width = 1200; Height = 850; MinWidth = 500; MinHeight = 350;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        WindowState = WindowState.Maximized;
        ShowInTaskbar = false;
        Background = Brushes.White;
        var layout = new DockPanel { Margin = new Thickness(12) };
        Content = layout;
        var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
        DockPanel.SetDock(toolbar, Dock.Top); layout.Children.Add(toolbar);
        toolbar.Children.Add(new TextBlock { Text = $"{componentType} properties", FontSize = 22, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 24, 0), Foreground = (Brush)Application.Current.FindResource("DwmTextBrush") });
        var fit = new Button { Content = "Fit to Window", Margin = new Thickness(0, 0, 12, 0), Padding = new Thickness(12, 6, 12, 6) };
        toolbar.Children.Add(fit);
        var actual = new Button { Content = "100%", Margin = new Thickness(0, 0, 12, 0), Padding = new Thickness(12, 6, 12, 6) };
        toolbar.Children.Add(actual);
        var zoom = new Slider { Minimum = 10, Maximum = 400, Value = 100, Width = 200, VerticalAlignment = VerticalAlignment.Center };
        toolbar.Children.Add(zoom);
        var percent = new TextBlock { Foreground = (Brush)Application.Current.FindResource("DwmTextBrush"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) };
        toolbar.Children.Add(percent);
        var close = new Button { Content = "Close", Padding = new Thickness(12, 6, 12, 6) };
        close.Click += (_, _) => Close();
        toolbar.Children.Add(close);
        var image = new Image { Source = bitmap, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        var scroll = new ScrollViewer { Content = image, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        layout.Children.Add(scroll);
        bool fitMode = true;
        void ApplyZoom()
        {
            image.Width = bitmap.PixelWidth * zoom.Value / 100;
            image.Height = bitmap.PixelHeight * zoom.Value / 100;
            percent.Text = $"{zoom.Value:F0}%";
        }
        void Fit()
        {
            zoom.Value = Math.Clamp(100 * Math.Min(Math.Max(1, scroll.ActualWidth - 24) / bitmap.PixelWidth, Math.Max(1, scroll.ActualHeight - 24) / bitmap.PixelHeight), zoom.Minimum, zoom.Maximum);
            ApplyZoom();
        }
        zoom.ValueChanged += (_, _) => ApplyZoom();
        zoom.PreviewMouseDown += (_, _) => fitMode = false;
        zoom.PreviewKeyDown += (_, _) => fitMode = false;
        fit.Click += (_, _) => { fitMode = true; Fit(); };
        actual.Click += (_, _) => { fitMode = false; zoom.Value = 100; ApplyZoom(); };
        scroll.SizeChanged += (_, _) => { if (fitMode) Fit(); };
        Loaded += (_, _) => Fit();
    }
}
