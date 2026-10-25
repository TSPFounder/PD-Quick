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
        public MainWindow()
        {
            InitializeComponent();
        }
    }
}
