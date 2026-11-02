using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CAD;
using CAD.Scripting;
using PDQStudio.Services;

namespace PDQStudio.Views;

internal sealed class FusionInterfaceVerificationWindow : Window
{
    private readonly ListBox choices=new() { DisplayMemberPath=nameof(CAD_Interface.Name),MinHeight=120 };
    private readonly TextBlock status=new() { Foreground=Brushes.LightGray,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,0) };
    private readonly Button verify=new() { Content="Verify in Fusion",Margin=new Thickness(0,12,8,0) };
    private readonly Button join=new() { Content="Create Rigid Joint",Margin=new Thickness(0,12,8,0) };
    private readonly Button place=new() { Content="Align Components",Margin=new Thickness(0,12,8,0) };
    private readonly Button sketches=new() { Content="Create Reference Sketches",Margin=new Thickness(0,12,8,0) };
    private readonly Button measure=new() { Content="Measure Selected Faces",Margin=new Thickness(0,12,8,0) };
    private readonly Button holes=new() { Content="Create Blind Holes",Margin=new Thickness(0,12,8,0) };
    private readonly string project;
    private bool busy;

    public FusionInterfaceVerificationWindow(IReadOnlyList<CAD_Interface> interfaces,string fusionProjectId,string projectName)
    {
        project=fusionProjectId;Title="Verify Interface in Fusion";Width=700;Height=600;MinWidth=480;MinHeight=400;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;Background=(Brush)Application.Current.FindResource("DwmShellBrush");
        var layout=new DockPanel { Margin=new Thickness(24) };Content=layout;
        var bottom=new StackPanel();DockPanel.SetDock(bottom,Dock.Bottom);layout.Children.Add(bottom);
        var row=new WrapPanel();bottom.Children.Add(row);
        verify.Style=(Style)Application.Current.FindResource("PrimaryButtonStyle");verify.Click+=Verify_Click;row.Children.Add(verify);
        place.Style=(Style)Application.Current.FindResource("GhostButtonStyle");place.Click+=Place_Click;row.Children.Add(place);
        sketches.Style=(Style)Application.Current.FindResource("GhostButtonStyle");sketches.Click+=Sketches_Click;row.Children.Add(sketches);
        measure.Style=(Style)Application.Current.FindResource("GhostButtonStyle");measure.Click+=Measure_Click;row.Children.Add(measure);
        holes.Style=(Style)Application.Current.FindResource("GhostButtonStyle");holes.Click+=Holes_Click;row.Children.Add(holes);
        join.Style=(Style)Application.Current.FindResource("GhostButtonStyle");join.Click+=Join_Click;row.Children.Add(join);
        var close=new Button { Content="Close",Margin=new Thickness(0,12,0,0),Style=(Style)Application.Current.FindResource("GhostButtonStyle") };
        close.Click+=(_,_)=>Close();row.Children.Add(close);bottom.Children.Add(status);Closing+=(_,e)=>{if(busy)e.Cancel=true;};
        var body=new StackPanel();layout.Children.Add(new ScrollViewer { Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto });
        Add(body,"Verify Interface in Fusion",24);Add(body,$"Fusion project: {projectName}");
        Add(body,"Select a CAD_Interface from MyInterfaces. Enter the two design IDs, each local interface frame, paired local attachment points (millimetres), and tolerances in the interface properties first.");
        Add(body,"This checks the specified references transformed by the current Fusion occurrences. It does not measure actual holes, clearance, surfaces, or structural strength.");
        Add(body,"Align Components and Create Rigid Joint currently require unique components directly under the root assembly. Capture the moved position in Fusion before creating a joint or other features, then save the design.");
        Add(body,"Create Reference Sketches uses the two previously created station planes and attachment point pairs; it does not create holes or solid geometry.");
        Add(body,"For blind holes, enter a positive diameter and depth for each side in CAD_Interface and select one planar face on each component in Fusion. Holes extend opposite each sketch plane normal. Create holes before aligning or joining components.");
        Add(body,"To measure geometry, select one face on each component in Fusion and click Measure Selected Faces. The selected faces and their solid bodies are measured; other bodies are not checked.");
        Add(body,"Interface");choices.ItemsSource=interfaces;body.Children.Add(choices);
        if(interfaces.Count==0)status.Text="No interfaces. Add an item in MyInterfaces in Edit Design first.";
        else status.Text="Open a saved Fusion design in this project, with each linked occurrence present once.";
    }
    private static void Add(Panel panel,string text,double size=14)=>panel.Children.Add(new TextBlock {Text=text,FontSize=size,Foreground=Brushes.LightGray,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,4)});

    private async void Verify_Click(object sender,RoutedEventArgs e)
    {
        if(busy)return;
        if(choices.SelectedItem is not CAD_Interface item){status.Text="Select an interface.";return;}
        if(string.IsNullOrWhiteSpace(project) || project.StartsWith("local-design:",StringComparison.Ordinal)){status.Text="Link the design to a Fusion project first.";return;}
        busy=true;verify.IsEnabled=false;join.IsEnabled=false;place.IsEnabled=false;sketches.IsEnabled=false;measure.IsEnabled=false;status.Text="Inspecting the active Fusion assembly...";
        try
        {
            using var runner=new global::Fusion.Scripting.FusionPythonHttpRunner();
            const string source="""
import adsk.core, adsk.fusion, json
a=adsk.core.Application.get()
d=a.activeDocument
if d is None or d.dataFile is None or adsk.fusion.Design.cast(a.activeProduct) is None:
    raise RuntimeError('Open the saved Fusion assembly design first.')
print(json.dumps({'documentId':d.dataFile.id}))
""";
            var reply=await runner.ExecuteAsync(new GeneratedPackage {Language=ScriptLanguage.Python,Kind=ScriptKind.Script,Metadata=new ScriptMetadata {Name="PDQInterfaceActiveDocument"},EntryFile="context.py",Files=new Dictionary<string,string>{{"context.py",source}}});
            if(!reply.Success)throw new InvalidOperationException(reply.Error ?? "Could not inspect Fusion.");
            using var json=JsonDocument.Parse(reply.Output ?? "{}");var document=json.RootElement.GetProperty("documentId").GetString();
            if(string.IsNullOrWhiteSpace(document))throw new InvalidOperationException("Save the Fusion design first.");
            var result=await new FusionInterfaceVerificationService(runner).VerifyAsync(project,document,item);
            var points=result.AttachmentPoints.Count==0?"No attachment points were checked.":string.Join("\n",result.AttachmentPoints.Select(p=>$"{p.Name}: {p.GapMillimetres:g6} mm ({(p.Passes?"within tolerance":"outside tolerance")})"));
            status.Text=$"{(result.Passes?"References within tolerance":"Not all references verified within tolerance")}\nOrigin gap: {result.OriginGapMillimetres:g6} mm\nOrientation difference: {result.RotationDegrees:g6} degrees\n{points}";
        }
        catch(Exception ex){status.Text="Could not verify interface: "+ex.Message;}
        finally{busy=false;verify.IsEnabled=true;join.IsEnabled=true;place.IsEnabled=true;sketches.IsEnabled=true;measure.IsEnabled=true;}
    }

    private async void Join_Click(object sender,RoutedEventArgs e)
    {
        if(busy)return;
        if(choices.SelectedItem is not CAD_Interface item){status.Text="Select an interface.";return;}
        if(string.IsNullOrWhiteSpace(project) || project.StartsWith("local-design:",StringComparison.Ordinal)){status.Text="Link the design to a Fusion project first.";return;}
        busy=true;verify.IsEnabled=false;join.IsEnabled=false;place.IsEnabled=false;sketches.IsEnabled=false;measure.IsEnabled=false;status.Text="Verifying the interface before creating the joint...";
        try
        {
            using var runner=new global::Fusion.Scripting.FusionPythonHttpRunner();
            const string source="""
import adsk.core, adsk.fusion, json
a=adsk.core.Application.get(); d=a.activeDocument
if d is None or d.dataFile is None or adsk.fusion.Design.cast(a.activeProduct) is None:
    raise RuntimeError('Open the saved Fusion assembly design first.')
print(json.dumps({'documentId':d.dataFile.id}))
""";
            var reply=await runner.ExecuteAsync(new GeneratedPackage {Language=ScriptLanguage.Python,Kind=ScriptKind.Script,Metadata=new ScriptMetadata {Name="PDQInterfaceActiveDocument"},EntryFile="context.py",Files=new Dictionary<string,string>{{"context.py",source}}});
            if(!reply.Success)throw new InvalidOperationException(reply.Error??"Could not inspect Fusion.");
            using var json=JsonDocument.Parse(reply.Output??"{}");var document=json.RootElement.GetProperty("documentId").GetString();
            if(string.IsNullOrWhiteSpace(document))throw new InvalidOperationException("Save the Fusion design first.");
            var result=await new FusionRigidInterfaceService(runner).CreateAsync(project,document,item);
            status.Text=result.Existing?$"Rigid joint '{result.Name}' already exists.":$"Created rigid joint '{result.Name}'. Save the Fusion design to keep it.";
        }
        catch(Exception ex){status.Text="Could not create rigid joint: "+ex.Message;}
        finally{busy=false;verify.IsEnabled=true;join.IsEnabled=true;place.IsEnabled=true;sketches.IsEnabled=true;measure.IsEnabled=true;}
    }

    private async void Place_Click(object sender,RoutedEventArgs e)
    {
        if(busy)return;
        if(choices.SelectedItem is not CAD_Interface item){status.Text="Select an interface.";return;}
        if(string.IsNullOrWhiteSpace(project) || project.StartsWith("local-design:",StringComparison.Ordinal)){status.Text="Link the design to a Fusion project first.";return;}
        busy=true;verify.IsEnabled=false;join.IsEnabled=false;place.IsEnabled=false;sketches.IsEnabled=false;measure.IsEnabled=false;status.Text="Calculating and checking the placement...";
        try
        {
            using var runner=new global::Fusion.Scripting.FusionPythonHttpRunner();
            const string source="""
import adsk.core, adsk.fusion, json
a=adsk.core.Application.get(); d=a.activeDocument
if d is None or d.dataFile is None or adsk.fusion.Design.cast(a.activeProduct) is None:
    raise RuntimeError('Open the saved Fusion assembly design first.')
print(json.dumps({'documentId':d.dataFile.id}))
""";
            var reply=await runner.ExecuteAsync(new GeneratedPackage {Language=ScriptLanguage.Python,Kind=ScriptKind.Script,Metadata=new ScriptMetadata {Name="PDQInterfaceActiveDocument"},EntryFile="context.py",Files=new Dictionary<string,string>{{"context.py",source}}});
            if(!reply.Success)throw new InvalidOperationException(reply.Error??"Could not inspect Fusion.");
            using var json=JsonDocument.Parse(reply.Output??"{}");var document=json.RootElement.GetProperty("documentId").GetString();
            if(string.IsNullOrWhiteSpace(document))throw new InvalidOperationException("Save the Fusion design first.");
            var result=await new FusionInterfacePlacementService(runner).PlaceAsync(project,document,item);
            status.Text=$"Component positioned; reference gap {result.OriginGapMillimetres:g6} mm, rotation {result.RotationDegrees:g6} degrees. Capture Position in Fusion before creating features or a joint, then save the design.";
        }
        catch(Exception ex){status.Text="Could not position component: "+ex.Message;}
        finally{busy=false;verify.IsEnabled=true;join.IsEnabled=true;place.IsEnabled=true;sketches.IsEnabled=true;measure.IsEnabled=true;}
    }

    private async void Sketches_Click(object sender,RoutedEventArgs e)
    {
        if(busy)return;
        if(choices.SelectedItem is not CAD_Interface item){status.Text="Select an interface.";return;}
        if(string.IsNullOrWhiteSpace(project) || project.StartsWith("local-design:",StringComparison.Ordinal)){status.Text="Link the design to a Fusion project first.";return;}
        busy=true;verify.IsEnabled=false;join.IsEnabled=false;place.IsEnabled=false;sketches.IsEnabled=false;measure.IsEnabled=false;status.Text="Creating reference sketches...";
        try
        {
            using var runner=new global::Fusion.Scripting.FusionPythonHttpRunner();
            const string source="""
import adsk.core, adsk.fusion, json
a=adsk.core.Application.get(); d=a.activeDocument
if d is None or d.dataFile is None or adsk.fusion.Design.cast(a.activeProduct) is None:
    raise RuntimeError('Open the saved Fusion assembly design first.')
print(json.dumps({'documentId':d.dataFile.id}))
""";
            var reply=await runner.ExecuteAsync(new GeneratedPackage {Language=ScriptLanguage.Python,Kind=ScriptKind.Script,Metadata=new ScriptMetadata {Name="PDQInterfaceActiveDocument"},EntryFile="context.py",Files=new Dictionary<string,string>{{"context.py",source}}});
            if(!reply.Success)throw new InvalidOperationException(reply.Error??"Could not inspect Fusion.");
            using var json=JsonDocument.Parse(reply.Output??"{}");var document=json.RootElement.GetProperty("documentId").GetString();
            if(string.IsNullOrWhiteSpace(document))throw new InvalidOperationException("Save the Fusion design first.");
            var result=await new FusionInterfaceSketchService(runner).CreateAsync(project,document,item);
            status.Text=result.Existing?$"The reference sketches '{result.BaseSketch}' and '{result.MatingSketch}' already exist.":$"Created '{result.BaseSketch}' and '{result.MatingSketch}'. Save the Fusion design to keep them.";
        }
        catch(Exception ex){status.Text="Could not create reference sketches: "+ex.Message;}
        finally{busy=false;verify.IsEnabled=true;join.IsEnabled=true;place.IsEnabled=true;sketches.IsEnabled=true;measure.IsEnabled=true;}
    }

    private async void Measure_Click(object sender,RoutedEventArgs e)
    {
        if(busy)return;
        if(choices.SelectedItem is not CAD_Interface item){status.Text="Select an interface.";return;}
        if(string.IsNullOrWhiteSpace(project) || project.StartsWith("local-design:",StringComparison.Ordinal)){status.Text="Link the design to a Fusion project first.";return;}
        busy=true;verify.IsEnabled=false;join.IsEnabled=false;place.IsEnabled=false;sketches.IsEnabled=false;measure.IsEnabled=false;status.Text="Measuring the selected faces...";
        try
        {
            using var runner=new global::Fusion.Scripting.FusionPythonHttpRunner();
            const string source="""
import adsk.core, adsk.fusion, json
a=adsk.core.Application.get(); d=a.activeDocument
if d is None or d.dataFile is None or adsk.fusion.Design.cast(a.activeProduct) is None:
    raise RuntimeError('Open the saved Fusion assembly design first.')
print(json.dumps({'documentId':d.dataFile.id}))
""";
            var reply=await runner.ExecuteAsync(new GeneratedPackage {Language=ScriptLanguage.Python,Kind=ScriptKind.Script,Metadata=new ScriptMetadata {Name="PDQInterfaceActiveDocument"},EntryFile="context.py",Files=new Dictionary<string,string>{{"context.py",source}}});
            if(!reply.Success)throw new InvalidOperationException(reply.Error??"Could not inspect Fusion.");
            using var json=JsonDocument.Parse(reply.Output??"{}");var document=json.RootElement.GetProperty("documentId").GetString();
            if(string.IsNullOrWhiteSpace(document))throw new InvalidOperationException("Save the Fusion design first.");
            var result=await new FusionInterfaceMeasurementService(runner).MeasureSelectedFacesAsync(project,document,item);
            string Diameter(double? value)=>value is double d?$"{d:g6} mm":"not cylindrical";
            status.Text=$"Minimum face-to-face distance: {result.MinimumDistanceMillimetres:g6} mm\nFirst selected face diameter: {Diameter(result.FirstCylinderDiameterMillimetres)}\nSecond selected face diameter: {Diameter(result.SecondCylinderDiameterMillimetres)}\nSelected-body interference: {result.InterferenceCount} result(s), {result.InterferenceVolumeCubicMillimetres:g6} mm³. This does not check other bodies or establish a signed clearance.";
        }
        catch(Exception ex){status.Text="Could not measure selected faces: "+ex.Message;}
        finally{busy=false;verify.IsEnabled=true;join.IsEnabled=true;place.IsEnabled=true;sketches.IsEnabled=true;measure.IsEnabled=true;}
    }

    private async void Holes_Click(object sender,RoutedEventArgs e)
    {
        if(busy)return;
        if(choices.SelectedItem is not CAD_Interface item){status.Text="Select an interface.";return;}
        if(string.IsNullOrWhiteSpace(project) || project.StartsWith("local-design:",StringComparison.Ordinal)){status.Text="Link the design to a Fusion project first.";return;}
        busy=true;verify.IsEnabled=false;join.IsEnabled=false;place.IsEnabled=false;sketches.IsEnabled=false;measure.IsEnabled=false;holes.IsEnabled=false;status.Text="Creating the specified blind holes...";
        try
        {
            using var runner=new global::Fusion.Scripting.FusionPythonHttpRunner();
            const string source="""
import adsk.core, adsk.fusion, json
a=adsk.core.Application.get(); d=a.activeDocument
if d is None or d.dataFile is None or adsk.fusion.Design.cast(a.activeProduct) is None:
    raise RuntimeError('Open the saved Fusion assembly design first.')
print(json.dumps({'documentId':d.dataFile.id}))
""";
            var reply=await runner.ExecuteAsync(new GeneratedPackage {Language=ScriptLanguage.Python,Kind=ScriptKind.Script,Metadata=new ScriptMetadata {Name="PDQInterfaceActiveDocument"},EntryFile="context.py",Files=new Dictionary<string,string>{{"context.py",source}}});
            if(!reply.Success)throw new InvalidOperationException(reply.Error??"Could not inspect Fusion.");
            using var json=JsonDocument.Parse(reply.Output??"{}");var document=json.RootElement.GetProperty("documentId").GetString();
            if(string.IsNullOrWhiteSpace(document))throw new InvalidOperationException("Save the Fusion design first.");
            var result=await new FusionInterfaceHoleService(runner).CreateAsync(project,document,item);
            status.Text=result.Existing?$"Hole features '{result.BaseFeature}' and '{result.MatingFeature}' already exist.":$"Created '{result.BaseFeature}' and '{result.MatingFeature}'. Save the Fusion design to keep them.";
        }
        catch(Exception ex){status.Text="Could not create holes: "+ex.Message;}
        finally{busy=false;verify.IsEnabled=true;join.IsEnabled=true;place.IsEnabled=true;sketches.IsEnabled=true;measure.IsEnabled=true;holes.IsEnabled=true;}
    }
}
