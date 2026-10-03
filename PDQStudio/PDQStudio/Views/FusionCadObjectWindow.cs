using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Newtonsoft.Json.Linq;
using PDQStudio.Services;

namespace PDQStudio.Views;
public sealed class FusionCadObjectWindow : Window
{
    public FusionCadObject? SavedObject { get; private set; }
    public FusionCadObjectWindow(FusionCadObjectStore store,SavedFusionProject project,string kind,FusionCadObject? existing=null)
    {
        var type=FusionCadObjectStore.ObjectTypes[kind];
        var source=existing?.Model ?? Activator.CreateInstance(type)!;
        var model=ObjectPropertyColumns.DeserializeObject(ObjectPropertyColumns.SerializeObject(source),type);
        Title=(existing is null?"New ":"Edit ")+kind+" — "+type.Name;
        Width=760; Height=700; WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Background=(Brush)Application.Current.FindResource("DwmShellBrush");
        var panel=new StackPanel { Margin=new Thickness(24) };
        panel.Children.Add(new TextBlock { Text=Title,FontSize=22,Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap });
        panel.Children.Add(new TextBlock { Text="Expand a bordered object section to edit its fields. Use Add item and Remove item for collections.",Foreground=Brushes.LightGray,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,12) });
        var fields=new List<CadPropertyFields>();
        var operations=new Dictionary<object,string>(ReferenceEqualityComparer.Instance);
        var busy=false;
        Closing+=(_,e)=> { if(busy)e.Cancel=true; };
        async Task<string> CreateInFusion(object item)
        {
            if(busy)throw new InvalidOperationException("Fusion creation is already in progress.");
            foreach(var field in fields)field.Apply();
            if(!operations.TryGetValue(item,out var operation))operations[item]=operation=Guid.NewGuid().ToString("N");
            busy=true;panel.IsEnabled=false;
            try
            {
                using var runner=new global::Fusion.Scripting.FusionPythonHttpRunner();
                return await new FusionObjectCreator(runner).CreateAsync(project.FusionId,item,operation);
            }
            finally {busy=false;panel.IsEnabled=true;}
        }
        panel.Children.Add(new TextBlock { Text="Create in Fusion targets the active saved design in this Fusion project. Positions and lengths use millimeters. Creation takes effect immediately; Cancel only discards local property edits.",Foreground=Brushes.LightGray,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,12) });
        var ancestors=new HashSet<object>(ReferenceEqualityComparer.Instance) { model };
        foreach(var p in CadPropertyEditing.Properties(type))
        {
            var setter=p.GetSetMethod(true);
            var field=new CadPropertyFields(p.Name,p.PropertyType,()=>p.GetValue(model),setter is null?null:v=>p.SetValue(model,v),ancestors,CreateInFusion);
            fields.Add(field);panel.Children.Add(field.View);
        }
        var error=new TextBlock { Foreground=Brushes.Salmon,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,0) };
        var buttons=new StackPanel { Orientation=Orientation.Horizontal,Margin=new Thickness(0,20,0,0) };
        var ok=new Button { Content="OK",Style=(Style)Application.Current.FindResource("PrimaryButtonStyle"),Margin=new Thickness(0,0,8,0) };
        ok.Click+=(_,_)=>
        {
            try
            {
                foreach(var field in fields)field.Apply();
                SavedObject=store.Save(project,kind,model,existing?.Id); DialogResult=true;
            }
            catch(Exception ex) { error.Text="Could not save: "+ex.Message; }
        };
        buttons.Children.Add(ok);buttons.Children.Add(new Button { Content="Cancel",IsCancel=true,Style=(Style)Application.Current.FindResource("GhostButtonStyle") });
        panel.Children.Add(buttons);panel.Children.Add(error);
        Content=new ScrollViewer { Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto };
    }
}
