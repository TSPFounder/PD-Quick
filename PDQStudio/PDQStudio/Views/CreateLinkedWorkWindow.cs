using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using DWM.Shared.Integrations;

namespace PDQStudio.Views;

public sealed class CreateLinkedWorkWindow : Window
{
    public CreateWork? Work {get;private set;}
    public bool QueueOnly {get;private set;}
    public CreateLinkedWorkWindow(IntegrationAccount account,ObjectReference obj,Destination destination)
    {
        Title=account.Provider switch {IntegrationProvider.Todoist=>"Create Todoist Task",IntegrationProvider.GoogleCalendar=>"Schedule Event",IntegrationProvider.SharePoint=>"Create SharePoint Backlog Item",_=>"Create Evernote Note"};
        Width=750;Height=750;MaxHeight=SystemParameters.WorkArea.Height;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(25,29,33));Foreground=System.Windows.Media.Brushes.White;FontSize=15;
        var root=new DockPanel{Margin=new Thickness(22),Background=Background};Content=root;
        var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
        var error=new TextBlock{TextWrapping=TextWrapping.Wrap,Foreground=System.Windows.Media.Brushes.Firebrick};footer.Children.Add(error);
        var actions=new WrapPanel();footer.Children.Add(actions);
        var form=new StackPanel();root.Children.Add(new ScrollViewer{Content=form,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        void Label(string text)=>form.Children.Add(new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,5)});
        Label($"Account: {account.Name}\nDestination: {destination.Name}\nObject: {obj}");
        Label("Title");var title=new TextBox{Text=obj.Name};form.Children.Add(title);
        Label("Description / note content — review everything sent to the service");
        var description=new TextBox{Text=obj.Description,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=210,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};form.Children.Add(description);
        var due=new TextBox();var start=new TextBox{Text=DateTimeOffset.Now.AddHours(1).ToString("yyyy-MM-dd'T'HH:mmzzz")};
        var end=new TextBox{Text=DateTimeOffset.Now.AddHours(2).ToString("yyyy-MM-dd'T'HH:mmzzz")};var allDay=new CheckBox{Content="All-day event (end date is exclusive)",Foreground=System.Windows.Media.Brushes.White,Margin=new Thickness(0,10,0,0)};
        var backlogStatus=new ComboBox{ItemsSource=SharePointWorkDetails.Statuses,SelectedIndex=0};
        var priority=new ComboBox{ItemsSource=SharePointWorkDetails.Priorities,SelectedItem="Normal"};
        if(account.Provider is IntegrationProvider.Todoist or IntegrationProvider.SharePoint){Label("Due date (optional, yyyy-MM-dd)");form.Children.Add(due);}
        if(account.Provider==IntegrationProvider.SharePoint){Label("Backlog status");form.Children.Add(backlogStatus);Label("Priority");form.Children.Add(priority);}
        if(account.Provider==IntegrationProvider.GoogleCalendar)
        {
            Label("Start (ISO date/time with UTC offset, e.g. 2026-10-25T09:00-04:00)");form.Children.Add(start);
            Label("End (ISO date/time with UTC offset)");form.Children.Add(end);form.Children.Add(allDay);
            Label("Uses the selected calendar's default reminders. No attendees or invitations are added. This event is separate from Todoist task scheduling.");
        }
        foreach(var queued in new[]{false,true})
        {
            var button=new Button{Content=queued?"Queue locally":"Create and link",Padding=new Thickness(14,8,14,8),Margin=new Thickness(0,12,8,0)};actions.Children.Add(button);
            button.Click+=(_,_)=>
            {
                try
                {
                    DateTimeOffset? first=null,last=null;
                    if(account.Provider==IntegrationProvider.GoogleCalendar)
                    {
                        if(!DateTimeOffset.TryParse(start.Text,CultureInfo.InvariantCulture,DateTimeStyles.None,out var a)||!DateTimeOffset.TryParse(end.Text,CultureInfo.InvariantCulture,DateTimeStyles.None,out var b))throw new ArgumentException("Enter valid start and end date/times.");
                        // An explicit offset avoids silently shifting an ambiguous daylight-saving time.
                        foreach(var value in new[]{start.Text,end.Text}) if(!System.Text.RegularExpressions.Regex.IsMatch(value,@"(Z|[+-]\d\d:\d\d)$"))throw new ArgumentException("Include a UTC offset or Z on each time.");
                        first=a;last=b;
                    }
                    Work=new(title.Text.Trim(),description.Text,destination.Id,string.IsNullOrWhiteSpace(due.Text)?null:due.Text.Trim(),first,last,TimeZoneInfo.Local.Id,allDay.IsChecked==true);
                    if(account.Provider==IntegrationProvider.SharePoint)Work=Work with{SharePoint=new(obj.AppId,obj.ProjectId,obj.ObjectType,obj.ObjectId,(string)backlogStatus.SelectedItem,(string)priority.SelectedItem)};
                    Work.Validate(account.Provider);QueueOnly=queued;DialogResult=true;
                }
                catch(Exception ex){error.Text=ex.Message;}
            };
        }
        var cancel=new Button{Content="Cancel",IsCancel=true,Margin=new Thickness(0,12,0,0)};actions.Children.Add(cancel);
    }
}
