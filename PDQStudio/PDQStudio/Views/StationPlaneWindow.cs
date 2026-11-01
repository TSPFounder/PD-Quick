using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CAD;
using CAD.Scripting;
using PDQStudio.Services;

namespace PDQStudio.Views;

/// <summary>Creates a Fusion construction plane from a saved linear station.</summary>
internal sealed class StationPlaneWindow : Window
{
    private sealed record Choice(CAD_Station Station)
    {
        public string Label => $"{Station.Name ?? Station.ID}  —  {Station.MyType}, {Station.Location:g}";
    }

    private readonly string projectId;
    private readonly string? designId;
    private readonly ListBox stations = new() { DisplayMemberPath = nameof(Choice.Label), MinHeight = 130 };
    private readonly ComboBox axis = new() { ItemsSource = Enum.GetValues<StationAxis>(), SelectedIndex = -1 };
    private readonly ComboBox units = new() { ItemsSource = new[] { "mm", "cm", "m", "in" }, SelectedIndex = -1 };
    private readonly TextBlock status = new() { Foreground = Brushes.LightGray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) };
    private readonly Button create = new() { Content = "Create Station Plane", Margin = new Thickness(0, 10, 8, 0) };
    private bool busy;

    public StationPlaneWindow(IReadOnlyList<CAD_Station> savedStations,string fusionProjectId,string projectName,string? parentId,string parentName)
    {
        projectId=fusionProjectId; designId=parentId;
        Title="Create Station Plane in Fusion"; Width=680; Height=620; MinWidth=480; MinHeight=450;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Background=(Brush)Application.Current.FindResource("DwmShellBrush");
        var layout=new DockPanel { Margin=new Thickness(24) };
        var bottom=new StackPanel(); DockPanel.SetDock(bottom,Dock.Bottom); layout.Children.Add(bottom);
        var buttons=new StackPanel { Orientation=Orientation.Horizontal };
        create.Style=(Style)Application.Current.FindResource("PrimaryButtonStyle");
        create.Click+=Create_Click; buttons.Children.Add(create);
        var close=new Button { Content="Close",Margin=new Thickness(0,10,0,0),Style=(Style)Application.Current.FindResource("GhostButtonStyle") };
        close.Click+=(_,_)=>Close(); buttons.Children.Add(close); bottom.Children.Add(buttons); bottom.Children.Add(status);
        Closing+=(_,e)=>{ if(busy)e.Cancel=true; };
        var body=new StackPanel(); layout.Children.Add(new ScrollViewer { Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto });
        body.Children.Add(new TextBlock { Text="Create Station Plane in Fusion",FontSize=24,Foreground=Brushes.White });
        AddText(body,$"Fusion project: {projectName}\nParent design: {parentName}");
        AddText(body,"Choose a saved axial or wing station, its axis in the parent component, and the unit of its saved location. The parent must already be linked in the open, saved Fusion design.");
        AddText(body,"Creation takes effect immediately in Fusion. Canceling the design editor will not undo it; save the Fusion design to keep it.");
        AddText(body,"Saved stations");
        stations.ItemsSource=savedStations.Where(s=>s.MyType is CAD_Station.StationTypeEnum.Axial or CAD_Station.StationTypeEnum.Wing).Select(s=>new Choice(s)).ToList();
        body.Children.Add(stations);
        AddText(body,"Station axis (in the parent component)"); body.Children.Add(axis);
        AddText(body,"Station location unit"); body.Children.Add(units);
        if(savedStations.Count==0) status.Text="No saved stations. Add stations, apply the geometry changes, save the design, then reopen this window.";
        else status.Text="Open the intended saved Fusion design and start the Fusion add-in before creating a plane.";
        if(string.IsNullOrWhiteSpace(designId) || string.IsNullOrWhiteSpace(projectId) || projectId.StartsWith("local-design:",StringComparison.Ordinal))
        { create.IsEnabled=false; status.Text="Save and link this design to a Fusion project first."; }
        Content=layout;
    }

    private static void AddText(Panel panel,string value) => panel.Children.Add(new TextBlock { Text=value,Foreground=Brushes.LightGray,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,5) });

    private async void Create_Click(object sender,RoutedEventArgs e)
    {
        if(stations.SelectedItem is not Choice choice) { status.Text="Select a saved axial or wing station."; return; }
        if(axis.SelectedItem is not StationAxis selectedAxis || units.SelectedItem is not string selectedUnit)
        { status.Text="Select both the axis and the station location unit."; return; }
        var station=choice.Station;
        if(string.IsNullOrWhiteSpace(station.ID)) { status.Text="This station has no ID. Set an ID and save the design before creating its plane."; return; }
        var factor=selectedUnit switch { "mm"=>1.0, "cm"=>10.0, "m"=>1000.0, "in"=>25.4, _=>double.NaN };
        var offset=station.Location*factor;
        if(!double.IsFinite(offset)) { status.Text="The station location must be finite."; return; }
        busy=true; create.IsEnabled=false; status.Text="Checking the active Fusion design...";
        try
        {
            using var runner=new global::Fusion.Scripting.FusionPythonHttpRunner();
            const string script="""
import adsk.core, adsk.fusion, json
app=adsk.core.Application.get()
doc=app.activeDocument
design=adsk.fusion.Design.cast(app.activeProduct)
if doc is None or design is None or doc.dataFile is None:
    raise RuntimeError('Open and save the intended Fusion design first.')
print(json.dumps({'documentId':doc.dataFile.id,'documentName':doc.name,'projectId':doc.dataFile.parentProject.id}))
""";
            var reply=await runner.ExecuteAsync(new GeneratedPackage { Language=ScriptLanguage.Python,Kind=ScriptKind.Script,Metadata=new ScriptMetadata { Name="PDQActiveStationDesign" },EntryFile="context.py",Files=new Dictionary<string,string>{{"context.py",script}} });
            if(!reply.Success) throw new InvalidOperationException(reply.Error ?? "Could not inspect the active Fusion design.");
            using var json=JsonDocument.Parse(reply.Output ?? "{}");
            var currentProject=json.RootElement.GetProperty("projectId").GetString();
            var document=json.RootElement.GetProperty("documentId").GetString();
            var documentName=json.RootElement.GetProperty("documentName").GetString();
            if(currentProject!=projectId) throw new InvalidOperationException("The open Fusion design is in a different project. Open a saved design in the selected Fusion project first.");
            if(string.IsNullOrWhiteSpace(document)) throw new InvalidOperationException("Save the Fusion design first.");
            status.Text=$"Creating the plane in {documentName}...";
            var name=string.IsNullOrWhiteSpace(station.Name)?$"Station {station.ID}":station.Name;
            var result=await new FusionStationPlaneService(runner).CreateAsync(new(projectId,document,designId!,station.ID,name,selectedAxis,offset));
            status.Text=result.Existing ? $"The matching station plane '{result.Name}' already exists in {documentName}." : $"Created '{result.Name}' in {documentName}. Save the Fusion design to keep it.";
        }
        catch(Exception ex) { status.Text="Could not create station plane: "+ex.Message; }
        finally { busy=false; create.IsEnabled=true; }
    }
}
