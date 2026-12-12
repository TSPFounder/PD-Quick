using System.Windows;

namespace PDQStudio
{
    public partial class MainWindow : Window
    {
        private void ExportTableJson_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                new Views.ExportTableJsonWindow(Services.SystemsLibraryStore.DefaultPath) { Owner = this }.ShowDialog();
            }
            catch (System.Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Export Table to JSON");
            }
        }
        private void OpenIntegrations_Click(object sender, RoutedEventArgs e)
        {
            try { new Views.IntegrationsWindow() { Owner = this }.Show(); }
            catch (System.Exception ex) { MessageBox.Show(this, ex.Message, "Integrations"); }
        }
        private void ProjectHierarchy_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (DataContext is not ViewModels.MainViewModel shell || shell.CurrentView is not ViewModels.WorldDetailViewModel project) return;
            var current = e.OriginalSource as DependencyObject;
            while (current is not null && current is not System.Windows.Controls.TreeViewItem)
            {
                if (current is System.Windows.Controls.Primitives.ButtonBase) return;
                current = current is System.Windows.Media.Visual || current is System.Windows.Media.Media3D.Visual3D
                    ? System.Windows.Media.VisualTreeHelper.GetParent(current)
                    : (current as FrameworkContentElement)?.Parent;
            }
            if (current is System.Windows.Controls.TreeViewItem { DataContext: ViewModels.ProjectHierarchyNode node })
            {
                e.Handled = true;
                project.OpenProjectHierarchyNode(node);
            }
        }
        public MainWindow()
        {
            InitializeComponent();
            UpdateThemeToggle();
            Services.AppearanceService.Changed += AppearanceChanged;
            Closed += (_, _) => Services.AppearanceService.Changed -= AppearanceChanged;
        }
        private void AppearanceChanged(object? sender, EventArgs e) => UpdateThemeToggle();

        private void UpdateThemeToggle()
        {
            ThemeToggle.IsChecked = Services.AppearanceService.IsDark;
            ThemeToggle.Content = Services.AppearanceService.IsDark ? "☾ Dark" : "☀ Light";
        }

        private void ThemeToggle_Click(object sender, RoutedEventArgs e) => ChangeTheme(ThemeToggle.IsChecked == true);
        private void Minimize_Click(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);
        private void Maximize_Click(object sender, RoutedEventArgs e)
        {
            if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this);
            else SystemCommands.MaximizeWindow(this);
        }
        private void Close_Click(object sender, RoutedEventArgs e) => SystemCommands.CloseWindow(this);

        private void ChangeTheme(bool dark)
        {
            Services.AppearanceService.Apply(dark);
            if (Services.AppearanceService.SaveError is { } error)
                MessageBox.Show(this, error, "Appearance", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}
