using System.Net.Http;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using CAD.Onshape;
using Microsoft.Win32;

namespace PDQStudio.Views;

internal sealed class MountingPlateWindow : Window
{
    private readonly StackPanel form = new() { Margin = new Thickness(20) };
    private readonly TextBox templateUrl = new();
    private readonly TextBox targetUrl = new();
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 0) };
    private readonly Func<string, OnshapeRestClient> connect;
    private bool busy;

    public MountingPlateWindow(Func<string, OnshapeRestClient> connect, OnshapeModelReference? target)
    {
        this.connect = connect;
        Title = "Onshape Mounting Plate";
        Width = 640;
        MaxHeight = SystemParameters.WorkArea.Height;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "DwmShellBrush");
        SetResourceReference(ForegroundProperty, "DwmTextBrush");
        Content = new ScrollViewer { Content = form, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Closing += (_, args) => args.Cancel = busy;

        form.Children.Add(new TextBlock
        {
            Text = "Save the FeatureScript, paste it into an Onshape Feature Studio and commit it. Add one Mounting plate feature to a template Part Studio. Use a separate target Part Studio in the same workspace.",
            TextWrapping = TextWrapping.Wrap
        });
        var save = new Button { Content = "Save FeatureScript…", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 8) };
        save.Click += (_, _) => SaveSource();
        form.Children.Add(save);

        if (target?.Kind == OnshapeElementKind.PartStudio)
            targetUrl.Text = target.BrowserUri().AbsoluteUri;
        AddField(form, "Template Part Studio URL", templateUrl);
        AddField(form, "Target Part Studio URL", targetUrl);

        var grid = new System.Windows.Controls.Grid { Margin = new Thickness(0, 8, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        var first = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
        var second = new StackPanel { Margin = new Thickness(8, 0, 0, 0) };
        System.Windows.Controls.Grid.SetColumn(second, 1);
        grid.Children.Add(first);
        grid.Children.Add(second);
        form.Children.Add(grid);

        var defaults = new MountingPlateDimensions();
        var length = NumberField(first, "Plate length (mm)", defaults.PlateLength);
        var width = NumberField(second, "Plate width (mm)", defaults.PlateWidth);
        var thickness = NumberField(first, "Thickness (mm)", defaults.Thickness);
        var diameter = NumberField(second, "Hole diameter (mm)", defaults.HoleDiameter);
        var columns = NumberField(first, "Columns", defaults.Columns);
        var rows = NumberField(second, "Rows", defaults.Rows);
        var edgeX = NumberField(first, "Lengthwise edge to hole center (mm)", defaults.EdgeX);
        var edgeY = NumberField(second, "Widthwise edge to hole center (mm)", defaults.EdgeY);

        form.Children.Add(status);
        var buttons = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        var add = new Button { Content = "Add mounting plate…", Margin = new Thickness(0, 0, 8, 0) };
        add.SetResourceReference(StyleProperty, "PrimaryButtonStyle");
        buttons.Children.Add(add);
        buttons.Children.Add(new Button { Content = "Close", IsCancel = true });
        form.Children.Add(buttons);
        add.Click += async (_, _) =>
        {
            try
            {
                var dimensions = new MountingPlateDimensions(
                    ParseLength(length, "Plate length"), ParseLength(width, "Plate width"),
                    ParseLength(thickness, "Thickness"), ParseLength(diameter, "Hole diameter"),
                    ParseCount(columns, "Columns"), ParseCount(rows, "Rows"),
                    ParseLength(edgeX, "Lengthwise edge offset"), ParseLength(edgeY, "Widthwise edge offset"));
                await AddPlateAsync(dimensions);
            }
            catch (Exception ex) { status.Text = ex.Message; }
        };
    }

    private static TextBox NumberField(Panel parent, string label, double value)
    {
        var field = new TextBox { Text = value.ToString(CultureInfo.CurrentCulture) };
        AddField(parent, label, field);
        return field;
    }

    private static void AddField(Panel parent, string label, TextBox field)
    {
        AutomationProperties.SetName(field, label);
        parent.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 8, 0, 4) });
        parent.Children.Add(field);
    }

    private static double ParseLength(TextBox field, string label) =>
        double.TryParse(field.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out var value)
            ? value : throw new ArgumentException($"Enter a number for {label}.");

    private static int ParseCount(TextBox field, string label) =>
        int.TryParse(field.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var value)
            ? value : throw new ArgumentException($"Enter a whole number for {label}.");

    private void SaveSource()
    {
        var picker = new SaveFileDialog
        {
            Title = "Save mounting plate FeatureScript",
            Filter = "FeatureScript (*.fs)|*.fs",
            DefaultExt = ".fs",
            FileName = MountingPlateFeatureScript.FileName,
            OverwritePrompt = true
        };
        if (picker.ShowDialog(this) != true) return;
        try
        {
            File.WriteAllText(picker.FileName, MountingPlateFeatureScript.ReadSource());
            status.Text = $"Saved {picker.FileName}.";
        }
        catch (Exception ex) { status.Text = ex.Message; }
    }

    private async Task AddPlateAsync(MountingPlateDimensions dimensions)
    {
        dimensions.Validate();
        var template = ReadStudio(templateUrl.Text);
        var target = ReadStudio(targetUrl.Text);
        var client = connect(target.Document.Host);
        var confirmation = $"Add a mounting plate to this Onshape Part Studio?\n\n{target.BrowserUri()}";
        if (MessageBox.Show(this, confirmation, Title, MessageBoxButton.YesNo, MessageBoxImage.Question,
                MessageBoxResult.No) != MessageBoxResult.Yes)
            return;

        busy = true;
        form.IsEnabled = false;
        status.Text = "Submitting mounting plate…";
        try
        {
            var result = await client.AddMountingPlateAsync(template, target, dimensions);
            status.Text = result.RegenerationStatus == "OK"
                ? $"Onshape reported successful regeneration for feature {result.FeatureId}."
                : $"Feature {result.FeatureId} was submitted. Open the target and check regeneration. Status: {result.RegenerationStatus ?? "unavailable"}.";
        }
        catch (HttpRequestException ex)
        {
            status.Text = $"{ex.Message} Check the target Part Studio before retrying.";
        }
        catch (OperationCanceledException)
        {
            status.Text = "The request timed out. Check the target Part Studio before retrying.";
        }
        finally
        {
            form.IsEnabled = true;
            busy = false;
        }
    }

    private static OnshapeModelReference ReadStudio(string url)
    {
        var document = OnshapeDocument.Parse(url, out var elementId);
        if (elementId is null)
            throw new ArgumentException("Copy the URL with a Part Studio tab open.");
        return new(document, elementId, "Part Studio", OnshapeElementKind.PartStudio);
    }
}
