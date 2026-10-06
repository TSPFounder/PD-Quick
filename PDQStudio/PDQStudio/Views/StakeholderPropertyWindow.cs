using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PDQStudio.Services;

namespace PDQStudio.Views;

internal sealed class RolePropertyWindow : Window
{
    private readonly string _id;
    private readonly Dictionary<string, TextBox> _inputs = new();
    public StakeholderRoleProperty? SavedRole { get; private set; }

    public RolePropertyWindow(StakeholderRoleProperty? role)
    {
        _id = role?.Id ?? Guid.NewGuid().ToString();
        Title = role is null ? "New Role Property" : "Edit Role Property";
        Width = 620; Height = 570; MinWidth = 460; MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = (Brush)Application.Current.FindResource("DwmShellBrush");
        var panel = NewPanel(Title);
        Add(panel, "Name", "Name", role?.Name ?? "");
        Add(panel, "Role ID", "RoleID", role?.RoleID ?? "");
        Add(panel, "Role Description", "RoleDescription", role?.RoleDescription ?? "", true);
        Add(panel, "Group", "Group", role?.Group ?? SE_Library.Role.RoleGroupEnum.Other.ToString());
        Add(panel, "Developer Role", "DeveloperRole", role?.DeveloperRole ?? SE_Library.Role.DeveloperRoleEnum.Other.ToString());
        panel.Children.Add(Buttons(Save));
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    private void Save()
    {
        if (string.IsNullOrWhiteSpace(Value("Name"))) throw new ArgumentException("Enter a Role Property name.");
        if (!Enum.TryParse<SE_Library.Role.RoleGroupEnum>(Value("Group"), true, out var group) || !Enum.IsDefined(group))
            throw new ArgumentException("Group must be Founder, Supporter, Developer, User, Regulator, or Other.");
        if (!Enum.TryParse<SE_Library.Role.DeveloperRoleEnum>(Value("DeveloperRole"), true, out var developer) || !Enum.IsDefined(developer))
            throw new ArgumentException("Developer Role must be a valid DeveloperRoleEnum value.");
        SavedRole = new(_id, Value("Name"), Value("RoleID"), Value("RoleDescription"), group.ToString(), developer.ToString());
    }

    private string Value(string key) => _inputs[key].Text.Trim();
    private StackPanel NewPanel(string heading)
    {
        var panel = new StackPanel { Margin = new Thickness(24) };
        panel.Children.Add(new TextBlock { Text = heading, FontSize = 22, Foreground = Brushes.White });
        return panel;
    }
    private void Add(Panel panel, string label, string key, string value, bool multiline = false)
    {
        panel.Children.Add(new TextBlock { Text = label, Foreground = Brushes.LightGray, Margin = new Thickness(0, 12, 0, 5) });
        var input = new TextBox { Text = value, AcceptsReturn = multiline, TextWrapping = TextWrapping.Wrap };
        if (multiline) input.MinHeight = 70;
        panel.Children.Add(input); _inputs[key] = input;
    }
    private StackPanel Buttons(Action saveAction)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 18, 0, 0) };
        var save = new Button { Content = "Save", IsDefault = true, Style = (Style)FindResource("PrimaryButtonStyle") };
        save.Click += (_, _) => { try { saveAction(); DialogResult = true; } catch (Exception ex) { MessageBox.Show(this, ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning); } };
        row.Children.Add(save);
        row.Children.Add(new Button { Content = "Cancel", IsCancel = true, Margin = new Thickness(10, 0, 0, 0), Style = (Style)FindResource("GhostButtonStyle") });
        return row;
    }
}

internal sealed class NeedsStatementPropertyWindow : Window
{
    private readonly string _id;
    private readonly Dictionary<string, TextBox> _inputs = new();
    public StakeholderNeedsStatementProperty? SavedNeed { get; private set; }

    public NeedsStatementPropertyWindow(StakeholderNeedsStatementProperty? need)
    {
        _id = need?.Id ?? Guid.NewGuid().ToString();
        Title = need is null ? "New NeedsStatement Property" : "Edit NeedsStatement Property";
        Width = 680; Height = 760; MinWidth = 480; MinHeight = 500;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = (Brush)Application.Current.FindResource("DwmShellBrush");
        var panel = new StackPanel { Margin = new Thickness(24) };
        panel.Children.Add(new TextBlock { Text = Title, FontSize = 22, Foreground = Brushes.White });
        Add(panel, "Name", "Name", need?.Name ?? "");
        Add(panel, "ID", "NeedID", need?.NeedID ?? "");
        Add(panel, "Description", "Description", need?.Description ?? "", true);
        Add(panel, "As A Statements (one per line)", "AsAStatements", need?.AsAStatements ?? "", true);
        Add(panel, "I Need Statements (one per line)", "INeedStatements", need?.INeedStatements ?? "", true);
        Add(panel, "So That Statements (one per line)", "SoThatStatements", need?.SoThatStatements ?? "", true);
        Add(panel, "Is Satisfied", "IsSatisfied", (need?.IsSatisfied ?? false).ToString().ToLowerInvariant());
        Add(panel, "Role Names (one per line)", "RoleNames", need?.RoleNames ?? "", true);
        Add(panel, "Associated Requirement ID", "AssociatedRequirementID", need?.AssociatedRequirementID ?? "");
        Add(panel, "Associated Requirement Title", "AssociatedRequirementTitle", need?.AssociatedRequirementTitle ?? "");
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 18, 0, 0) };
        var save = new Button { Content = "Save", IsDefault = true, Style = (Style)FindResource("PrimaryButtonStyle") };
        save.Click += (_, _) =>
        {
            try
            {
                if (string.IsNullOrWhiteSpace(Value("Name"))) throw new ArgumentException("Enter a NeedsStatement Property name.");
                if (!bool.TryParse(Value("IsSatisfied"), out var satisfied)) throw new ArgumentException("Is Satisfied must be true or false.");
                SavedNeed = new(_id, Value("Name"), Value("NeedID"), Value("Description"), Value("AsAStatements"),
                    Value("INeedStatements"), Value("SoThatStatements"), satisfied, Value("RoleNames"),
                    Value("AssociatedRequirementID"), Value("AssociatedRequirementTitle"));
                DialogResult = true;
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning); }
        };
        buttons.Children.Add(save);
        buttons.Children.Add(new Button { Content = "Cancel", IsCancel = true, Margin = new Thickness(10, 0, 0, 0), Style = (Style)FindResource("GhostButtonStyle") });
        panel.Children.Add(buttons);
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    private void Add(Panel panel, string label, string key, string value, bool multiline = false)
    {
        panel.Children.Add(new TextBlock { Text = label, Foreground = Brushes.LightGray, Margin = new Thickness(0, 12, 0, 5) });
        var input = new TextBox { Text = value, AcceptsReturn = multiline, TextWrapping = TextWrapping.Wrap };
        if (multiline) input.MinHeight = 58;
        panel.Children.Add(input); _inputs[key] = input;
    }
    private string Value(string key) => _inputs[key].Text.Trim();
}
