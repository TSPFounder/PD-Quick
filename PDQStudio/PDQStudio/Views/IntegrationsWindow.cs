using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DWM.Shared.Integrations;
using Microsoft.Win32;
using PDQStudio.Services;

namespace PDQStudio.Views;

/// <summary>Explicit, asynchronous productivity actions; no engineering evidence is modified.</summary>
public sealed class IntegrationsWindow : Window
{
    private readonly IntegrationContext context;
    private readonly string? projectId;
    private readonly string projectName;
    private readonly ComboBox provider=new(){ItemsSource=Enum.GetValues<IntegrationProvider>(),SelectedIndex=0,MinWidth=150};
    private readonly ComboBox accounts=new(){MinWidth=280,DisplayMemberPath="DisplayName"};
    private readonly ComboBox destinations=new(){MinWidth=300,DisplayMemberPath="Name"};
    private readonly ComboBox objects=new(){MinWidth=400,IsTextSearchEnabled=true};
    private readonly ListBox links=new(){DisplayMemberPath="",MinHeight=140};
    private readonly ListBox found=new(){MinHeight=140};
    private readonly ListBox queue=new(){MinHeight=130};
    private readonly TextBox query=new(){MinWidth=220};
    private readonly TextBlock status=new(){TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,8)};
    private readonly StackPanel controls=new();
    private readonly Button cancel=new(){Content="Cancel operation",Visibility=Visibility.Collapsed};
    private CancellationTokenSource? operation;
    private Button? prepareSharePoint,publishSharePoint,refreshSharePoint;
    private IntegrationAccount SelectedAccount=>accounts.SelectedItem as IntegrationAccount??throw new InvalidOperationException("Select a connected account.");
    private ObjectReference SelectedObject=>objects.SelectedItem as ObjectReference??throw new InvalidOperationException("Select an engineering object.");
    private Destination SelectedDestination=>destinations.SelectedItem as Destination??throw new InvalidOperationException("Load and select a destination.");
    public IntegrationsWindow(string? projectId=null,string projectName="",ObjectReference? initialObject=null,IntegrationContext? integrationContext=null)
    {
        context=integrationContext??new IntegrationContext();
        this.projectId=projectId;this.projectName=projectName;
        Title=projectId==null?"Integrations":"Linked Work — "+projectName;Width=1120;Height=850;MinWidth=800;MinHeight=560;
        MaxHeight=SystemParameters.WorkArea.Height; WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Background=new SolidColorBrush(Color.FromRgb(25,29,33));Foreground=Brushes.White;FontSize=15;
        var root=new DockPanel{Margin=new Thickness(24),Background=Background};Content=root;
        var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);footer.Children.Add(status);
        var footerButtons=new WrapPanel();footer.Children.Add(footerButtons);footerButtons.Children.Add(cancel);cancel.Click+=(_,_)=>operation?.Cancel();
        var close=Button("Close",()=>{Close();return Task.CompletedTask;});footerButtons.Children.Add(close);root.Children.Add(footer);
        foreach(var list in new[]{links,found,queue}) {list.Background=new SolidColorBrush(Color.FromRgb(34,39,45));list.Foreground=Brushes.White;}
        var scroller=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=controls};root.Children.Add(scroller);
        controls.Children.Add(new TextBlock{Text=Title,FontSize=26,Margin=new Thickness(0,0,0,12)});
        controls.Children.Add(Label("Account connections"));
        var connectionRow=Row();connectionRow.Children.Add(provider);connectionRow.Children.Add(accounts);
        connectionRow.Children.Add(Button("Connect…",Connect));connectionRow.Children.Add(Button("Reconnect…",Reconnect));connectionRow.Children.Add(Button("Test connection",Test));
        connectionRow.Children.Add(Button("Disconnect",Disconnect));controls.Children.Add(connectionRow);
        connectionRow.Children.Add(Button("Onshape…", () =>
        {
            new OnshapeWindow { Owner = this }.ShowDialog();
            return Task.CompletedTask;
        }));
        controls.Children.Add(Help("Todoist: personal API token. Google: Desktop OAuth client JSON. Evernote: browser OAuth. SharePoint: Microsoft 365 desktop-client registration and selected site. Credentials stay in Windows Credential Manager."));
        if(projectId!=null) BuildProjectControls();
        ReloadAccounts();
        provider.SelectionChanged+=(_,_)=>ReloadAccounts();
        accounts.SelectionChanged+=(_,_)=>{destinations.ItemsSource=null;found.ItemsSource=null;ReloadLocal();};
        Closed+=(_,_)=>operation?.Cancel();
        if(projectId!=null)
        {
            var choices=context.Objects(projectId,projectName);objects.ItemsSource=choices;
            objects.SelectedItem=choices.FirstOrDefault(x=>x.ObjectType==initialObject?.ObjectType&&x.ObjectId==initialObject.ObjectId)??choices.First();
        }
        ReloadLocal();
    }
    private void BuildProjectControls()
    {
        controls.Children.Add(Label("Project destination"));var row=Row();row.Children.Add(destinations);
        row.Children.Add(Button("Load destinations",LoadDestinations));row.Children.Add(Button("Save destination",SaveDestination));controls.Children.Add(row);
        prepareSharePoint=Button("Prepare backlog columns…",PrepareSharePoint);row.Children.Add(prepareSharePoint);
        controls.Children.Add(Help("Todoist owns task scheduling; these apps create separate review/test events and do not mirror Todoist tasks into Calendar."));
        controls.Children.Add(Label("Engineering object"));controls.Children.Add(objects);
        var actions=Row();actions.Children.Add(Button("Create…",Create));actions.Children.Add(Button("Refresh linked items",Refresh));
        actions.Children.Add(Button("Export link metadata…",Export));controls.Children.Add(actions);
        controls.Children.Add(Help("Task completion does not verify requirements or pass tests. Select an object to view its links; search results are limited to the selected destination where supported."));
        controls.Children.Add(Label("Linked Work"));links.Height=160;ScrollViewer.SetVerticalScrollBarVisibility(links,ScrollBarVisibility.Visible);controls.Children.Add(links);
        var linkActions=Row();linkActions.Children.Add(Button("Open",Open));linkActions.Children.Add(Button("Unlink",Unlink));controls.Children.Add(linkActions);
        publishSharePoint=Button("Publish to Todoist…",PublishSharePoint);refreshSharePoint=Button("Refresh Todoist backlog status",RefreshSharePoint);
        linkActions.Children.Add(publishSharePoint);linkActions.Children.Add(refreshSharePoint);
        controls.Children.Add(Label("Link Existing"));var search=Row();search.Children.Add(query);search.Children.Add(Button("Search",Search));search.Children.Add(Button("Link selected",LinkSelected));controls.Children.Add(search);
        found.Height=155;ScrollViewer.SetVerticalScrollBarVisibility(found,ScrollBarVisibility.Visible);controls.Children.Add(found);
        controls.Children.Add(Label("Pending operations"));queue.Height=140;ScrollViewer.SetVerticalScrollBarVisibility(queue,ScrollBarVisibility.Visible);controls.Children.Add(queue);
        var pending=Row();pending.Children.Add(Button("Send / retry selected",Send));pending.Children.Add(Button("Reconcile with search result",Reconcile));
        pending.Children.Add(Button("Cancel queued action",CancelPending));controls.Children.Add(pending);
        controls.Children.Add(Help("A Sending or Needs review operation may already exist in the cloud. Search for it and reconcile with the correct result before creating another item. There are no automatic background transmissions."));
        objects.SelectionChanged+=(_,_)=>ReloadLocal();
    }
    private static TextBlock Label(string text)=>new(){Text=text,FontSize=17,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,14,0,6)};
    private static TextBlock Help(string text)=>new(){Text=text,TextWrapping=TextWrapping.Wrap,Opacity=.8,Margin=new Thickness(0,6,0,4)};
    private static WrapPanel Row()=>new(){Margin=new Thickness(0,4,0,4)};
    private Button Button(string text,Func<Task> action)
    {
        var button=new Button{Content=text,Margin=new Thickness(0,0,8,4),Padding=new Thickness(12,7,12,7)};
        button.Click+=async (_,_)=>await Run(action);return button;
    }
    private async Task Run(Func<Task> action)
    {
        if(operation!=null) return;
        operation=new CancellationTokenSource();controls.IsEnabled=false;cancel.Visibility=Visibility.Visible;status.Text="Working…";
        try {await action();if(status.Text=="Working…")status.Text="Done.";}
        catch(OperationCanceledException){status.Text="Operation cancelled. Check the queue if a create request was already sent.";}
        catch(ProviderException e){status.Text=e.Message;}
        catch(Exception e){status.Text=e is System.Net.Http.HttpRequestException?"The service could not be reached. Check the connection and pending operations.":e is JsonException?"The service or selected file returned an unsupported format.":e.Message;}
        finally{operation.Dispose();operation=null;controls.IsEnabled=true;cancel.Visibility=Visibility.Collapsed;ReloadLocal();}
    }
    private CancellationToken Ct=>operation?.Token??CancellationToken.None;
    private void ReloadAccounts(string? id=null)
    {
        foreach(var button in new[]{prepareSharePoint,publishSharePoint,refreshSharePoint})if(button!=null)button.Visibility=(IntegrationProvider)provider.SelectedItem==IntegrationProvider.SharePoint?Visibility.Visible:Visibility.Collapsed;
        var list=context.Store.Accounts().Where(x=>x.Provider==(IntegrationProvider)provider.SelectedItem).ToArray();
        accounts.ItemsSource=list;accounts.SelectedItem=list.FirstOrDefault(x=>x.Id==id)??list.FirstOrDefault(x=>x.Connected)??list.FirstOrDefault();
    }
    private void ReloadLocal()
    {
        if(projectId==null)return;
        var selected=objects.SelectedItem as ObjectReference;
        links.ItemsSource=context.Store.Links(projectId).Where(x=>selected==null||(x.Object.ObjectType==selected.ObjectType&&x.Object.ObjectId==selected.ObjectId)).ToArray();
        queue.ItemsSource=context.Store.Pending(projectId);
    }
    private async Task Connect()
    {
        var kind=(IntegrationProvider)provider.SelectedItem;var staging="connecting/"+Guid.NewGuid().ToString("N");
        try
        {
            Destination identity;
            if(kind==IntegrationProvider.Todoist)
            {
                var token=TokenDialog();if(token==null)return;
                await using var adapter=new TodoistWorkProvider(IntegrationContext.HttpClient,token);
                identity=await adapter.IdentityAsync(Ct);context.Secrets.Write(staging,token);
            }
            else if(kind==IntegrationProvider.GoogleCalendar)
            {
                var dialog=new OpenFileDialog{Title="Select Google Desktop OAuth client JSON",Filter="JSON files|*.json"};if(dialog.ShowDialog(this)!=true)return;
                using var doc=JsonDocument.Parse(await File.ReadAllTextAsync(dialog.FileName,Ct));
                if(!doc.RootElement.TryGetProperty("installed",out var installed))throw new ArgumentException("Use a Google OAuth client registered as a Desktop application.");
                var token=await BrowserAuthorization.ConnectGoogleAsync(IntegrationContext.HttpClient,installed.Text("client_id"),installed.Text("client_secret"),Ct);
                context.Secrets.Write(staging,IntegrationJson.Serialize(token));await using var adapter=new GoogleCalendarWorkProvider(IntegrationContext.HttpClient,context.Secrets,staging);identity=await adapter.IdentityAsync(Ct);
            }
            else if(kind==IntegrationProvider.SharePoint)
            {
                SharePointConnectionSettings? prior=null;
                if(accounts.SelectedItem is IntegrationAccount selected && context.Secrets.Read(context.Key(selected)) is {} saved)prior=IntegrationJson.Read<SharePointConnectionSettings>(saved);
                var dialog=new SharePointConnectionWindow(prior){Owner=this};if(dialog.ShowDialog()!=true)return;
                var auth=new SharePointTokenSource(context.Secrets,staging,dialog.Settings!);
                await auth.GetTokenAsync(true,Ct);context.Secrets.Write(staging,IntegrationJson.Serialize(auth.Settings));
                await using var adapter=new SharePointWorkProvider(IntegrationContext.HttpClient,auth);identity=await adapter.IdentityAsync(Ct);
            }
            else
            {
                await using var adapter=new EvernoteWorkProvider(context.Secrets,staging,IntegrationContext.AppId+" "+DateTime.Now.ToString("g"),true);
                identity=await adapter.IdentityAsync(Ct);await adapter.DestinationsAsync(Ct);
            }
            if(string.IsNullOrEmpty(identity.Id))throw new InvalidOperationException("The provider did not return an account identity.");
            var account=context.Store.SaveAccount(kind,identity);
            try
            {
                var value=context.Secrets.Read(staging)??throw new InvalidOperationException("Authorization did not return a credential. Connect again.");context.Secrets.Write(context.Key(account),value);
                var redirect=context.Secrets.Read(staging+"/redirect");if(redirect!=null)context.Secrets.Write(context.Key(account)+"/redirect",redirect);
                var msal=context.Secrets.Read(staging+"/msal");if(msal!=null)context.Secrets.Write(context.Key(account)+"/msal",msal);
            }
            catch {context.Store.Disconnect(account.Id);throw;}
            ReloadAccounts(account.Id);status.Text="Connected: "+account.Name+". Load destinations to select this project's destination.";
        }
        finally{context.Secrets.Delete(staging);context.Secrets.Delete(staging+"/redirect");context.Secrets.Delete(staging+"/msal");}
    }
    private string? TokenDialog()
    {
        var window=new Window{Title="Connect Todoist",Owner=this,Width=550,Height=245,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize};
        var panel=new StackPanel{Margin=new Thickness(20)};window.Content=panel;
        panel.Children.Add(new TextBlock{Text="Paste your Todoist personal API token. It will be protected in Windows Credential Manager.",TextWrapping=TextWrapping.Wrap});
        var password=new PasswordBox{Margin=new Thickness(0,14,0,14)};panel.Children.Add(password);
        var save=new Button{Content="Connect",IsDefault=true};panel.Children.Add(save);save.Click+=(_,_)=>{if(!string.IsNullOrWhiteSpace(password.Password))window.DialogResult=true;};
        return window.ShowDialog()==true?password.Password.Trim():null;
    }
    private async Task Test()
    {await using var adapter=context.Provider(SelectedAccount);var identity=await adapter.IdentityAsync(Ct);status.Text="Connection works: "+identity.Name;}
    private async Task Reconnect()
    {
        var account=SelectedAccount;
        if(account.Provider!=IntegrationProvider.Evernote) {await Connect();return;}
        if(MessageBox.Show(this,"Sign in to the SAME Evernote account used by this connection. Evernote MCP does not expose a verified account ID. Existing links and notebook destinations will be retained. Continue?","Reconnect Evernote",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        await using var adapter=new EvernoteWorkProvider(context.Secrets,context.Key(account),account.Name,true);
        await adapter.IdentityAsync(Ct);await adapter.DestinationsAsync(Ct);
        context.Store.SaveAccount(account.Provider,new(account.RemoteId,account.Name));ReloadAccounts(account.Id);
        status.Text="Reconnected. Paused operations remain paused; review them before making another submission.";
    }
    private Task Disconnect()
    {
        var account=SelectedAccount;
        if(MessageBox.Show(this,"Disconnect "+account.Name+"? Credentials will be removed and queued transmissions paused. Cloud items and local links are retained.","Disconnect account",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes)
        {context.Disconnect(account);ReloadAccounts(account.Id);status.Text="Disconnected. Existing cloud items are retained.";}return Task.CompletedTask;
    }
    private async Task LoadDestinations()
    {
        var account=SelectedAccount;await using var adapter=context.Provider(account);var list=await adapter.DestinationsAsync(Ct);
        destinations.ItemsSource=list;var saved=context.Store.LoadDestination(projectId!,account.Id);destinations.SelectedItem=list.FirstOrDefault(x=>x.Id==saved?.Id)??list.FirstOrDefault();
        status.Text=$"Loaded {list.Count} destinations for {account.Name}.";
    }
    private Task SaveDestination(){context.Store.SaveDestination(projectId!,SelectedAccount.Id,SelectedDestination);status.Text="Project destination saved.";return Task.CompletedTask;}
    private async Task PrepareSharePoint()
    {
        var account=SelectedAccount;var destination=SelectedDestination;
        if(account.Provider!=IntegrationProvider.SharePoint)throw new InvalidOperationException("Select a SharePoint account and list.");
        if(MessageBox.Show(this,"Add the missing backlog columns to '"+destination.Name+"' for "+account.Name+"? These include description, status, priority, due date, engineering IDs, a unique operation ID, and Todoist IDs. Existing column types or values will not be overwritten.","Prepare SharePoint backlog",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        await using var adapter=context.Provider(account);await ((SharePointWorkProvider)adapter).PrepareBacklogColumnsAsync(destination.Id,Ct);status.Text="Backlog columns are ready.";
    }
    private ExternalLink SelectedSharePointLink=>links.SelectedItem is ExternalLink link&&link.Provider==IntegrationProvider.SharePoint?link:throw new InvalidOperationException("Select a linked SharePoint backlog item.");
    private IntegrationAccount AccountById(string id)=>context.Store.Accounts().SingleOrDefault(x=>x.Id==id&&x.Connected)??throw new InvalidOperationException("Reconnect the item's account before continuing.");
    private async Task PublishSharePoint()
    {
        var source=SelectedSharePointLink;await using var sharepoint=context.Provider(AccountById(source.AccountId));
        var current=await ((SharePointWorkProvider)sharepoint).GetBacklogAsync(source.Item.ContainerId,source.Item.Id,Ct);
        var choices=context.Store.Accounts().Where(x=>x.Provider==IntegrationProvider.Todoist&&x.Connected)
            .Select(x=>new {Account=x,Destination=context.Store.LoadDestination(projectId!,x.Id)}).Where(x=>x.Destination!=null)
            .Select(x=>new BacklogTodoistTarget(x.Account,x.Destination!)).ToArray();
        if(choices.Length==0)throw new InvalidOperationException("Connect Todoist and save a Todoist project destination in Linked Work first.");
        var dialog=new BacklogTodoistTargetWindow(current,choices){Owner=this};if(dialog.ShowDialog()!=true)return;
        var target=dialog.Selection!;await using var todoist=context.Provider(target.Account);
        await new SharePointBacklogSync(context.Store).PublishAsync(source,target.Account,target.Destination,(SharePointWorkProvider)sharepoint,todoist,Ct,current.Item.Version);
        status.Text="Todoist task published and its link saved to SharePoint.";
    }
    private async Task RefreshSharePoint()
    {
        var source=SelectedSharePointLink;var publication=context.Store.Publication(source)??throw new InvalidOperationException("Publish this backlog item to Todoist first.");
        await using var sharepoint=context.Provider(AccountById(source.AccountId));await using var todoist=context.Provider(AccountById(publication.TodoistAccountId));
        await new SharePointBacklogSync(context.Store).RefreshCompletionAsync(source,(SharePointWorkProvider)sharepoint,todoist,Ct);
        status.Text="SharePoint backlog status refreshed from Todoist. Engineering verification was not changed.";
    }
    private async Task Create()
    {
        var account=SelectedAccount;var obj=SelectedObject;var destination=SelectedDestination;
        if(!context.Objects(projectId!,projectName).Any(x=>x.ObjectType==obj.ObjectType&&x.ObjectId==obj.ObjectId))throw new InvalidOperationException("This object is no longer part of the project. Close and reopen Linked Work.");
        var dialog=new CreateLinkedWorkWindow(account,obj,destination){Owner=this};if(dialog.ShowDialog()!=true)return;
        var pending=context.Store.Queue(obj,account,dialog.Work!);
        if(dialog.QueueOnly){status.Text="Queued locally. Select the action and Send when ready.";return;}
        await using var adapter=context.Provider(account);await new WorkCoordinator(context.Store).SendAsync(pending,adapter,Ct);status.Text="Created and linked.";
    }
    private async Task Search()
    {await using var adapter=context.Provider(SelectedAccount);found.ItemsSource=await adapter.SearchAsync(SelectedDestination.Id,query.Text.Trim(),Ct);status.Text="Select a result to link or reconcile.";}
    private Task LinkSelected()
    {
        var item=found.SelectedItem as RemoteItem??throw new InvalidOperationException("Select a search result.");
        context.Store.Link(new(Guid.NewGuid().ToString("N"),SelectedObject,SelectedAccount.Id,SelectedAccount.Provider,item,DateTimeOffset.UtcNow));status.Text="Existing item linked.";return Task.CompletedTask;
    }
    private async Task Refresh()
    {
        var all=context.Store.Links(projectId!);var count=0;var errors=new List<string>();
        foreach(var link in all)
        {
            var account=context.Store.Accounts().FirstOrDefault(x=>x.Id==link.AccountId&&x.Connected);if(account==null)continue;
            try
            {
                await using var adapter=context.Provider(account);var item=await adapter.GetAsync(link.Item.ContainerId,link.Item.Id,Ct);
                context.Store.Link(link with{Item=item,RefreshedUtc=DateTimeOffset.UtcNow});count++;
            }
            catch(ProviderException e){errors.Add(e.Message);}
        }
        status.Text=$"Refreshed {count} linked items. "+string.Join(" ",errors.Distinct());
    }
    private Task Open()
    {
        var link=links.SelectedItem as ExternalLink??throw new InvalidOperationException("Select a linked item.");
        if(!Uri.TryCreate(link.Item.Url,UriKind.Absolute,out var uri)||uri.Scheme!="https"||!AllowedHost(uri.Host,link.Provider))throw new InvalidOperationException("This provider returned no trusted web link.");
        if(link.Provider==IntegrationProvider.SharePoint)
        {
            var settings=IntegrationJson.Read<SharePointConnectionSettings>(context.Secrets.Read(context.Key(AccountById(link.AccountId)))??throw new InvalidOperationException("Reconnect SharePoint."));
            if(!uri.Host.Equals(SharePointWorkProvider.ValidateSiteUrl(settings.SiteUrl).Host,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("This link points outside the connected SharePoint tenant.");
        }
        Process.Start(new ProcessStartInfo(uri.AbsoluteUri){UseShellExecute=true});return Task.CompletedTask;
    }
    public static bool AllowedHost(string host,IntegrationProvider provider)=>provider switch
    {IntegrationProvider.Todoist=>host is "todoist.com" or "app.todoist.com",IntegrationProvider.GoogleCalendar=>host is "www.google.com" or "calendar.google.com",IntegrationProvider.Evernote=>host is "www.evernote.com" or "evernote.com",IntegrationProvider.SharePoint=>host.EndsWith(".sharepoint.com",StringComparison.OrdinalIgnoreCase),_=>false};
    private Task Unlink()
    {
        var link=links.SelectedItem as ExternalLink??throw new InvalidOperationException("Select a linked item.");
        if(MessageBox.Show(this,"Unlink '"+link.Item.Title+"'? The remote item will remain.","Confirm unlink",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes)context.Store.Unlink(link.Id);return Task.CompletedTask;
    }
    private async Task Send()
    {
        var pending=queue.SelectedItem as PendingWork??throw new InvalidOperationException("Select a queued action.");
        if(!context.Objects(projectId!,projectName).Any(x=>x.ObjectType==pending.Object.ObjectType&&x.ObjectId==pending.Object.ObjectId))throw new InvalidOperationException("This object is no longer part of the project. Cancel the pending action; nothing was sent.");
        if(pending.State!="Queued")throw new InvalidOperationException("This operation needs review or is paused. Search for its remote result and reconcile, or cancel it explicitly.");
        if(context.Store.PublicationByOperation(pending.Id) is {} publication)
        {
            await using var sharepoint=context.Provider(AccountById(publication.Source.AccountId));await using var todoist=context.Provider(AccountById(publication.TodoistAccountId));
            await new SharePointBacklogSync(context.Store).PublishAsync(publication.Source,AccountById(publication.TodoistAccountId),new(publication.TodoistContainerId,"Saved Todoist destination"),(SharePointWorkProvider)sharepoint,todoist,Ct);
            status.Text="Todoist task published and linked to the SharePoint backlog.";return;
        }
        var account=context.Store.Accounts().Single(x=>x.Id==pending.AccountId);await using var adapter=context.Provider(account);
        await new WorkCoordinator(context.Store).SendAsync(pending,adapter,Ct);status.Text="Created and linked.";
    }
    private Task Reconcile()
    {
        var pending=queue.SelectedItem as PendingWork??throw new InvalidOperationException("Select a pending action.");
        var item=found.SelectedItem as RemoteItem??throw new InvalidOperationException("Search for and select the remote item first.");
        if(pending.AccountId!=SelectedAccount.Id||pending.Provider!=SelectedAccount.Provider)throw new InvalidOperationException("Search in the same account as the queued operation.");
        if(MessageBox.Show(this,$"Resolve '{pending.Work.Title}' using '{item.Title}'? This links the result to {pending.Object.Name} and completes the pending operation.","Confirm reconciliation",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes)
            context.Store.Complete(pending,item);return Task.CompletedTask;
    }
    private Task CancelPending()
    {
        var pending=queue.SelectedItem as PendingWork??throw new InvalidOperationException("Select a pending action.");
        if(MessageBox.Show(this,"Cancel this local action? Any cloud item already created will remain.","Confirm cancellation",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes)
            context.Store.SavePending(pending with {State="Cancelled"});return Task.CompletedTask;
    }
    private async Task Export()
    {
        var dialog=new SaveFileDialog{Title="Export link metadata (no credentials)",Filter="JSON files|*.json",FileName="linked-work.json"};
        if(dialog.ShowDialog(this)==true)await File.WriteAllTextAsync(dialog.FileName,context.Store.ExportLinks(projectId!),Ct);
    }
}
