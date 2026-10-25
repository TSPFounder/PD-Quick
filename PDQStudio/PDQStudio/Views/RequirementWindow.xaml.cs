using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Collections;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Views;
public partial class RequirementWindow : Window
{
    private readonly RequirementsStore _store;
    private readonly string _projectId;
    private readonly string _missionId;
    private readonly RequirementKind _kind;
    private readonly string? _existingId;
    private readonly MissionRequirement? _properties;
    private readonly SystemRequirement? _systemProperties;
    private readonly List<Action> _applyProperties = new();
    public string? SavedRequirementId { get; private set; }

    private void OpenObjectLinkedWork_Click(object sender, RoutedEventArgs e) => LinkedWorkLauncher.Show(this, _projectId, "Requirement", _existingId, TitleInput.Text);
    public RequirementWindow(RequirementsStore store, string projectId, Mission mission,
        RequirementKind kind, string? existingId = null, string? title = null)
    {
        InitializeComponent();
        _store = store; _projectId = projectId; _missionId = mission.MissionID;
        _kind = kind; _existingId = existingId;
        var type = kind == RequirementKind.MissionRequirement ? "Mission Requirement" : "System Requirement";
        Title = Heading.Text = (existingId is null ? "New " : "Edit ") + type;
        MissionLabel.Text = "Mission: " + mission.MissionName;
        IdLabel.Text = existingId is null ? "ID will be assigned when saved." : "ID: " + existingId;
        TitleInput.Text = title ?? "";
        if (kind == RequirementKind.MissionRequirement)
        {
            // Load a detached database copy so Cancel never changes the selected record.
            _properties = existingId is null
                ? new MissionRequirement(Guid.NewGuid().ToString(), title) { MyType = Requirement.RequirementTypeEnum.Mission }
                : store.Load(projectId, mission.MissionID).MissionRequirements.Single(r => r.ID == existingId);
            if (existingId is null) _properties.RequirementId = _properties.ID;
            else TitleInput.Text = _properties.Title ?? "";
        }
        else
        {
            _systemProperties = existingId is null
                ? new SystemRequirement("", title ?? "", "")
                : store.Load(projectId, mission.MissionID).SystemRequirements.Single(r => RequirementsStore.GetRecordId(r) == existingId);
            TitleInput.Text = _systemProperties.Title;
        }
        object model = (object?)_properties ?? _systemProperties!;
        {
            foreach (var property in CadPropertyEditing.Properties(model.GetType()).Where(p => p.Name is not "ID" and not "Title"))
            {
                var value = property.GetValue(model);
                var panel = new StackPanel();
                PropertiesPanel.Children.Add(new Border { Child = panel, BorderBrush = Brushes.SlateGray, BorderThickness = new Thickness(1), Padding = new Thickness(12), Margin = new Thickness(0, 12, 0, 0) });
                var label = System.Text.RegularExpressions.Regex.Replace(property.Name, "(?<=[a-z])(?=[A-Z])", " ");
                panel.Children.Add(new TextBlock { Text = label, Foreground = Brushes.White, FontSize = 18, Margin = new Thickness(0, 0, 0, 8) });
                if (property.Name is "SourceDocument" or "AssociatedSystemRequirements")
                {
                    AddAssociationControls(panel, property.Name == "SourceDocument", label);
                    continue;
                }
                if (CadPropertyEditing.IsScalar(property.PropertyType))
                {
                    if (property.PropertyType.IsEnum)
                    {
                        var input = new ComboBox { ItemsSource = Enum.GetValues(property.PropertyType), SelectedItem = value, IsEnabled = property.SetMethod?.IsPublic == true };
                        panel.Children.Add(input);
                        if (input.IsEnabled) _applyProperties.Add(() => property.SetValue(model, input.SelectedItem));
                    }
                    else
                    {
                        var input = new TextBox { Text = value?.ToString() ?? "", IsReadOnly = property.SetMethod?.IsPublic != true, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, MinHeight = 28, MaxHeight = 120, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
                        panel.Children.Add(input);
                        if (!input.IsReadOnly) _applyProperties.Add(() => property.SetValue(model, CadPropertyEditing.Parse(input.Text, property.PropertyType)));
                    }
                }
                else if (value is IEnumerable items)
                {
                    var rows = new System.Collections.ObjectModel.ObservableCollection<object>(items.Cast<object>());
                    var itemType = property.PropertyType.GetGenericArguments().FirstOrDefault();
                    var list = new ListBox { ItemsSource = rows, DisplayMemberPath = itemType?.GetProperty("Title") is not null ? "Title" : "Name", MinHeight = 90, MaxHeight = 200, Background = Brushes.Transparent, Foreground = Brushes.White };
                    panel.Children.Add(list);
                    var count = new TextBlock { Text = $"{rows.Count} items", Foreground = Brushes.LightGray };
                    panel.Children.Add(count);
                    var buttons = new WrapPanel(); panel.Children.Add(buttons);
                    if (_systemProperties is not null && value is IList collection && property.Name is "DerivedFrom" or "DerivedRequirements" or "AllocatedToLogical" or "AllocatedToPhysical")
                    {
                        var add = new Button { Content = "Add", Style = (Style)FindResource("PrimaryButtonStyle"), Margin = new Thickness(0, 8, 8, 0) };
                        buttons.Children.Add(add);
                        add.Click += (_, _) =>
                        {
                            object draft = property.Name switch {
                                "DerivedFrom" => new UseCase("", new HumanActor("")),
                                "DerivedRequirements" => new SystemRequirement("", "", ""),
                                "AllocatedToLogical" => new LogicalComponent(""),
                                _ => new PhysicalComponent("") };
                            var popup = new RequirementAssociationWindow(draft, "Add — " + label) { Owner = this };
                            if (popup.ShowDialog() != true) return;
                            collection.Add(popup.Value); rows.Add(popup.Value); list.SelectedItem = popup.Value;
                            count.Text = $"{rows.Count} items";
                        };
                    }
                    var open = DetailButton(property.Name, () => list.SelectedItem);
                    open.IsEnabled = false;
                    list.SelectionChanged += (_, _) => open.IsEnabled = list.SelectedItem is not null;
                    buttons.Children.Add(open);
                    if (rows.Count > 0) list.SelectedIndex = 0;
                }
                else
                {
                    panel.Children.Add(new TextBlock { Text = value is null ? "Not set" : value.GetType().Name, Foreground = Brushes.LightGray });
                    var open = DetailButton(property.Name, () => value);
                    open.IsEnabled = value is not null;
                    panel.Children.Add(open);
                }
            }
        }
    }

    private void AddAssociationControls(StackPanel panel, bool document, string label)
    {
        var rows = new System.Collections.ObjectModel.ObservableCollection<object>();
        if (document) { if (_properties!.SourceDocument is { } source) rows.Add(source); }
        else foreach (var requirement in _properties!.AssociatedSystemRequirements) rows.Add(requirement);
        var list = new ListBox { ItemsSource = rows, DisplayMemberPath = "Title", MinHeight = 75, MaxHeight = 200, Background = Brushes.Transparent, Foreground = Brushes.White };
        panel.Children.Add(list);
        var count = new TextBlock { Text = $"{rows.Count} items", Foreground = Brushes.LightGray };
        panel.Children.Add(count);
        var buttons = new WrapPanel(); panel.Children.Add(buttons);
        var add = new Button { Content = "Add", Style = (Style)FindResource("PrimaryButtonStyle"), Margin = new Thickness(0, 8, 8, 0) };
        buttons.Children.Add(add);
        var open = DetailButton(label, () => list.SelectedItem); buttons.Children.Add(open);
        list.SelectionChanged += (_, _) => open.IsEnabled = list.SelectedItem is not null;
        open.IsEnabled = false;
        if (rows.Count > 0) list.SelectedIndex = 0;
        add.Click += (_, _) =>
        {
            var popup = new RequirementAssociationWindow(document) { Owner = this };
            if (popup.ShowDialog() != true) return;
            if (document) { _properties!.SourceDocument = (RequirementsDocument)popup.Value; rows.Clear(); }
            else _properties!.AddSystemRequirement((SystemRequirement)popup.Value);
            rows.Add(popup.Value); list.SelectedItem = popup.Value;
            count.Text = $"{rows.Count} items";
        };
    }

    private Button DetailButton(string name, Func<object?> selected)
    {
        var button = new Button { Content = "Open Selected", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 0), Style = (Style)FindResource("PrimaryButtonStyle") };
        button.Click += (_, _) => { if (selected() is { } item) new MissionPropertyDetailsWindow(name, item) { Owner = this }.ShowDialog(); };
        return button;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            foreach (var apply in _applyProperties) apply();
            if (_systemProperties is not null) _systemProperties.Title = TitleInput.Text;
            SavedRequirementId = _store.Save(_projectId, _missionId, _kind, TitleInput.Text, _existingId, (object?)_properties ?? _systemProperties);
            DialogResult = true;
        }
        catch (Exception ex) { ErrorText.Text = "Could not save requirement: " + ex.Message; }
    }

}
