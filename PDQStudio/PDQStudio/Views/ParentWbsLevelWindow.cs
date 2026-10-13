using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PDQStudio.Views;

internal sealed class ParentWbsLevelWindow : Window
{
    public short ChildLevel { get; private set; }
    public ParentWbsLevelWindow(string childName, string parentName)
    {
        Title="Set System and Parent WBS Levels";Width=620;Height=410;MinWidth=450;MinHeight=350;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;
        Background=(Brush)Application.Current.FindResource("DwmShellBrush");
        var panel=new StackPanel { Margin=new Thickness(24) };Content=panel;
        panel.Children.Add(new TextBlock { Text=Title,FontSize=22,Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,16) });
        panel.Children.Add(new TextBlock { Text="WBS levels start at 1. A parent is one level above its child: parent 1, child 2. Set both levels before adding the relationship.",Foreground=Brushes.LightGray,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,16) });
        panel.Children.Add(new TextBlock { Text="Selected system: "+childName,Foreground=Brushes.White });
        var child=new TextBox { Text="2",Margin=new Thickness(0,4,0,12) };panel.Children.Add(child);
        panel.Children.Add(new TextBlock { Text="Parent system: "+parentName,Foreground=Brushes.White });
        var parent=new TextBox { Text="1",Margin=new Thickness(0,4,0,12) };panel.Children.Add(parent);
        System.Windows.Automation.AutomationProperties.SetName(child,"Selected system WBS level");
        System.Windows.Automation.AutomationProperties.SetName(parent,"Parent system WBS level");
        var error=new TextBlock { Foreground=Brushes.Salmon,TextWrapping=TextWrapping.Wrap };panel.Children.Add(error);
        var buttons=new StackPanel { Orientation=Orientation.Horizontal,Margin=new Thickness(0,12,0,0) };panel.Children.Add(buttons);
        var save=new Button { Content="Save",IsDefault=true,Style=(Style)Application.Current.FindResource("PrimaryButtonStyle"),Margin=new Thickness(0,0,12,0) };buttons.Children.Add(save);
        buttons.Children.Add(new Button { Content="Cancel",IsCancel=true,Style=(Style)Application.Current.FindResource("GhostButtonStyle") });
        save.Click+=(_,_)=>
        {
            if(!short.TryParse(child.Text,NumberStyles.Integer,CultureInfo.InvariantCulture,out var c)||c<2||
               !short.TryParse(parent.Text,NumberStyles.Integer,CultureInfo.InvariantCulture,out var p)||p<1||p!=c-1)
            { error.Text="Enter a selected-system level of at least 2 and a parent level exactly one lower (for example 3 and 2).";return; }
            ChildLevel=c;DialogResult=true;
        };
    }
}
