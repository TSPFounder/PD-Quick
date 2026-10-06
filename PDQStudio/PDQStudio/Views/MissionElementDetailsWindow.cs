using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SE_Library;
using PDQStudio.Services;

namespace PDQStudio.Views;

internal sealed class MissionElementDetailsWindow : Window
{
    private readonly MissionElement.ElementTypeEnum _type;
    private readonly TextBox _name = new();
    private readonly TextBox _description = new() { AcceptsReturn = true, Height = 80, TextWrapping = TextWrapping.Wrap };
    private readonly Dictionary<string, TextBox> _fields = new();
    private readonly Dictionary<string, ComboBox> _selectors = new();
    private sealed record ActorOption(string Id, string Name, string Display);
    public string ElementName => _name.Text.Trim();
    public string ElementDescription => _description.Text;
    private Dictionary<string, string>? _savedDetails;
    public Dictionary<string, string> Details => _savedDetails ?? _fields.ToDictionary(x => x.Key, x => x.Value.Text);

    public MissionElementDetailsWindow(MissionElement.ElementTypeEnum type, string name, string description,
        IReadOnlyDictionary<string, string> details, IReadOnlyList<MissionElementChoice>? actors = null)
    {
        _type = type;
        Title = $"Edit {Display(type.ToString())}";
        Width = 640; Height = 620; MinWidth = 460; MinHeight = 400;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = (Brush)Application.Current.FindResource("DwmShellBrush");
        var panel = new StackPanel { Margin = new Thickness(24) };
        panel.Children.Add(new TextBlock { Text = Title, FontSize = 22, Foreground = Brushes.White });
        AddField(panel, "Name", _name, name);
        AddField(panel, "Description", _description, description);
        if (type == MissionElement.ElementTypeEnum.Stakeholder)
            AddStakeholderProperties(panel, details);
        else foreach (var field in Fields(type))
        {
            if (type == MissionElement.ElementTypeEnum.UseCase && field == "PrimaryActor")
            {
                AddActorSelector(panel, details.TryGetValue(field, out var actor) ? actor : "", actors ?? []);
                continue;
            }
            var input = new TextBox();
            AddField(panel, Display(field), input, details.TryGetValue(field, out var value) ? value : "");
            _fields[field] = input;
        }
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 18, 0, 0) };
        var save = new Button { Content = "Save", IsDefault = true, Style = (Style)FindResource("PrimaryButtonStyle") };
        save.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(_name.Text)) { MessageBox.Show(this, "Enter a name.", Title); return; }
            try
            {
                _savedDetails = _fields.ToDictionary(x => x.Key, x => x.Value.Text);
                foreach (var selector in _selectors)
                    _savedDetails[selector.Key] = (selector.Value.SelectedItem as ActorOption)?.Name ?? "";
                if (_type == MissionElement.ElementTypeEnum.Stakeholder)
                    _savedDetails["SE_Stakeholder"] = Services.MissionsStore.SerializeStakeholder(_savedDetails, _description.Text);
                DialogResult = true;
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Invalid Stakeholder Properties", MessageBoxButton.OK, MessageBoxImage.Warning); }
        };
        buttons.Children.Add(save);
        buttons.Children.Add(new Button { Content = "Cancel", IsCancel = true, Margin = new Thickness(10, 0, 0, 0), Style = (Style)FindResource("GhostButtonStyle") });
        panel.Children.Add(buttons);
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    private void AddActorSelector(Panel panel, string selectedName, IReadOnlyList<MissionElementChoice> actors)
    {
        panel.Children.Add(new TextBlock { Text = "Primary Actor", Foreground = Brushes.LightGray, Margin = new Thickness(0, 12, 0, 5) });
        var options = actors.Select(x => new ActorOption(x.Id, x.Name, $"{x.Name} ({Display(x.Type.ToString())})")).ToList();
        if (!string.IsNullOrWhiteSpace(selectedName) && !options.Any(x => x.Name == selectedName))
            options.Insert(0, new ActorOption("", selectedName, $"{selectedName} (saved value)"));
        var selector = new ComboBox { ItemsSource = options, DisplayMemberPath = nameof(ActorOption.Display) };
        selector.SelectedItem = options.FirstOrDefault(x => x.Name == selectedName);
        panel.Children.Add(selector);
        _selectors["PrimaryActor"] = selector;
        if (options.Count == 0)
            panel.Children.Add(new TextBlock { Text = "No Stakeholder or User mission elements are currently in this project.", Foreground = Brushes.LightGray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 0) });
    }

    private void AddStakeholderProperties(Panel panel, IReadOnlyDictionary<string, string> details)
    {
        var person = NewGroup("SE_Stakeholder / Person properties");
        AddDetail(person, "FirstName", details);
        AddDetail(person, "LastName", details);
        AddDetail(person, "UserName", details);
        AddDetail(person, "ID", details);
        AddDetail(person, "IsAdversary", details, "false");
        AddGroup(panel, person);

        var role = NewGroup("Role properties");
        AddDetail(role, "Role.Name", details);
        AddDetail(role, "Role.RoleID", details);
        AddDetail(role, "Role.RoleDescription", details);
        AddDetail(role, "Role.Group", details, "Other");
        AddDetail(role, "Role.DeveloperRole", details, "Other");
        AddGroup(panel, role);

        var position = NewGroup("MyPosition properties");
        AddDetail(position, "MyPosition.PointID", details);
        AddDetail(position, "MyPosition.MyType", details, "Cartesian");
        AddDetail(position, "MyPosition.X_Value", details, "0");
        AddDetail(position, "MyPosition.Y_Value", details, "0");
        AddDetail(position, "MyPosition.Z_Value_Cartesian", details, "0");
        AddDetail(position, "MyPosition.Longitude", details, "0");
        AddDetail(position, "MyPosition.Latitude", details, "0");
        AddDetail(position, "MyPosition.Altitude", details, "0");
        AddGroup(panel, position);

        var need = NewGroup("NeedsStatement (CurrentNeed) properties");
        AddDetail(need, "CurrentNeed.Name", details);
        AddDetail(need, "CurrentNeed.ID", details);
        AddDetail(need, "CurrentNeed.Description", details, multiline: true);
        AddDetail(need, "CurrentNeed.AsAStatements", details, multiline: true);
        AddDetail(need, "CurrentNeed.INeedStatements", details, multiline: true);
        AddDetail(need, "CurrentNeed.SoThatStatements", details, multiline: true);
        AddDetail(need, "CurrentNeed.IsSatisfied", details, "false");
        AddDetail(need, "CurrentNeed.RoleNames", details, multiline: true);
        AddDetail(need, "CurrentNeed.AssociatedRequirementID", details);
        AddDetail(need, "CurrentNeed.AssociatedRequirementTitle", details);
        AddGroup(panel, need);
    }

    private static StackPanel NewGroup(string title)
    {
        var group = new StackPanel();
        group.Children.Add(new TextBlock { Text = title, Foreground = Brushes.White, FontSize = 17, FontWeight = FontWeights.SemiBold });
        return group;
    }

    private static void AddGroup(Panel parent, UIElement group) => parent.Children.Add(new Border
    {
        Child = group, BorderBrush = Brushes.SlateGray, BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(3), Padding = new Thickness(12), Margin = new Thickness(0, 14, 0, 0)
    });

    private void AddDetail(Panel panel, string key, IReadOnlyDictionary<string, string> details,
        string defaultValue = "", bool multiline = false)
    {
        var input = new TextBox { AcceptsReturn = multiline, TextWrapping = TextWrapping.Wrap };
        if (multiline) input.MinHeight = 55;
        AddField(panel, Display(key[(key.LastIndexOf('.') + 1)..]), input,
            details.TryGetValue(key, out var value) ? value : defaultValue);
        _fields[key] = input;
    }

    private static void AddField(Panel panel, string label, TextBox input, string value)
    {
        panel.Children.Add(new TextBlock { Text = label, Foreground = Brushes.LightGray, Margin = new Thickness(0, 12, 0, 5) });
        input.Text = value; panel.Children.Add(input);
    }

    private static string[] Fields(MissionElement.ElementTypeEnum type) => type switch
    {
        MissionElement.ElementTypeEnum.Stakeholder => [],
        MissionElement.ElementTypeEnum.User => ["Role", "Organization", "Responsibilities"],
        MissionElement.ElementTypeEnum.FoS => ["Purpose", "Scope"],
        MissionElement.ElementTypeEnum.SoS => ["Purpose", "Scope"],
        MissionElement.ElementTypeEnum.SoI => ["Purpose", "Boundary"],
        MissionElement.ElementTypeEnum.Subsystem => ["Function", "ParentSystem"],
        MissionElement.ElementTypeEnum.ConfigurationItem => ["PartNumber", "Version", "Status"],
        MissionElement.ElementTypeEnum.UseCase => ["PrimaryActor", "Preconditions", "Postconditions"],
        MissionElement.ElementTypeEnum.MissionScenario => ["MissionScenarioID", "MissionScenarioName", "Noun", "Action", "ObjectID"],
        MissionElement.ElementTypeEnum.MissionScene => ["ID", "Version", "Location", "StartTime"],
        MissionElement.ElementTypeEnum.MissionStage => ["Sequence", "EntryCriteria", "ExitCriteria"],
        _ => ["Notes"]
    };

    private static string Display(string text) => string.Concat(text.Select((c, i) => i > 0 && char.IsUpper(c) ? " " + c : c.ToString()));
}
