using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using PDQStudio.Services;
using SysML;

namespace PDQStudio.Views;

public sealed class OosemDiagramWindow : Window
{
    readonly OosemDiagramStore store=new();
    readonly string projectId;
    readonly string projectName;
    readonly ComboBox category=new(), target=new() { DisplayMemberPath="Name" }, native=new() { DisplayMemberPath="Label" };
    readonly ListBox diagrams=new() { Height=210,DisplayMemberPath="Display" };
    readonly StackPanel fields=new();
    readonly TextBlock outputHint=new() { TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,0) };
    readonly TextBox title=new();
    readonly TextBlock details=new() { TextWrapping=TextWrapping.Wrap }, status=new() { TextWrapping=TextWrapping.Wrap };
    readonly Dictionary<string,ComboBox> editors=new();
    readonly Dictionary<string,string> draft=new();
    readonly List<OosemTemplate> templates;
    readonly StackPanel body=new() { Margin=new Thickness(24) };
    readonly Button create=new() { Content="Create",Padding=new Thickness(22,10,22,10),Margin=new Thickness(0,16,10,12),Style=(Style)Application.Current.FindResource("PrimaryButtonStyle") };
    bool busy;
    public OosemDiagramWindow(string projectId,string projectName,SysMlProject? selected)
    {
        this.projectId=projectId;this.projectName=projectName;
        Title="Create OOSEM Diagram — "+projectName;Width=1000;Height=850;
        Background=new SolidColorBrush(Color.FromRgb(25,29,33));Foreground=Brushes.White;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Content=new ScrollViewer { VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=body };
        store.Initialize();templates=store.LoadTemplates();
        body.Children.Add(new TextBlock { Text="Create OOSEM Diagram",FontSize=26,Margin=new Thickness(0,0,0,18) });
        Label("UModel project",target);
        var projects=new SysMlStore().Load(projectId);target.ItemsSource=projects;
        target.SelectedItem=projects.FirstOrDefault(p=>p.Id==selected?.Id)??projects.FirstOrDefault();
        var browse=new Button { Content="Add existing UModel project…",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,8,0,8) };
        browse.Click+=(_,_)=>{
            var picker=new Microsoft.Win32.OpenFileDialog { Filter="UModel projects (*.ump)|*.ump",CheckFileExists=true };
            if(picker.ShowDialog(this)!=true)return;
            try { var saved=new SysMlStore().RegisterExisting(projectId,picker.FileName);var all=new SysMlStore().Load(projectId);target.ItemsSource=all;target.SelectedItem=all.Single(p=>p.Id==saved.Id); }
            catch(Exception ex){status.Text=ex.Message;}
        };body.Children.Add(browse);
        Label("OOSEM category",category);Label("Diagrams",diagrams);body.Children.Add(details);
        Label("UModel diagram type",native);native.ItemsSource=SysmlDiagramCreator.Kinds;
        body.Children.Add(new TextBlock { Text="Select saved placeholder values or type new ones. New values are saved for this project's future diagrams.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,16,0,8) });
        body.Children.Add(fields);Label("Diagram title",title);
        body.Children.Add(outputHint);
        var buttons=new WrapPanel();buttons.Children.Add(create);
        var close=new Button { Content="Close",Padding=new Thickness(18,10,18,10),Margin=new Thickness(0,16,0,12) };close.Click+=(_,_)=>Close();buttons.Children.Add(close);
        body.Children.Add(buttons);body.Children.Add(status);
        category.ItemsSource=templates.Select(t=>Category(t)).Distinct().ToArray();
        category.SelectionChanged+=(_,_)=> { diagrams.ItemsSource=templates.Where(t=>Category(t)==category.SelectedItem as string).ToList();diagrams.SelectedIndex=0; };
        diagrams.SelectionChanged+=(_,_)=>SelectTemplate();
        create.Click+=async (_,_)=>await Create();
        Closing+=(_,e)=>{if(busy)e.Cancel=true;};
        category.SelectedIndex=0;
        if(projects.Count==0)status.Text="Create a UModel project on the SysML tab, or add an existing .ump project above.";
    }
    static string Category(OosemTemplate t)=>string.IsNullOrWhiteSpace(t.OOSEMCategory)?"Uncategorized":t.OOSEMCategory;
    void Label(string text,Control control)
    {
        body.Children.Add(new TextBlock { Text=text,Margin=new Thickness(0,12,0,5) });
        control.MinHeight=30;body.Children.Add(control);
    }
    void SelectTemplate()
    {
        foreach(var e in editors)draft[e.Key]=e.Value.Text;
        editors.Clear();fields.Children.Clear();
        if(diagrams.SelectedItem is not OosemTemplate t)return;
        var kind=SysmlDiagramCreator.Kinds.FirstOrDefault(k=>k.Label==t.DiagramType);
        native.SelectedItem=kind;
        bool excel=OosemDiagramStore.UsesExcel(t);target.IsEnabled=!excel;native.IsEnabled=!excel && kind is null;
        outputHint.Text=excel ? (t.DiagramType=="Fishbone"?"Creates a copy of the Fishbone Diagram workbook and opens it in Excel.":"Creates a new table workbook and opens it in Excel.")+" A UModel project is not required."
            : "Creates a native diagram with typical editable OOSEM elements, relationships and standard SysML stereotypes. Replace illustrative content with project data in UModel.";
        details.Text=$"Step: {t.Step}\nName: {t.Name}\n{t.Notes}"+
            (kind is null && !excel?$"\n{t.DiagramType} has no mapping in the current UModel integration. Select a native diagram type to represent it.":"");
        foreach(var token in t.Tokens)
        {
            var values=store.Values(projectId,token,t);
            if(token=="SoI")values.Insert(0,projectName);
            if(token is "SoI" or "Node Logical Architecture SubSystem" or "Component")
                values.AddRange(new SystemsLibraryStore().Load(projectId).Select(s=>s.Name).OfType<string>());
            var editor=new ComboBox { IsEditable=true,ItemsSource=values.Distinct().ToArray(),MinHeight=30,
                Text=draft.TryGetValue(token,out var prior)?prior:token=="SoI"?projectName:"" };
            editors[token]=editor;
            var panel=new StackPanel();panel.Children.Add(new TextBlock { Text="<"+token+">",Margin=new Thickness(0,0,0,5) });panel.Children.Add(editor);
            fields.Children.Add(new Border { BorderBrush=Brushes.SlateGray,BorderThickness=new Thickness(1),Padding=new Thickness(12),Margin=new Thickness(0,5,0,5),Child=panel });
            editor.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent,new TextChangedEventHandler((_,_)=>UpdateTitle()));
        }
        UpdateTitle();
    }
    void UpdateTitle()
    {
        if(diagrams.SelectedItem is not OosemTemplate t)return;
        var text=t.TitlePattern;
        foreach(var e in editors)if(!string.IsNullOrWhiteSpace(e.Value.Text))text=text.Replace("<"+e.Key+">",e.Value.Text.Trim());
        title.Text=text;
    }
    async Task Create()
    {
        if(diagrams.SelectedItem is not OosemTemplate t){status.Text="Select a diagram.";return;}
        var p=target.SelectedItem as SysMlProject;var kind=native.SelectedItem as SysmlDiagramKind;
        if(!OosemDiagramStore.UsesExcel(t) && (p is null || kind is null))
        { status.Text="Select a UModel project and a native diagram type.";return; }
        var values=editors.ToDictionary(e=>e.Key,e=>e.Value.Text.Trim());var requestedTitle=title.Text;
        busy=true;body.IsEnabled=false;status.Text="Creating and saving the diagram…";
        await Dispatcher.Yield(DispatcherPriority.Background);
        try
        {
            if(OosemDiagramStore.UsesExcel(t))
            {
                var workbook=store.CreateExcel(projectId,t,requestedTitle,values,path=>OosemExcelCreator.Create(path,t,requestedTitle,values));
                status.Text=$"Created {workbook.Title}. Saved workbook, database record and JSON: {workbook.ArtifactPath}";
                try { OosemExcelCreator.Open(workbook.ArtifactPath); }
                catch(Exception ex) {status.Text+="\nWorkbook is saved, but Excel could not open it: "+ex.Message;}
                return;
            }
            using var creator=new SysmlDiagramCreator(visible:true,leaveOpen:true);
            var representation=OosemDiagramTemplate.Build(kind!.Label,OosemDiagramStore.Resolve(t.Step,values),OosemDiagramStore.Resolve(t.Name,values),t.OOSEMCategory,values);
            var record=store.Create(projectId,p!,t,kind.Label,requestedTitle,values,name=>creator.Create(p!.UModelProjectPath,kind,name,representation),representation);
            status.Text=$"Created {record.Title} in {p!.Name}. Saved to the database and OOSEM/Created/{record.Id}.json.";
            foreach(var e in editors)e.Value.ItemsSource=store.Values(projectId,e.Key,t);
        }
        catch(Exception ex){status.Text=ex.Message;}
        finally { busy=false;body.IsEnabled=true; }
    }
}
