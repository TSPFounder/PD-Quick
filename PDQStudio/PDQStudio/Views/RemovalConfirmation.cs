using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace PDQStudio.Views;

internal static class RemovalConfirmation
{
    internal static bool Confirm(DependencyObject? context, string message, string title = "Confirm Removal")
    {
        var owner = context as Window ?? (context is null ? null : Window.GetWindow(context));
        owner ??= Application.Current?.Windows.OfType<Window>().FirstOrDefault(window => window.IsActive) ?? Application.Current?.MainWindow;
        return (owner is null
            ? MessageBox.Show(message,title,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)
            : MessageBox.Show(owner,message,title,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)) == MessageBoxResult.Yes;
    }

    // The configuration grids also expose the built-in Delete key command.
    internal static void GuardGridDeletion(DataGrid grid, string kind)
    {
        CommandManager.AddPreviewExecutedHandler(grid, (_, e) =>
        {
            if(e.Command != DataGrid.DeleteCommand || grid.SelectedItems.Count == 0) return;
            if(!Confirm(grid,$"Remove the {grid.SelectedItems.Count} selected {kind} from this configuration?")) e.Handled=true;
        });
    }
}
