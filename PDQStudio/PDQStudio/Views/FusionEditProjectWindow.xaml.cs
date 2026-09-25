using System.Windows;
using PDQStudio.ViewModels;
namespace PDQStudio.Views;
public partial class FusionEditProjectWindow : Window
{
    public FusionEditProjectWindow(FusionEditProjectViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Loaded += async (_, _) => await viewModel.RefreshAsync();
    }
}
