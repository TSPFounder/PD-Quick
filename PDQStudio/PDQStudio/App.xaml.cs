using System.Configuration;
using System.Data;
using System.Windows;

namespace PDQStudio
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            try { new Services.FusionCadObjectStore().Initialize(); new Services.ManufacturingToolStore().Initialize(); new Services.SysMlObjectSchema().Initialize(); }
            catch (Exception ex)
            {
                MessageBox.Show("Could not initialize project database tables: " + ex.Message,
                    "Database initialization", MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown(1);
                return;
            }
            base.OnStartup(e);
        }
    }

}
