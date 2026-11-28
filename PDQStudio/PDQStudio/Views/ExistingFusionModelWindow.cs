using System.Windows;
using System.Windows.Controls;
using DWM.Shared.Tooling.Cad;

namespace PDQStudio.Views;

internal sealed class ExistingFusionModelWindow : Window
{
    internal FusionProjectFile? SelectedModel { get; private set; }

    internal ExistingFusionModelWindow(string projectName, string? currentId,
        Func<Task<IReadOnlyList<FusionProjectFile>>> load)
    {
        Title = "Add Existing Fusion Model";
        Width = 660;
        Height = 480;
        MinWidth = 430;
        MinHeight = 330;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "DwmShellBrush");

        var layout = new DockPanel { Margin = new Thickness(24) };
        Content = layout;
        var title = new TextBlock
        {
            Text = projectName, FontSize = 21, FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 10), TextWrapping = TextWrapping.Wrap
        };
        DockPanel.SetDock(title, Dock.Top);
        layout.Children.Add(title);

        var footer = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        DockPanel.SetDock(footer, Dock.Bottom);
        layout.Children.Add(footer);
        var status = new TextBlock { Text = "Loading models from Fusion…", TextWrapping = TextWrapping.Wrap };
        footer.Children.Add(status);
        var buttons = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        footer.Children.Add(buttons);
        var add = new Button
        {
            Content = "Add", IsDefault = true, IsEnabled = false, Margin = new Thickness(0, 0, 8, 0)
        };
        add.SetResourceReference(StyleProperty, "PrimaryButtonStyle");
        buttons.Children.Add(add);
        buttons.Children.Add(new Button { Content = "Cancel", IsCancel = true });

        var search = new TextBox { Margin = new Thickness(0, 0, 0, 8) };
        System.Windows.Automation.AutomationProperties.SetName(search, "Filter Fusion models");
        DockPanel.SetDock(search, Dock.Top);
        layout.Children.Add(search);
        var list = new ListBox { DisplayMemberPath = nameof(ModelChoice.Label) };
        System.Windows.Automation.AutomationProperties.SetName(list, "Fusion project models");
        layout.Children.Add(list);

        ModelChoice[] choices = [];
        void Filter()
        {
            var id = (list.SelectedItem as ModelChoice)?.File.Id ?? currentId;
            var term = search.Text.Trim();
            var visible = choices.Where(item => item.Label.Contains(term, StringComparison.OrdinalIgnoreCase)).ToArray();
            list.ItemsSource = visible;
            list.SelectedItem = visible.FirstOrDefault(item => item.File.Id == id);
            status.Text = visible.Length == 0
                ? "No Fusion models match this selection."
                : $"{visible.Length} Fusion model(s).";
        }

        search.TextChanged += (_, _) => { if (choices.Length != 0) Filter(); };
        list.SelectionChanged += (_, _) => add.IsEnabled = list.SelectedItem is ModelChoice;
        add.Click += (_, _) =>
        {
            if (list.SelectedItem is not ModelChoice item) return;
            SelectedModel = item.File;
            DialogResult = true;
        };

        Loaded += async (_, _) =>
        {
            try
            {
                choices = (await load()).Select(file => new ModelChoice(file)).ToArray();
                if (!IsLoaded) return;
                Filter();
                if (choices.Length == 0) status.Text = "This Fusion project has no saved 3D models.";
            }
            catch (Exception ex) { status.Text = "Could not load Fusion models: " + ex.Message; }
        };
    }

    private sealed record ModelChoice(FusionProjectFile File)
    {
        public string Label => $"{File.Name} — {File.Folder} · {File.Type}";
    }
}
