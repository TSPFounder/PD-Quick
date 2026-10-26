using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DWM.Shared.Integrations;

namespace PDQStudio.Views;

public sealed class SharePointConnectionWindow : Window
{
    public SharePointConnectionSettings? Settings {get;private set;}
    public SharePointConnectionWindow(SharePointConnectionSettings? prior=null)
    {
        Title="Connect SharePoint";Width=720;Height=540;MaxHeight=SystemParameters.WorkArea.Height;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;Background=new SolidColorBrush(Color.FromRgb(25,29,33));Foreground=Brushes.White;FontSize=15;
        var form=new StackPanel{Margin=new Thickness(24),Background=Background};Content=new ScrollViewer{Content=form,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        void Label(string text)=>form.Children.Add(new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,5)});
        Label("Use a Microsoft 365 work/school account. Register a public desktop client with redirect URI http://localhost and delegated User.Read + Sites.Selected. Your administrator must grant that application write access to the chosen site. No client secret is used.");
        Label("Microsoft Entra tenant ID");var tenant=new TextBox{Text=prior?.TenantId??""};form.Children.Add(tenant);
        Label("Application (client) ID");var client=new TextBox{Text=prior?.ClientId??""};form.Children.Add(client);
        Label("SharePoint site URL (not a list or sharing link)");var site=new TextBox{Text=prior?.SiteUrl??"",ToolTip="https://contoso.sharepoint.com/sites/Engineering"};form.Children.Add(site);
        Label("Sign-in opens your normal browser. The app can access only sites explicitly granted to this registration and permitted to your signed-in user.");
        var error=new TextBlock{Foreground=Brushes.Salmon,TextWrapping=TextWrapping.Wrap};form.Children.Add(error);
        var buttons=new WrapPanel{Margin=new Thickness(0,18,0,0)};form.Children.Add(buttons);
        var ok=new Button{Content="Sign in…",Padding=new Thickness(16,8,16,8),Margin=new Thickness(0,0,8,0)};buttons.Children.Add(ok);
        buttons.Children.Add(new Button{Content="Cancel",IsCancel=true,Padding=new Thickness(16,8,16,8)});
        ok.Click+=(_,_)=>
        {
            try{Settings=new(tenant.Text.Trim(),client.Text.Trim(),site.Text.Trim());Settings.Validate();DialogResult=true;}
            catch(ArgumentException ex){error.Text=ex.Message;}
        };
    }
}

public sealed record BacklogTodoistTarget(IntegrationAccount Account,Destination Destination)
{public override string ToString()=>Account.Name+" — "+Destination.Name;}

public sealed class BacklogTodoistTargetWindow : Window
{
    public BacklogTodoistTarget? Selection {get;private set;}
    public BacklogTodoistTargetWindow(SharePointBacklogItem source,IReadOnlyList<BacklogTodoistTarget> choices)
    {
        Title="Publish backlog item to Todoist";Width=760;Height=550;MaxHeight=SystemParameters.WorkArea.Height;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Background=new SolidColorBrush(Color.FromRgb(25,29,33));Foreground=Brushes.White;FontSize=15;
        var panel=new StackPanel{Margin=new Thickness(24),Background=Background};Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        panel.Children.Add(new TextBlock{Text="SharePoint item: "+source.Item.Title+"\nDue: "+source.Item.When,FontSize=18,TextWrapping=TextWrapping.Wrap});
        panel.Children.Add(new TextBox{Text=source.Description,IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=220,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(0,12,0,12)});
        panel.Children.Add(new TextBlock{Text="Todoist account and saved project destination",TextWrapping=TextWrapping.Wrap});
        var selected=new ComboBox{ItemsSource=choices,SelectedIndex=choices.Count>0?0:-1,Margin=new Thickness(0,8,0,8)};panel.Children.Add(selected);
        panel.Children.Add(new TextBlock{Text="Creates one task or reuses this backlog item's recorded task. The Todoist ID and link are saved back to SharePoint. No calendar events or engineering verification changes are made.",TextWrapping=TextWrapping.Wrap});
        var publish=new Button{Content="Publish / finish linking",IsEnabled=choices.Count>0,Padding=new Thickness(14,8,14,8),Margin=new Thickness(0,14,0,0)};panel.Children.Add(publish);
        publish.Click+=(_,_)=>{Selection=(BacklogTodoistTarget)selected.SelectedItem;DialogResult=true;};
    }
}
