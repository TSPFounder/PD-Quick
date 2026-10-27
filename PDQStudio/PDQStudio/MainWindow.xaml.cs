using System.Windows;

namespace PDQStudio
{
    public partial class MainWindow : Window
    {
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
        }
    }
}
