using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Views;

internal sealed class RequirementAssociationWindow : Window
{
    public object Value { get; }
    public RequirementAssociationWindow(bool document) : this(document ? (object)new RequirementsDocument(Guid.NewGuid().ToString()) : new SystemRequirement("", "", ""), document ? "Add Source Document" : "Add System Requirement", document) { }
    public RequirementAssociationWindow(object value, string title, bool document = false)
    {
        Title = title;
        Value = value;
        Width = 620; Height = 680; MinHeight = 400; MinWidth = 420;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = (Brush)Application.Current.FindResource("DwmShellBrush");
        var panel = new StackPanel { Margin = new Thickness(24) };
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        panel.Children.Add(new TextBlock { Text = Title, FontSize = 22, Foreground = Brushes.White });
        panel.Children.Add(new TextBlock { Text = document ? "The mission requirement has one source document. This replaces its current source when you save the mission requirement." : "The new item will be associated when you save the requirement.", TextWrapping = TextWrapping.Wrap, Foreground = Brushes.LightGray, Margin = new Thickness(0, 12, 0, 0) });
        var apply = new List<Action>();
        foreach (var property in CadPropertyEditing.Properties(Value.GetType()).Where(p => (!document || p.DeclaringType == typeof(RequirementsDocument)) && p.SetMethod?.IsPublic == true && CadPropertyEditing.IsScalar(p.PropertyType)))
        {
            panel.Children.Add(new TextBlock { Text = property.Name, Foreground = Brushes.LightGray, Margin = new Thickness(0, 12, 0, 5) });
            if (property.PropertyType.IsEnum)
            {
                var input = new ComboBox { ItemsSource = Enum.GetValues(property.PropertyType), SelectedItem = property.GetValue(Value) };
                panel.Children.Add(input); apply.Add(() => property.SetValue(Value, input.SelectedItem));
            }
            else
            {
                var input = new TextBox { Text = property.GetValue(Value)?.ToString() ?? "", TextWrapping = TextWrapping.Wrap, MinHeight = 28 };
                panel.Children.Add(input); apply.Add(() => property.SetValue(Value, CadPropertyEditing.Parse(input.Text, property.PropertyType)));
                if (document && property.Name == "FilePath")
                {
                    var browse = MakeButton("Browse…");
                    browse.Click += (_, _) => { var picker = new Microsoft.Win32.OpenFileDialog { Title = "Select source document", Filter = "Documents|*.docx;*.doc;*.pdf;*.xlsx;*.xls;*.md;*.txt;*.html|All files|*.*" }; if (picker.ShowDialog(this) == true) input.Text = picker.FileName; };
                    panel.Children.Add(browse);
                }
            }
        }
        if (Value is UseCase useCase)
        {
            panel.Children.Add(new TextBlock { Text = "Primary Actor Name", Foreground = Brushes.LightGray, Margin = new Thickness(0, 12, 0, 5) });
            var actorName = new TextBox(); panel.Children.Add(actorName);
            panel.Children.Add(new TextBlock { Text = "Primary Actor Type", Foreground = Brushes.LightGray, Margin = new Thickness(0, 12, 0, 5) });
            var actorType = new ComboBox { ItemsSource = Enum.GetValues<ActorType>(), SelectedItem = ActorType.Human }; panel.Children.Add(actorType);
            apply.Add(() =>
            {
                if (string.IsNullOrWhiteSpace(actorName.Text)) throw new ArgumentException("Enter a primary actor name.");
                useCase.PrimaryActor = (ActorType)actorType.SelectedItem switch {
                    ActorType.System => new SystemActor(actorName.Text.Trim()),
                    ActorType.ExternalSystem => new ExternalSystemActor(actorName.Text.Trim()),
                    _ => new HumanActor(actorName.Text.Trim()) };
            });
        }
        var error = new TextBlock { Foreground = Brushes.Salmon, TextWrapping = TextWrapping.Wrap };
        var buttons = new WrapPanel();
        var add = MakeButton("Add");
        add.Click += (_, _) =>
        {
            try
            {
                foreach (var setter in apply) setter();
                var caption = Value.GetType().GetProperty("Title")?.GetValue(Value) ?? Value.GetType().GetProperty("Name")?.GetValue(Value);
                if (string.IsNullOrWhiteSpace(caption?.ToString())) throw new ArgumentException("Enter a name or title.");
                DialogResult = true;
            }
            catch (Exception ex) { error.Text = ex.GetBaseException().Message; }
        };
        var cancel = MakeButton("Cancel"); cancel.IsCancel = true;
        buttons.Children.Add(add); buttons.Children.Add(cancel); panel.Children.Add(buttons); panel.Children.Add(error);
    }
    private Button MakeButton(string text) => new() { Content = text, Style = (Style)FindResource("PrimaryButtonStyle"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 8, 0) };
}
