using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Win32;
using PDQStudio.Services;

namespace PDQStudio.Views;

internal sealed class ExportTableJsonWindow : Window
{
    public ExportTableJsonWindow(string databasePath)
    {
        Title = "Export Table to JSON";
        Width = 540;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "DwmShellBrush");
        SetResourceReference(ForegroundProperty, "DwmTextBrush");

        var form = new StackPanel { Margin = new Thickness(24) };
        Content = form;
        form.Children.Add(new TextBlock
        {
            Text = "SQLite table",
            Margin = new Thickness(0, 0, 0, 5)
        });
        var tables = new ComboBox
        {
            ItemsSource = SqliteTableJsonExporter.ListTables(databasePath),
            IsTextSearchEnabled = true
        };
        AutomationProperties.SetName(tables, "SQLite table");
        form.Children.Add(tables);
        form.Children.Add(new TextBlock
        {
            Text = "Exports all rows in the selected table, including rows from other projects.",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 8, 0, 12)
        });

        var status = new TextBlock { TextWrapping = TextWrapping.Wrap };
        if (!tables.HasItems)
            status.Text = "The database has no tables available for export.";
        form.Children.Add(status);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
        var export = new Button { Content = "Export…", IsDefault = true, IsEnabled = false, Margin = new Thickness(0, 0, 8, 0) };
        export.SetResourceReference(StyleProperty, "PrimaryButtonStyle");
        var close = new Button { Content = "Close", IsCancel = true };
        buttons.Children.Add(export);
        buttons.Children.Add(close);
        form.Children.Add(buttons);

        var exporting = false;
        tables.SelectionChanged += (_, _) => export.IsEnabled = tables.SelectedItem is string;
        export.Click += async (_, _) =>
        {
            if (tables.SelectedItem is not string table)
                return;

            var invalid = Path.GetInvalidFileNameChars();
            var filename = new string(table.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
            var picker = new SaveFileDialog
            {
                Title = "Save table as JSON",
                Filter = "JSON files (*.json)|*.json",
                FileName = filename + ".json",
                DefaultExt = ".json",
                AddExtension = true,
                OverwritePrompt = true
            };
            if (picker.ShowDialog(this) != true)
                return;

            exporting = true;
            tables.IsEnabled = export.IsEnabled = close.IsEnabled = false;
            status.Text = "Exporting…";
            try
            {
                var count = await Task.Run(() => SqliteTableJsonExporter.Export(databasePath, table, picker.FileName));
                status.Text = $"Exported {count:N0} rows to {picker.FileName}.";
            }
            catch (Exception ex)
            {
                status.Text = $"Export failed. {ex.Message}";
            }
            finally
            {
                exporting = false;
                tables.IsEnabled = export.IsEnabled = close.IsEnabled = true;
            }
        };
        Closing += (_, args) => args.Cancel = exporting;
    }
}
