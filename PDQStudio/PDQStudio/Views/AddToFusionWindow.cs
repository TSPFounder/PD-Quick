using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PDQStudio.Services;

namespace PDQStudio.Views;

public sealed class AddToFusionWindow : Window
{
    private readonly ComboBox projects = new() { DisplayMemberPath = "Name", MinWidth = 380, Margin = new Thickness(0,6,0,14) };
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,12,0,0) };
    private readonly Button add = new() { Content = "Add to Fusion", Padding = new Thickness(16,8,16,8), Margin = new Thickness(0,0,10,0) };
    private FusionDesignPlacement? placement;
    private bool busy;

    public AddToFusionWindow(string projectId, ProjectDesign design)
    {
        Title="Add to Fusion"; Width=650; SizeToContent=SizeToContent.Height; MinHeight=300;
        WindowStartupLocation=WindowStartupLocation.CenterOwner; Background=new SolidColorBrush(Color.FromRgb(27,31,36));
        var panel=new StackPanel { Margin=new Thickness(24) }; Content=panel;
        panel.Children.Add(new TextBlock { Text="Add to Fusion", FontSize=24, Foreground=Brushes.White, Margin=new Thickness(0,0,0,16) });
        panel.Children.Add(new TextBlock { Text="Selected design: "+design.Model.Name, Foreground=Brushes.White, TextWrapping=TextWrapping.Wrap });
        var parentText=new TextBlock { Foreground=Brushes.White, TextWrapping=TextWrapping.Wrap, Margin=new Thickness(0,8,0,14) };
        panel.Children.Add(parentText);
        panel.Children.Add(new TextBlock { Text="Fusion project", Foreground=Brushes.White });
        panel.Children.Add(projects);
        panel.Children.Add(new TextBlock { Text="Open a saved design in this Fusion project. The item is added as a component container; save the Fusion design to keep it.", Foreground=Brushes.LightGray, TextWrapping=TextWrapping.Wrap });
        var buttons=new StackPanel { Orientation=Orientation.Horizontal, Margin=new Thickness(0,16,0,0) };
        buttons.Children.Add(add);
        var close=new Button { Content="Close", Padding=new Thickness(16,8,16,8), IsCancel=true };
        close.Click+=(_,_)=>Close();buttons.Children.Add(close);panel.Children.Add(buttons);
        status.Foreground=Brushes.OrangeRed;panel.Children.Add(status);
        try
        {
            var store=new FusionProjectStore();
            var available=store.Load(projectId);
            projects.ItemsSource=available;
            projects.SelectedItem=store.LoadForDesign(projectId,design.Id) ?? store.LoadCurrent(projectId) ?? (available.Count==1?available[0]:null);
            placement=new FusionDesignPlacementStore(store.DatabasePath).Load(projectId,design);
            parentText.Text=placement.HasParent ? "Parent assembly: "+placement.ParentName : "Parent: the root of the active Fusion design";
            if(available.Count==0)status.Text="Create or link a Fusion project first.";
        }
        catch(Exception ex){parentText.Text="Parent assembly could not be determined.";status.Text=ex.Message;}
        add.IsEnabled=placement is not null && projects.Items.Count>0;
        add.Click+=Add_Click;
        Closing+=(_,e)=>{if(busy)e.Cancel=true;};
    }
    private async void Add_Click(object sender,RoutedEventArgs e)
    {
        if(busy || placement is null)return;
        if(projects.SelectedItem is not SavedFusionProject project){status.Text="Select a Fusion project.";return;}
        busy=true;add.IsEnabled=false;projects.IsEnabled=false;status.Foreground=Brushes.LightGray;status.Text="Checking the active Fusion design and parent assembly…";
        try
        {
            using var runner=new global::Fusion.Scripting.FusionPythonHttpRunner();
            status.Text=await new FusionDesignPlacementService(runner).AddAsync(project.FusionId,placement);
        }
        catch(Exception ex){status.Foreground=Brushes.OrangeRed;status.Text=ex.Message;}
        finally{busy=false;add.IsEnabled=true;projects.IsEnabled=true;}
    }
}
