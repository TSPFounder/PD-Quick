using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CAD;

namespace PDQStudio.Views;

internal sealed class ExistingManufacturingToolWindow : Window
{
    public ManufacturingTool? SelectedTool {get;private set;}
    public ExistingManufacturingToolWindow(IReadOnlyList<ManufacturingTool> tools)
    {
        Title="Add Existing Manufacturing Tool";Width=640;Height=540;MinWidth=460;MinHeight=360;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;
        Background=(Brush)Application.Current.FindResource("DwmShellBrush");
        var layout=new DockPanel{Margin=new Thickness(24)};Content=layout;
        var header=new StackPanel();DockPanel.SetDock(header,Dock.Top);layout.Children.Add(header);
        header.Children.Add(new TextBlock{Text=Title,FontSize=24,Foreground=Brushes.White});
        header.Children.Add(new TextBlock{Text="Select a saved tool from this project to add to the design.",TextWrapping=TextWrapping.Wrap,Foreground=Brushes.LightGray,Margin=new Thickness(0,8,0,12)});
        var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);layout.Children.Add(footer);
        var details=new TextBlock{Foreground=Brushes.LightGray,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,10),
            Text=tools.Count==0?"No additional saved tools are available. Save tools on the project's Make tab first.":$"{tools.Count} tools available."};footer.Children.Add(details);
        var buttons=new StackPanel{Orientation=Orientation.Horizontal};footer.Children.Add(buttons);
        var save=new Button{Content="Save",IsEnabled=false,Style=(Style)Application.Current.FindResource("PrimaryButtonStyle"),Margin=new Thickness(0,0,8,0)};
        buttons.Children.Add(save);buttons.Children.Add(new Button{Content="Cancel",IsCancel=true,Style=(Style)Application.Current.FindResource("GhostButtonStyle")});
        var list=new ListBox{ItemsSource=tools,DisplayMemberPath="Name",Background=Brushes.Transparent,Foreground=Brushes.White};layout.Children.Add(list);
        ScrollViewer.SetVerticalScrollBarVisibility(list,ScrollBarVisibility.Auto);ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Auto);
        System.Windows.Automation.AutomationProperties.SetName(list,"Available Manufacturing Tools");
        list.SelectionChanged+=(_,_)=>
        {
            save.IsEnabled=list.SelectedItem is ManufacturingTool;
            if(list.SelectedItem is ManufacturingTool tool)details.Text=$"{tool.ToolType} · {tool.Manufacturer} {tool.Model}\n{tool.Description}\nLocation: {tool.Location}";
        };
        void Select(){if(list.SelectedItem is not ManufacturingTool tool)return;SelectedTool=tool;DialogResult=true;}
        save.Click+=(_,_)=>Select();list.MouseDoubleClick+=(_,_)=>Select();
    }
}
