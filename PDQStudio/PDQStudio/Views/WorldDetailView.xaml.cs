using System.Windows.Controls;

namespace PDQStudio.Views
{
    public partial class WorldDetailView : UserControl
    {
        public WorldDetailView()
        {
            InitializeComponent();
        }

        private void WbsTab_Selected(object sender, System.Windows.RoutedEventArgs e)
        {
            if (ReferenceEquals(e.OriginalSource, sender) && DataContext is ViewModels.WorldDetailViewModel model)
                model.RefreshWbs();
        }

        private void SysMlTab_Selected(object sender, System.Windows.RoutedEventArgs e)
        {
            // ListBox selection also bubbles here; only refresh when this tab becomes selected.
            if (ReferenceEquals(e.OriginalSource, sender) && DataContext is ViewModels.WorldDetailViewModel model)
                model.RefreshSysMlProjects();
        }
    }
}
