using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Collections.ObjectModel;
using Newtonsoft.Json;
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
    private readonly StakeholderPropertyStore? _propertyStore;
    private readonly string? _projectId;
    private readonly string? _stakeholderElementId;
    private readonly ObservableCollection<StakeholderRoleProperty> _roles = new();
    private readonly ObservableCollection<StakeholderNeedsStatementProperty> _needs = new();
    private sealed record ActorOption(string Id, string Name, string Display);
    public string ElementName => _name.Text.Trim();
    public string ElementDescription => _description.Text;
    private Dictionary<string, string>? _savedDetails;
    public Dictionary<string, string> Details => _savedDetails ?? _fields.ToDictionary(x => x.Key, x => x.Value.Text);
    public IReadOnlyList<StakeholderRoleProperty> StakeholderRoles => _roles.ToList();
    public IReadOnlyList<StakeholderNeedsStatementProperty> StakeholderNeeds => _needs.ToList();

    public MissionElementDetailsWindow(MissionElement.ElementTypeEnum type, string name, string description,
        IReadOnlyDictionary<string, string> details, IReadOnlyList<MissionElementChoice>? actors = null,
        StakeholderPropertyStore? propertyStore = null, string? projectId = null, string? stakeholderElementId = null)
    {
        _type = type;
        _propertyStore = propertyStore;
        _projectId = projectId;
        _stakeholderElementId = stakeholderElementId;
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
        else if (type == MissionElement.ElementTypeEnum.UseCase)
            AddUseCaseProperties(panel, details, actors ?? []);
        else foreach (var field in Fields(type))
        {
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
                if (_type == MissionElement.ElementTypeEnum.UseCase)
                    _fields["SysML.LastUpdatedOn"].Text = DateTimeOffset.UtcNow.ToString("O");
                _savedDetails = _fields.ToDictionary(x => x.Key, x => x.Value.Text);
                foreach (var selector in _selectors)
                    _savedDetails[selector.Key] = (selector.Value.SelectedItem as ActorOption)?.Name ?? "";
                if (_type == MissionElement.ElementTypeEnum.Stakeholder)
                {
                    _savedDetails["StakeholderRoles"] = JsonConvert.SerializeObject(_roles);
                    _savedDetails["StakeholderNeeds"] = JsonConvert.SerializeObject(_needs);
                    _savedDetails["SE_Stakeholder"] = Services.MissionsStore.SerializeStakeholder(_savedDetails, _description.Text);
                }
                DialogResult = true;
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Invalid Element Properties", MessageBoxButton.OK, MessageBoxImage.Warning); }
        };
        buttons.Children.Add(save);
        buttons.Children.Add(new Button { Content = "Cancel", IsCancel = true, Margin = new Thickness(10, 0, 0, 0), Style = (Style)FindResource("GhostButtonStyle") });
        panel.Children.Add(buttons);
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    private void AddUseCaseProperties(Panel panel, IReadOnlyDictionary<string, string> details,
        IReadOnlyList<MissionElementChoice> actors)
    {
        var properties = NewGroup("SysML_UseCase Properties");
        AddUseCaseDetail(properties, "SysML.Id", "Id", details, Guid.NewGuid().ToString(), readOnly: true);
        var now = DateTimeOffset.UtcNow.ToString("O");
        AddUseCaseDetail(properties, "SysML.CreatedOn", "Created On", details, now, readOnly: true);
        AddUseCaseDetail(properties, "SysML.LastUpdatedOn", "Last Updated On", details, now, readOnly: true);
        AddUseCaseDetail(properties, "SysML.Tags", "Tags (one per line)", details, multiline: true);

        var metadata = AddUseCaseDetail(properties, "SysML.Metadata", "Metadata (one key=value pair per line)",
            details, multiline: true);
        var readOnlyMetadata = new TextBox
        {
            IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
            MinHeight = 55, Text = metadata.Text
        };
        AddField(properties, "Read Only Metadata", readOnlyMetadata, metadata.Text);
        metadata.TextChanged += (_, _) => readOnlyMetadata.Text = metadata.Text;

        AddUseCaseDetail(properties, "SysML.Steps", "Steps (one description per line; order sets the step number)",
            details, multiline: true);
        AddUseCaseDetail(properties, "SysML.AssociatedRequirements",
            "Associated Requirements (one ID | Name | Text entry per line)", details, multiline: true);
        AddGroup(panel, properties);

        var context = NewGroup("Mission Use Case Context");
        AddActorSelector(context, details.TryGetValue("PrimaryActor", out var actor) ? actor : "", actors);
        AddDetail(context, "Preconditions", details, multiline: true);
        AddDetail(context, "Postconditions", details, multiline: true);
        AddGroup(panel, context);
    }

    private TextBox AddUseCaseDetail(Panel panel, string key, string label,
        IReadOnlyDictionary<string, string> details, string defaultValue = "",
        bool multiline = false, bool readOnly = false)
    {
        var input = new TextBox
        {
            AcceptsReturn = multiline, TextWrapping = TextWrapping.Wrap,
            IsReadOnly = readOnly
        };
        if (multiline) input.MinHeight = 55;
        AddField(panel, label, input, details.TryGetValue(key, out var value) ? value : defaultValue);
        _fields[key] = input;
        return input;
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

        LoadStakeholderCollections(details);
        AddRoleProperties(panel);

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

        AddNeedsStatementProperties(panel);
    }

    private bool CanPersistProperties => _propertyStore is not null &&
        !string.IsNullOrWhiteSpace(_projectId) && !string.IsNullOrWhiteSpace(_stakeholderElementId);

    private void LoadStakeholderCollections(IReadOnlyDictionary<string, string> details)
    {
        var roles = CanPersistProperties ? _propertyStore!.LoadRoles(_projectId!, _stakeholderElementId!) : [];
        var needs = CanPersistProperties ? _propertyStore!.LoadNeeds(_projectId!, _stakeholderElementId!) : [];
        if (roles.Count == 0 && details.TryGetValue("StakeholderRoles", out var rolesJson))
            roles = JsonConvert.DeserializeObject<List<StakeholderRoleProperty>>(rolesJson) ?? [];
        if (needs.Count == 0 && details.TryGetValue("StakeholderNeeds", out var needsJson))
            needs = JsonConvert.DeserializeObject<List<StakeholderNeedsStatementProperty>>(needsJson) ?? [];
        if (roles.Count == 0 && details.TryGetValue("Role.Name", out var roleName) && !string.IsNullOrWhiteSpace(roleName))
            roles = [new StakeholderRoleProperty(Guid.NewGuid().ToString(), roleName,
                Get(details, "Role.RoleID"), Get(details, "Role.RoleDescription"),
                Get(details, "Role.Group", "Other"), Get(details, "Role.DeveloperRole", "Other"))];
        if (needs.Count == 0 && details.Any(x => x.Key.StartsWith("CurrentNeed.", StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(x.Value)))
            needs = [new StakeholderNeedsStatementProperty(Guid.NewGuid().ToString(), Get(details, "CurrentNeed.Name"),
                Get(details, "CurrentNeed.ID"), Get(details, "CurrentNeed.Description"), Get(details, "CurrentNeed.AsAStatements"),
                Get(details, "CurrentNeed.INeedStatements"), Get(details, "CurrentNeed.SoThatStatements"),
                bool.TryParse(Get(details, "CurrentNeed.IsSatisfied"), out var satisfied) && satisfied,
                Get(details, "CurrentNeed.RoleNames"), Get(details, "CurrentNeed.AssociatedRequirementID"),
                Get(details, "CurrentNeed.AssociatedRequirementTitle"))];
        foreach (var role in roles) _roles.Add(role);
        foreach (var need in needs) _needs.Add(need);
    }

    private void AddRoleProperties(Panel panel)
    {
        var group = NewGroup("Role Properties");
        var list = new ListBox { Height = 125, ItemsSource = _roles, DisplayMemberPath = nameof(StakeholderRoleProperty.Display), Margin = new Thickness(0, 10, 0, 0) };
        group.Children.Add(list);
        group.Children.Add(CollectionButtons(
            () => EditRole(null, list),
            () => { if (list.SelectedItem is StakeholderRoleProperty role) EditRole(role, list); else ShowSelection("Role Property"); },
            () => RemoveRole(list)));
        AddGroup(panel, group);
    }

    private void AddNeedsStatementProperties(Panel panel)
    {
        var group = NewGroup("NeedsStatement Property");
        var list = new ListBox { Height = 125, ItemsSource = _needs, DisplayMemberPath = nameof(StakeholderNeedsStatementProperty.Display), Margin = new Thickness(0, 10, 0, 0) };
        group.Children.Add(list);
        group.Children.Add(CollectionButtons(
            () => EditNeed(null, list),
            () => { if (list.SelectedItem is StakeholderNeedsStatementProperty need) EditNeed(need, list); else ShowSelection("NeedsStatement Property"); },
            () => RemoveNeed(list)));
        AddGroup(panel, group);
    }

    private StackPanel CollectionButtons(Action add, Action edit, Action remove)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
        foreach (var item in new[] { ("New", add), ("Edit", edit), ("Remove", remove) })
        {
            var button = new Button { Content = item.Item1, Margin = new Thickness(0, 0, 10, 0), Style = (Style)FindResource(item.Item1 == "New" ? "PrimaryButtonStyle" : "GhostButtonStyle") };
            button.Click += (_, _) => { try { item.Item2(); } catch (Exception ex) { MessageBox.Show(this, ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning); } };
            row.Children.Add(button);
        }
        return row;
    }

    private void EditRole(StakeholderRoleProperty? existing, ListBox list)
    {
        var popup = new RolePropertyWindow(existing) { Owner = this };
        if (popup.ShowDialog() != true || popup.SavedRole is not { } saved) return;
        if (CanPersistProperties) _propertyStore!.SaveRole(_projectId!, _stakeholderElementId!, saved);
        Replace(_roles, existing, saved); list.SelectedItem = saved;
    }

    private void EditNeed(StakeholderNeedsStatementProperty? existing, ListBox list)
    {
        var popup = new NeedsStatementPropertyWindow(existing) { Owner = this };
        if (popup.ShowDialog() != true || popup.SavedNeed is not { } saved) return;
        if (CanPersistProperties) _propertyStore!.SaveNeed(_projectId!, _stakeholderElementId!, saved);
        Replace(_needs, existing, saved); list.SelectedItem = saved;
    }

    private void RemoveRole(ListBox list)
    {
        if (list.SelectedItem is not StakeholderRoleProperty selected) { ShowSelection("Role Property"); return; }
        if (!ConfirmRemove(selected.Name, "Role Property")) return;
        if (CanPersistProperties && !_propertyStore!.RemoveRole(_projectId!, _stakeholderElementId!, selected.Id))
            throw new InvalidOperationException("The selected Role Property no longer exists.");
        _roles.Remove(selected);
    }

    private void RemoveNeed(ListBox list)
    {
        if (list.SelectedItem is not StakeholderNeedsStatementProperty selected) { ShowSelection("NeedsStatement Property"); return; }
        if (!ConfirmRemove(selected.Name, "NeedsStatement Property")) return;
        if (CanPersistProperties && !_propertyStore!.RemoveNeed(_projectId!, _stakeholderElementId!, selected.Id))
            throw new InvalidOperationException("The selected NeedsStatement Property no longer exists.");
        _needs.Remove(selected);
    }

    private bool ConfirmRemove(string name, string kind) => MessageBox.Show(this,
        $"Remove {kind} '{name}' from this Stakeholder? Its database record and JSON file will be deleted.",
        "Confirm Remove", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;

    private void ShowSelection(string kind) => MessageBox.Show(this, $"Select a {kind} first.", Title);
    private static void Replace<T>(ObservableCollection<T> items, T? existing, T saved) where T : class
    {
        if (existing is null) items.Add(saved); else items[items.IndexOf(existing)] = saved;
    }
    private static string Get(IReadOnlyDictionary<string, string> details, string key, string defaultValue = "") =>
        details.TryGetValue(key, out var value) ? value : defaultValue;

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
        MissionElement.ElementTypeEnum.UseCase => [],
        MissionElement.ElementTypeEnum.MissionScenario => ["MissionScenarioID", "MissionScenarioName", "Noun", "Action", "ObjectID"],
        MissionElement.ElementTypeEnum.MissionScene => ["ID", "Version", "Location", "StartTime"],
        MissionElement.ElementTypeEnum.MissionStage => ["Sequence", "EntryCriteria", "ExitCriteria"],
        _ => ["Notes"]
    };

    private static string Display(string text) => string.Concat(text.Select((c, i) => i > 0 && char.IsUpper(c) ? " " + c : c.ToString()));
}
