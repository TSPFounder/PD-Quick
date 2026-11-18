using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Data;
using System.Windows.Markup;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Views;
public partial class MissionWindow : Window
{
    private readonly MissionsStore _store;
    private readonly string _projectId;
    private readonly string? _existingId;
    private readonly Mission _mission;
    private ComboBox _currentElement = null!, _currentGoal = null!, _currentRequirement = null!;
    public bool HasElementChanges { get; private set; }
    public string? SavedMissionId { get; private set; }

    private void OpenObjectLinkedWork_Click(object sender, RoutedEventArgs e) => LinkedWorkLauncher.Show(this, _projectId, "Mission", _existingId, NameInput.Text);
    public MissionWindow(MissionsStore store, string projectId, Mission? mission = null)
    {
        InitializeComponent();
        _store = store;
        _projectId = projectId;
        _existingId = mission?.MissionID;
        _mission = mission is null ? new Mission() : store.Load(projectId).Single(m => m.MissionID == mission.MissionID);
        if (mission is not null)
        {
            _mission.MissionRequirements.Clear();
            _mission.MissionRequirements.AddRange(new RequirementsStore(store.DatabasePath).Load(projectId, _mission.MissionID).MissionRequirements);
        }
        mission = _existingId is null ? null : _mission;
        IdInput.Text = mission?.MissionID ?? "Assigned when saved";
        if (mission is not null)
        {
            Title = Heading.Text = "Edit Mission";
            NameInput.Text = mission.MissionName;
            DescriptionInput.Text = mission.Description;
            ThemeInput.Text = mission.Theme;
            NarrativeInput.Text = mission.Narrative;
        }
        _currentElement = AddCollection("Elements", "CurrentElement", _mission.Elements.Cast<object>().ToList(), _mission.CurrentElement, "Name", canAddElements: _existingId is not null);
        _currentGoal = AddCollection("Goals", "CurrentGoal", _mission.Goals.Cast<object>().ToList(), _mission.CurrentGoal, "Name");
        var selectedRequirement = _mission.MissionRequirements.FirstOrDefault(r => r.ID == _mission.CurrentMissionRequirement?.ID) ?? _mission.CurrentMissionRequirement;
        _currentRequirement = AddCollection("MissionRequirements", "CurrentMissionRequirement", _mission.MissionRequirements.Cast<object>().ToList(), selectedRequirement, "Title");
    }

    public void SelectElement(string id)
    {
        _currentElement.SelectedItem = _mission.Elements.FirstOrDefault(x => x.MissionElementID == id);
    }

    private ComboBox AddCollection(string name, string currentName, List<object> items, object? current, string displayProperty, bool canAddElements = false)
    {
        var panel = new StackPanel();
        RelatedProperties.Children.Add(new Border { Child = panel, BorderBrush = Brushes.SlateGray, BorderThickness = new Thickness(1), Padding = new Thickness(12), Margin = new Thickness(0, 16, 0, 0) });
        var heading = new TextBlock { Text = $"{name} ({items.Count})", Foreground = Brushes.White, FontSize = 18 };
        panel.Children.Add(heading);
        ListBox list = name == "Elements" ? CreateElementsList() : new ListBox { DisplayMemberPath = displayProperty };
        list.ItemsSource = items;
        list.MinHeight = 85; list.MaxHeight = 180;
        list.Margin = new Thickness(0, 8, 0, 8);
        list.SetResourceReference(Control.BackgroundProperty, "DwmInputBrush");
        list.SetResourceReference(Control.ForegroundProperty, "DwmTextBrush");
        panel.Children.Add(list);
        var open = new Button { Content = "Open Selected", IsEnabled = false, HorizontalAlignment = HorizontalAlignment.Left, Style = (Style)FindResource("PrimaryButtonStyle") };
        open.Click += (_, _) => { if (list.SelectedItem is { } selected) new MissionPropertyDetailsWindow(name + " — " + (selected.GetType().GetProperty(displayProperty)?.GetValue(selected) ?? "Details"), selected) { Owner = this }.ShowDialog(); };
        list.SelectionChanged += (_, _) => open.IsEnabled = list.SelectedItem is not null;
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        buttons.Children.Add(open);
        panel.Children.Add(buttons);
        if (items.Count > 0) list.SelectedIndex = 0;
        panel.Children.Add(new TextBlock { Text = currentName, Foreground = Brushes.LightGray, Margin = new Thickness(0, 12, 0, 5) });
        var options = new List<object>(items);
        if (current is not null && !options.Contains(current)) options.Add(current);
        var selector = new ComboBox { ItemsSource = options, DisplayMemberPath = displayProperty, SelectedItem = current };
        panel.Children.Add(selector);
        var clear = new Button { Content = "Clear current selection", HorizontalAlignment = HorizontalAlignment.Left, Style = (Style)FindResource("GhostButtonStyle"), Margin = new Thickness(0, 6, 0, 0) };
        clear.Click += (_, _) => selector.SelectedIndex = -1;
        panel.Children.Add(clear);
        if (canAddElements)
        {
            var add = new Button { Content = "Add Element", Style = (Style)FindResource("GhostButtonStyle"), Margin = new Thickness(8, 0, 0, 0) };
            add.Click += (_, _) =>
            {
                try
                {
                    var selectedId = (selector.SelectedItem as MissionElement)?.MissionElementID;
                    var popup = new MissionElementWindow(_store, _projectId, _mission) { Owner = this };
                    popup.ShowDialog();
                    if (!popup.HasChanges) return;
                    HasElementChanges = true;

                    var refreshed = _store.Load(_projectId).Single(m => m.MissionID == _existingId);
                    _mission.Elements.Clear();
                    _mission.Elements.AddRange(refreshed.Elements);
                    foreach (var element in _mission.Elements) element.MyMission = _mission;
                    var elements = _mission.Elements.ToList();
                    heading.Text = $"Elements ({elements.Count})";
                    list.ItemsSource = elements;
                    selector.ItemsSource = elements;
                    selector.SelectedItem = elements.FirstOrDefault(element =>
                        element.MissionElementID == (popup.SavedElement?.MissionElementID ?? selectedId));
                    list.SelectedItem = selector.SelectedItem ?? elements.FirstOrDefault();
                    ErrorText.Text = "";
                }
                catch (Exception ex) { ErrorText.Text = "Could not manage mission elements: " + ex.Message; }
            };
            buttons.Children.Add(add);
        }
        return selector;
    }

    private static ListView CreateElementsList()
    {
        var list = new ListView();
        list.SetResourceReference(Control.ForegroundProperty, "DwmTextBrush");
        list.SetResourceReference(Control.BackgroundProperty, "DwmInputBrush");
        list.ItemContainerStyle = (Style)XamlReader.Parse("""
            <Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="ListViewItem">
              <Setter Property="Foreground" Value="{DynamicResource DwmTextBrush}"/>
              <Setter Property="Background" Value="Transparent"/>
              <Setter Property="HorizontalContentAlignment" Value="Stretch"/>
              <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ListViewItem">
                <Border Background="{TemplateBinding Background}" Padding="4" MinHeight="32">
                  <GridViewRowPresenter Content="{TemplateBinding Content}" Columns="{Binding View.Columns, RelativeSource={RelativeSource AncestorType=ListView}}"/>
                </Border>
                <ControlTemplate.Triggers>
                  <Trigger Property="IsSelected" Value="True"><Setter Property="Background" Value="{DynamicResource DwmSelectionBrush}"/></Trigger>
                  <MultiTrigger><MultiTrigger.Conditions><Condition Property="IsMouseOver" Value="True"/><Condition Property="IsSelected" Value="False"/></MultiTrigger.Conditions><Setter Property="Background" Value="{DynamicResource DwmHoverBrush}"/></MultiTrigger>
                </ControlTemplate.Triggers>
              </ControlTemplate></Setter.Value></Setter>
            </Style>
            """);
        var columns = new GridView
        {
            ColumnHeaderContainerStyle = (Style)XamlReader.Parse("""
                <Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="GridViewColumnHeader">
                  <Setter Property="Foreground" Value="{DynamicResource DwmTextBrush}"/>
                  <Setter Property="Background" Value="{DynamicResource DwmNavBrush}"/>
                  <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="GridViewColumnHeader">
                    <Border Background="{TemplateBinding Background}" Padding="6" BorderBrush="{DynamicResource DwmDividerBrush}" BorderThickness="0 0 1 1"><ContentPresenter/></Border>
                  </ControlTemplate></Setter.Value></Setter>
                </Style>
                """)
        };
        list.View = columns;
        columns.Columns.Add(new GridViewColumn { Header = "Name", DisplayMemberBinding = new Binding(nameof(MissionElement.Name)), Width = 330 });
        columns.Columns.Add(new GridViewColumn { Header = "Element Type", DisplayMemberBinding = new Binding(nameof(MissionElement.MyType)), Width = 180 });
        System.Windows.Automation.AutomationProperties.SetName(list, "Mission elements");
        return list;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            // Use a copy so Cancel and failed saves cannot mutate the selected list item.
            var mission = _mission;
            mission.MissionName = NameInput.Text;
            mission.Description = DescriptionInput.Text;
            mission.Theme = ThemeInput.Text;
            mission.Narrative = NarrativeInput.Text;
            mission.CurrentElement = _currentElement.SelectedItem as MissionElement;
            mission.CurrentGoal = _currentGoal.SelectedItem as MissionGoal;
            mission.CurrentMissionRequirement = _currentRequirement.SelectedItem as MissionRequirement;
            if (_existingId is null) _store.Create(_projectId, mission);
            else _store.Update(_projectId, mission);
            SavedMissionId = mission.MissionID;
            DialogResult = true;
        }
        catch (Exception ex) { ErrorText.Text = "Could not save mission: " + ex.Message; }
    }

}
