using System.Windows;
using System.Windows.Controls;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Views;

public partial class WbsElementPickerWindow : Window
{
    private sealed record LevelChoice(int Level, string Label);
    private IReadOnlyList<ProjectWbsElementChoice> _allElements = Array.Empty<ProjectWbsElementChoice>();
    public WBS_Element? SelectedElement { get; private set; }

    public WbsElementPickerWindow(WbsElementStore store, string projectId)
    {
        InitializeComponent();
        try
        {
            _allElements = store.LoadProjectElements(projectId);
            var levels = _allElements.Select(choice => choice.Element.Level).Where(level => level > 0).Append(3).Distinct().OrderBy(level => level)
                .Select(level => new LevelChoice(level, $"Level {level}")).ToList();
            LevelInput.ItemsSource = levels;
            LevelInput.SelectedItem = levels.Single(choice => choice.Level == 3);
        }
        catch (Exception ex)
        {
            EmptyText.Text = "Could not load project WBS elements: " + ex.Message;
            LevelInput.IsEnabled = false;
        }
    }

    private void LevelInput_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (LevelInput.SelectedItem is not LevelChoice selected) return;
        var rows = _allElements.Where(choice => choice.Element.Level == selected.Level).ToList();
        ElementsList.ItemsSource = rows;
        ElementsList.SelectedItem = rows.FirstOrDefault();
        EmptyText.Text = _allElements.Count == 0
            ? "This project has no WBS elements. Create or open a project WBS and add elements first."
            : $"No project WBS elements are available at level {selected.Level}.";
        EmptyText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ElementsList_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        SelectButton.IsEnabled = ElementsList.SelectedItem is ProjectWbsElementChoice;

    private void Select_Click(object sender, RoutedEventArgs e)
    {
        if (ElementsList.SelectedItem is not ProjectWbsElementChoice selected) return;
        SelectedElement = selected.Element;
        DialogResult = true;
    }
}
