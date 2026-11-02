using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DATCOM;
using PDQStudio.Services;

namespace PDQStudio.Views;

public sealed class DatcomWorkspaceWindow : Window
{
    public event Action? ModelsChanged;
    private readonly DatcomModelsStore store=new();
    private readonly string projectId;
    private readonly ListBox list=new() { DisplayMemberPath="Name", MinHeight=220 };
    private readonly TextBlock status=new() {Foreground=Brushes.Salmon,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,0)};
    public DatcomWorkspaceWindow(string projectId,string projectName)
    {
        this.projectId=projectId; Title="Datcom Workspace"; Width=800;Height=650; MinWidth=500;MinHeight=400;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Background=(Brush)Application.Current.FindResource("DwmShellBrush");
        var grid=new Grid {Margin=new Thickness(24)};grid.RowDefinitions.Add(new RowDefinition {Height=GridLength.Auto});grid.RowDefinitions.Add(new RowDefinition {Height=new GridLength(1,GridUnitType.Star)});grid.RowDefinitions.Add(new RowDefinition {Height=GridLength.Auto});
        var header=new StackPanel();header.Children.Add(new TextBlock {Text="Datcom Workspace",FontSize=24,Foreground=Brushes.White,FontWeight=FontWeights.SemiBold});
        header.Children.Add(new TextBlock {Text="Datcom models for "+projectName,Foreground=Brushes.LightGray,Margin=new Thickness(0,8,0,12)});grid.Children.Add(header);
        Grid.SetRow(list,1);grid.Children.Add(list);
        var footer=new StackPanel {Margin=new Thickness(0,12,0,0)};var buttons=new WrapPanel();
        Button Add(string name,Action action) {var b=new Button {Content=name,Style=(Style)Application.Current.FindResource("GhostButtonStyle"),Margin=new Thickness(0,0,8,0)};b.Click+=(_,_)=> {try {status.Text="";action();}catch(Exception ex){status.Text=ex.Message;}};buttons.Children.Add(b);return b;}
        Add("Create",()=>Edit(null));Add("Edit",()=> {if(list.SelectedItem is DATCOM_Model m) Edit(m); else status.Text="Select a model to edit.";});
        Add("Remove",()=> {if(list.SelectedItem is not DATCOM_Model m){status.Text="Select a model to remove.";return;}if(MessageBox.Show(this,$"Remove '{m.Name}' from this project?", "Remove Datcom Model",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;store.Remove(projectId,m.ID);Refresh();ModelsChanged?.Invoke();});
        Add("Refresh",Refresh);Add("Close",Close);footer.Children.Add(buttons);footer.Children.Add(status);Grid.SetRow(footer,2);grid.Children.Add(footer);Content=grid;
        try {Refresh();}catch(Exception ex){status.Text="Could not load Datcom models: "+ex.Message;}
    }
    private void Refresh() {list.ItemsSource=store.Load(projectId);}
    private void Edit(DATCOM_Model? original)
    {
        var model=original is null?new DATCOM_Model {ID=Guid.NewGuid().ToString(),Name="New Datcom Model"}:DatcomModelSerialization.Clone(original);
        var editor=new DatcomModelEditorWindow(model) {Owner=this};if(editor.ShowDialog()!=true)return;store.Save(projectId,model);Refresh();ModelsChanged?.Invoke();
    }
}

internal sealed class DatcomModelEditorWindow : Window
{
    public DatcomModelEditorWindow(DATCOM_Model model)
    {
        Title="Edit Datcom Model";Width=760;Height=700;WindowStartupLocation=WindowStartupLocation.CenterOwner;Background=(Brush)Application.Current.FindResource("DwmShellBrush");
        var grid=new Grid {Margin=new Thickness(24)};grid.RowDefinitions.Add(new RowDefinition {Height=GridLength.Auto});grid.RowDefinitions.Add(new RowDefinition {Height=new GridLength(1,GridUnitType.Star)});grid.RowDefinitions.Add(new RowDefinition {Height=GridLength.Auto});
        grid.Children.Add(new TextBlock {Text=Title,FontSize=24,Foreground=Brushes.White,Margin=new Thickness(0,0,0,12)});
        var body=new StackPanel();var applyFields=new List<Action>();
        foreach(var p in CadPropertyEditing.Properties(typeof(DATCOM_Model)).Where(p=>p.Name!="ID" && p.SetMethod?.IsPublic==true && CadPropertyEditing.IsScalar(p.PropertyType)))
        {
            var type=Nullable.GetUnderlyingType(p.PropertyType)??p.PropertyType;
            if(type==typeof(bool) || type.IsEnum)
            {
                body.Children.Add(new TextBlock {Text=p.Name,Foreground=Brushes.LightGray,Margin=new Thickness(0,4,0,5)});
                var choices=new ComboBox {ItemsSource=type==typeof(bool)?new object[]{false,true}:Enum.GetValues(type),SelectedItem=p.GetValue(model),IsEditable=false,MaxDropDownHeight=300};
                System.Windows.Automation.AutomationProperties.SetName(choices,p.Name);
                body.Children.Add(choices);
                applyFields.Add(()=> { if(choices.SelectedItem is null)throw new ArgumentException(p.Name+": Select a valid value.");p.SetValue(model,choices.SelectedItem); });
            }
            else
            {
                var field=new CadPropertyFields(p.Name,p.PropertyType,()=>p.GetValue(model),v=>p.SetValue(model,v),showFusionActions:false);
                applyFields.Add(field.Apply);body.Children.Add(field.View);
            }
        }
        var namelistPanel=new GroupBox {Header="Namelists",Foreground=Brushes.White,Margin=new Thickness(0,16,0,0),Padding=new Thickness(12)};
        var namelistBody=new StackPanel();namelistPanel.Content=namelistBody;body.Children.Add(namelistPanel);
        namelistBody.Children.Add(new TextBlock {Text="Namelist type",Foreground=Brushes.LightGray,Margin=new Thickness(0,0,0,4)});
        var types=new ComboBox {ItemsSource=DatcomModelSerialization.NamelistTypes.Where(t=>t.Name!="DATCOM_Group1_Namelist").ToArray(),DisplayMemberPath="Name",MaxDropDownHeight=300};types.SelectedIndex=0;namelistBody.Children.Add(types);
        var namelistList=new ListBox {Height=150,Margin=new Thickness(0,8,0,0),DisplayMemberPath="Label"};namelistBody.Children.Add(namelistList);
        void RefreshNamelists(int selected=-1) {namelistList.ItemsSource=model.Namelists.Select((x,i)=>new DatcomNamelistEntry(i,x.GetType().Name.Replace("DATCOM_", ""))).ToArray();if(selected>=0 && selected<model.Namelists.Count)namelistList.SelectedIndex=selected;}
        var controls=new WrapPanel {Margin=new Thickness(0,8,0,0)};namelistBody.Children.Add(controls);
        var namelistError=new TextBlock {Foreground=Brushes.Salmon,TextWrapping=TextWrapping.Wrap};namelistBody.Children.Add(namelistError);
        void AddNamelistButton(string label,Action action) {var b=new Button {Content=label,Style=(Style)Application.Current.FindResource("GhostButtonStyle"),Margin=new Thickness(0,0,8,4)};b.Click+=(_,_)=>{try{namelistError.Text="";action();}catch(Exception ex){namelistError.Text=ex.Message;}};controls.Children.Add(b);}
        AddNamelistButton("Create",()=>{if(types.SelectedItem is not Type t)throw new InvalidOperationException("Select a namelist type.");var item=(DATCOM_Namelist)Activator.CreateInstance(t)!;var dialog=new DatcomNamelistWindow(item){Owner=this};if(dialog.ShowDialog()!=true)return;model.Namelists.Add(dialog.Value);RefreshNamelists(model.Namelists.Count-1);});
        AddNamelistButton("Edit",()=>{if(namelistList.SelectedItem is not DatcomNamelistEntry entry)throw new InvalidOperationException("Select a namelist to edit.");var dialog=new DatcomNamelistWindow(model.Namelists[entry.Index]){Owner=this};if(dialog.ShowDialog()!=true)return;if(ReferenceEquals(model.CurrentNamelist,model.Namelists[entry.Index]))typeof(DATCOM_Model).GetProperty(nameof(DATCOM_Model.CurrentNamelist))!.SetValue(model,dialog.Value);model.Namelists[entry.Index]=dialog.Value;RefreshNamelists(entry.Index);});
        AddNamelistButton("Remove",()=>{if(namelistList.SelectedItem is not DatcomNamelistEntry entry)throw new InvalidOperationException("Select a namelist to remove.");if(MessageBox.Show(this,"Remove "+entry.Label+" from this model?","Remove Namelist",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;if(ReferenceEquals(model.CurrentNamelist,model.Namelists[entry.Index]))typeof(DATCOM_Model).GetProperty(nameof(DATCOM_Model.CurrentNamelist))!.SetValue(model,null);model.Namelists.RemoveAt(entry.Index);RefreshNamelists();});
        RefreshNamelists();
        var scroll=new ScrollViewer {Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};Grid.SetRow(scroll,1);grid.Children.Add(scroll);
        var footer=new StackPanel();var buttons=new StackPanel {Orientation=Orientation.Horizontal,Margin=new Thickness(0,12,0,0)};var error=new TextBlock {Foreground=Brushes.Salmon,TextWrapping=TextWrapping.Wrap};
        var save=new Button {Content="Save",Style=(Style)Application.Current.FindResource("PrimaryButtonStyle"),Margin=new Thickness(0,0,8,0)};save.Click+=(_,_)=> {try {foreach(var apply in applyFields)apply();ArgumentException.ThrowIfNullOrWhiteSpace(model.Name);DialogResult=true;}catch(Exception ex){error.Text=ex.Message;}};
        buttons.Children.Add(save);buttons.Children.Add(new Button {Content="Cancel",IsCancel=true,Style=(Style)Application.Current.FindResource("GhostButtonStyle")});footer.Children.Add(buttons);footer.Children.Add(error);Grid.SetRow(footer,2);grid.Children.Add(footer);Content=grid;
    }
}

internal sealed record DatcomNamelistEntry(int Index,string Label);
