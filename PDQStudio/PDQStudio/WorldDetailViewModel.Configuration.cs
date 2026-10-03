using CommunityToolkit.Mvvm.Input;
using PDQStudio.Views;
using System.Windows;
namespace PDQStudio.ViewModels;
public sealed partial class WorldDetailViewModel
{
    [RelayCommand]
    private void OpenConfiguration()
    {
        try { new ConfigurationWindow(World, Tiles) { Owner = Application.Current.MainWindow }.ShowDialog(); }
        catch (Exception ex) { StatusMessage = "Could not open configuration: " + ex.Message; }
    }
}
