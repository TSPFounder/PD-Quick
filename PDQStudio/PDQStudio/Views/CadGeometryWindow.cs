using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CAD;

namespace PDQStudio.Views;

/// <summary>Edits the model's locally stored geometry records as a staged design draft.</summary>
internal sealed class CadGeometryWindow : Window
{
    private readonly List<CadPropertyFields> fields = new();
    public CadGeometryWindow(CAD_Model model,IReadOnlyList<CAD_Station> savedStations,string fusionProjectId,
        string fusionProjectName,string? designId,string designName)
    {
        Title="Edit CAD Geometry"; Width=850; Height=700; MinWidth=500; MinHeight=400;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Background=(Brush)Application.Current.FindResource("DwmShellBrush");
        var grid=new Grid { Margin=new Thickness(24) };
        grid.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height=new GridLength(1,GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
        grid.Children.Add(new TextBlock { Text="Edit CAD Geometry",FontSize=24,Foreground=Brushes.White });
        var help=new TextBlock { Text="Edit this design's station, sketch, and feature records. Apply and save the design before creating a station plane in Fusion. Sketches and features are project records only. Coordinates are in model units; angular station values are in degrees.",Foreground=Brushes.LightGray,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,10) };
        Grid.SetRow(help,1);grid.Children.Add(help);
        var tabs=new TabControl(); Grid.SetRow(tabs,2);grid.Children.Add(tabs);
        AddTab("Stations",nameof(CAD_Model.MyStations),typeof(List<CAD_Station>),()=>model.MyStations,v=>model.MyStations=(List<CAD_Station>)v!,model,tabs);
        AddTab("Sketches",nameof(CAD_Model.MySketches),typeof(List<CAD_Sketch>),()=>model.MySketches,v=>model.MySketches=(List<CAD_Sketch>)v!,model,tabs);
        AddTab("Features",nameof(CAD_Model.MyFeatures),typeof(List<CAD_Feature>),()=>model.MyFeatures,v=>model.MyFeatures=(List<CAD_Feature>)v!,model,tabs);
        var footer=new StackPanel { Orientation=Orientation.Vertical,Margin=new Thickness(0,12,0,0) };
        var buttons=new StackPanel { Orientation=Orientation.Horizontal };
        var ok=new Button { Content="Apply",Style=(Style)Application.Current.FindResource("PrimaryButtonStyle"),Margin=new Thickness(0,0,8,0) };
        var error=new TextBlock { Foreground=Brushes.Salmon,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,0) };
        ok.Click+=(_,_)=>{ try { foreach(var field in fields)field.Apply(); DialogResult=true; } catch(Exception ex) { error.Text=ex.Message; } };
        buttons.Children.Add(ok);
        var stationButton=new Button { Content="Create Station Plane in Fusion",Margin=new Thickness(0,0,8,0),Style=(Style)Application.Current.FindResource("GhostButtonStyle") };
        stationButton.Click+=(_,_)=>new StationPlaneWindow(savedStations,fusionProjectId,fusionProjectName,designId,designName) { Owner=this }.ShowDialog();
        buttons.Children.Add(stationButton);buttons.Children.Add(new Button { Content="Cancel",IsCancel=true,Style=(Style)Application.Current.FindResource("GhostButtonStyle") });
        footer.Children.Add(buttons);footer.Children.Add(error);Grid.SetRow(footer,3);grid.Children.Add(footer);Content=grid;
    }
    private void AddTab(string title,string property,Type type,Func<object?> get,Action<object?> set,CAD_Model model,TabControl tabs)
    {
        var field=new CadPropertyFields(property,type,get,set,new HashSet<object>(ReferenceEqualityComparer.Instance){model},showFusionActions:false);
        fields.Add(field);
        tabs.Items.Add(new TabItem { Header=title,Content=new ScrollViewer { Content=field.View,VerticalScrollBarVisibility=ScrollBarVisibility.Auto } });
    }
}
