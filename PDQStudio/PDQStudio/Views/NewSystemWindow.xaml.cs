using System.ComponentModel;
using System.Windows;
using PDQStudio.ViewModels;

namespace PDQStudio.Views;

public partial class NewSystemWindow : Window
{
    private readonly LibraryViewModel _viewModel;

    public NewSystemWindow(LibraryViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        Loaded += (_, _) => SystemNameInput.Focus();
        Closed += (_, _) =>
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel.IsNewSystemOpen = false;
        };
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Save closes the popup only after SQLite succeeds. Errors keep the form open.
        if (e.PropertyName == nameof(LibraryViewModel.IsNewSystemOpen) && !_viewModel.IsNewSystemOpen)
            Close();
    }
}
