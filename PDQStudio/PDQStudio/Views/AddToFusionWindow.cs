using System.Windows;
using System.Windows.Controls;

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
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "DwmShellBrush");
        SetResourceReference(ForegroundProperty, "DwmTextBrush");
        var panel=new StackPanel { Margin=new Thickness(24) }; Content=panel;
        panel.Children.Add(new TextBlock { Text="Add to Fusion", FontSize=24, Margin=new Thickness(0,0,0,16) });
        panel.Children.Add(new TextBlock { Text="Selected design: "+design.Model.Name, TextWrapping=TextWrapping.Wrap });
        var parentText=new TextBlock { TextWrapping=TextWrapping.Wrap, Margin=new Thickness(0,8,0,14) };
        panel.Children.Add(parentText);
        panel.Children.Add(new TextBlock { Text="Fusion project" });
        panel.Children.Add(projects);
        var help = new TextBlock { TextWrapping = TextWrapping.Wrap };
        help.SetResourceReference(TextBlock.ForegroundProperty, "DwmMutedBrush");
        panel.Children.Add(help);
        var buttons=new StackPanel { Orientation=Orientation.Horizontal, Margin=new Thickness(0,16,0,0) };
        buttons.Children.Add(add);
        var close=new Button { Content="Close", Padding=new Thickness(16,8,16,8), IsCancel=true };
        close.Click+=(_,_)=>Close();buttons.Children.Add(close);panel.Children.Add(buttons);
        status.SetResourceReference(TextBlock.ForegroundProperty, "DwmErrorBrush");panel.Children.Add(status);
        try
        {
            var store=new FusionProjectStore();
            var available=store.Load(projectId);
            projects.ItemsSource=available;
            placement=new FusionDesignPlacementStore(store.DatabasePath).Load(projectId,design);
            var parentProject = placement.ParentFusionModel?.ProjectId;
            projects.SelectedItem=parentProject is not null
                ? available.FirstOrDefault(project => project.FusionId == parentProject)
                : store.LoadForDesign(projectId,design.Id) ?? store.LoadCurrent(projectId) ?? (available.Count==1?available[0]:null);
            help.Text = placement.IsSubassembly
                ? "Opens the linked parent model and inserts the selected design as a linked subassembly. Save the parent design in Fusion to keep it."
                : placement.ParentFusionModel is { } target
                    ? $"Opens {target.Name}, the linked parent model. Save the Fusion design to keep the component container."
                    : "Open a saved design in this Fusion project first. Save the Fusion design to keep the component container.";
            if (parentProject is not null && projects.SelectedItem is null)
                status.Text = "The parent assembly’s linked Fusion project is unavailable. Check its MyModel link in Edit Design.";
            parentText.Text=placement.HasParent ? "Parent assembly: "+placement.ParentName : "Parent: the root of the active Fusion design";
            if(available.Count==0)status.Text="Create or link a Fusion project first.";
            if (placement.SubassemblyLinkError is { } linkError) status.Text = linkError;
        }
        catch(Exception ex){parentText.Text="Parent assembly could not be determined.";status.Text=ex.Message;}
        add.IsEnabled=CanAdd();
        projects.SelectionChanged+=(_,_)=>add.IsEnabled=CanAdd();
        add.Click+=Add_Click;
        Closing+=(_,e)=>{if(busy)e.Cancel=true;};
    }
    private bool CanAdd() => !busy && placement is { } target && projects.SelectedItem is SavedFusionProject project
        && target.SubassemblyLinkError is null
        && (target.ParentFusionModel is null || target.ParentFusionModel.ProjectId == project.FusionId);

    private async void Add_Click(object sender,RoutedEventArgs e)
    {
        if(!CanAdd() || placement is null)return;
        if(projects.SelectedItem is not SavedFusionProject project){status.Text="Select a Fusion project.";return;}
        busy=true;add.IsEnabled=false;projects.IsEnabled=false;status.SetResourceReference(TextBlock.ForegroundProperty, "DwmMutedBrush");status.Text="Checking the Fusion document and parent assembly…";
        try
        {
            using var runner=new global::Fusion.Scripting.FusionPythonHttpRunner();
            status.Text=await new FusionDesignPlacementService(runner).AddAsync(project.FusionId,placement);
        }
        catch(Exception ex){status.SetResourceReference(TextBlock.ForegroundProperty, "DwmErrorBrush");status.Text=ex.Message;}
        finally{busy=false;add.IsEnabled=CanAdd();projects.IsEnabled=true;}
    }
}
