using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Views;

internal sealed class SystemComponentWindow : Window
{
    public SystemComponentWindow(SE_Component? existing,Action<SE_Component> save,string? projectId=null)
    {
        Title=existing==null?"Add Component":"Edit Component";Width=760;Height=720;MinWidth=500;MinHeight=400;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;Background=(Brush)Application.Current.FindResource("DwmShellBrush");
        var layout=new DockPanel { Margin=new Thickness(24) };Content=layout;
        var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);layout.Children.Add(top);
        top.Children.Add(new TextBlock { Text=Title,FontSize=24,Foreground=Brushes.White,Margin=new Thickness(0,0,0,16) });
        var showImage = new Button { Content="Show Image",Style=(Style)Application.Current.FindResource("GhostButtonStyle"),HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,0,12) };
        top.Children.Add(showImage);
        if(projectId!=null) top.Children.Add(LinkedWorkLauncher.Button(this,projectId,"Component",existing?.ID,existing?.Name??"Component"));
        top.Children.Add(new TextBlock { Text="Component type",Foreground=Brushes.White });
        var types=new ComboBox { ItemsSource=SystemsLibraryStore.ComponentTypes.Keys.OrderBy(n=>n).ToList(),SelectedItem=existing?.GetType().Name??nameof(SE_Component),IsEnabled=existing==null,Margin=new Thickness(0,5,0,12) };top.Children.Add(types);

        if (existing?.LibraryModel is { } libraryModel)
        {
            var editLibrary = new Button
            {
                Content = "Edit Library Properties…",
                Style = (Style)FindResource("GhostButtonStyle"),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 0, 0, 12)
            };
            top.Children.Add(new TextBlock { Text = libraryModel.TypeName, TextWrapping = TextWrapping.Wrap });
            top.Children.Add(editLibrary);
            editLibrary.Click += (_, _) =>
            {
                try
                {
                    var current = existing.LibraryModel!;
                    var library = SystemLibraryCatalog.Load().Single(entry => entry.Name == current.Library);
                    var type = SystemLibraryCatalog.Types(library).Single(entry => entry.Type.FullName == current.TypeName).Type;
                    var draft = ObjectPropertyColumns.DeserializeObject(current.DataJson, type);
                    var popup = new LibraryObjectWindow(type.Name, draft, existing.Name ?? type.Name, editLibraryItem: true) { Owner = this };
                    if (popup.ShowDialog() == true)
                        existing.LibraryModel = current with { DataJson = ObjectPropertyColumns.SerializeObject(draft) };
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.GetBaseException().Message, "Library Properties", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            };
        }

        var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);layout.Children.Add(footer);
        var error=new TextBlock { Foreground=Brushes.Salmon,TextWrapping=TextWrapping.Wrap };footer.Children.Add(error);
        var buttons=new StackPanel { Orientation=Orientation.Horizontal,Margin=new Thickness(0,12,0,0) };footer.Children.Add(buttons);
        var ok=new Button { Content="Save",IsDefault=true,Style=(Style)Application.Current.FindResource("PrimaryButtonStyle"),Margin=new Thickness(0,0,12,0) };buttons.Children.Add(ok);
        buttons.Children.Add(new Button { Content="Cancel",IsCancel=true,Style=(Style)Application.Current.FindResource("GhostButtonStyle") });
        var panel=new StackPanel();layout.Children.Add(new ScrollViewer { Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto });
        SE_Component model=existing??new SE_Component();var fields=new List<CadPropertyFields>();
        showImage.Click+=(_,_)=>ComponentImageWindow.ShowFor(this,ComponentImageCatalog.Resolve(model.GetType().Name,model.Name,model.MyCAD_Model?.Name));
        void Rebuild()
        {
            if(existing==null)model=(SE_Component)Activator.CreateInstance(SystemsLibraryStore.ComponentTypes[(string)types.SelectedItem])!;
            fields.Clear();panel.Children.Clear();var ancestors=new HashSet<object>(ReferenceEqualityComparer.Instance){model};
            foreach(var property in CadPropertyEditing.Properties(model.GetType()).Where(p=>p.Name!=nameof(SE_Component.ID)&&p.Name!=nameof(SE_Component.MySystem)&&p.Name!=nameof(SE_Component.LibraryModel)&&!p.Name.StartsWith("Current",StringComparison.OrdinalIgnoreCase)))
            {
                var setter=property.GetSetMethod(true);
                var field=new CadPropertyFields(property.Name,property.PropertyType,()=>property.GetValue(model),setter==null?null:v=>property.SetValue(model,v),ancestors,showFusionActions:false);
                fields.Add(field);panel.Children.Add(field.View);
            }
        }
        types.SelectionChanged+=(_,_)=>Rebuild();Rebuild();
        ok.Click+=(_,_)=>{try{foreach(var field in fields)field.Apply();save(model);DialogResult=true;}catch(Exception ex)
        {
            error.Text="Could not save component: "+ex.Message;
            // Preserve the stack trace so resource failures can be diagnosed without guessing.
            try
            {
                var folder=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),System.Reflection.Assembly.GetExecutingAssembly().GetName().Name!,"Logs");
                System.IO.Directory.CreateDirectory(folder);
                System.IO.File.AppendAllText(System.IO.Path.Combine(folder,"component-save-errors.log"),DateTime.UtcNow.ToString("O")+Environment.NewLine+ex+Environment.NewLine);
            }
            catch { /* Reporting a save failure must not cause a second UI failure. */ }
        }};
    }
}
