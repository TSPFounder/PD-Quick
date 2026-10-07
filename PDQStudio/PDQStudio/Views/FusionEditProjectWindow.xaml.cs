using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PDQStudio.Services;
using PDQStudio.ViewModels;
using SE_Library;

namespace PDQStudio.Views;

public partial class FusionEditProjectWindow : Window
{
    private readonly FusionEditProjectViewModel _viewModel;
    private readonly List<CadPropertyFields> _fields=[];

    public FusionEditProjectWindow(FusionEditProjectViewModel viewModel)
    {
        InitializeComponent();DataContext=_viewModel=viewModel;
        BuildFields();
        viewModel.ModelChanged+=(_,_)=>BuildFields();
        Loaded+=async(_,_)=>await viewModel.InitializeAsync();
    }

    private void BuildFields()
    {
        PropertyFieldsPanel.Children.Clear();_fields.Clear();
        var model=_viewModel.Model;var type=model.GetType();
        var ancestors=new HashSet<object>(ReferenceEqualityComparer.Instance){model};
        foreach(var property in CadPropertyEditing.Properties(type))
        {
            var setter=property.GetSetMethod(true);
            var field=new CadPropertyFields(property.Name,property.PropertyType,()=>property.GetValue(model),
                setter is null?null:value=>property.SetValue(model,value),ancestors,selectExisting:SelectExisting);
            _fields.Add(field);PropertyFieldsPanel.Children.Add(field.View);
        }
    }

    private object? SelectExisting(Type type)
    {
        if(type==typeof(SE_System))
        {
            var systems=new SystemsLibraryStore().Load(_viewModel.ProjectId);
            var popup=new ExistingDesignSystemWindow(systems){Owner=this};
            return popup.ShowDialog()==true?popup.SelectedSystem:null;
        }
        if(type==typeof(CAD.CAD_Assembly))
        {
            var assemblies=new FusionCadObjectStore().LoadForProject(_viewModel.ProjectId,"Assembly")
                .Where(item=>item.DesignId!=_viewModel.DesignId).ToList();
            var popup=new ExistingDesignAssemblyWindow(assemblies){Owner=this};
            return popup.ShowDialog()==true?popup.SelectedAssembly:null;
        }
        return null;
    }

    private void ApplyFields()
    {
        foreach(var field in _fields)field.Apply();
    }

    private void Save_Click(object sender,RoutedEventArgs e)
    {
        try{ApplyFields();_viewModel.Save(_viewModel.Model);DialogResult=true;}
        catch(Exception ex){_viewModel.Status="Could not save the design: "+ex.Message;}
    }

    private async void AddToCad_Click(object sender,RoutedEventArgs e)
    {
        try{ApplyFields();await _viewModel.AddToCadAsync(_viewModel.Model);}
        catch(Exception ex){_viewModel.Status="Could not add the design to CAD: "+ex.Message;}
    }
}

internal sealed class ExistingDesignAssemblyWindow : Window
{
    public CAD.CAD_Assembly? SelectedAssembly { get; private set; }
    public ExistingDesignAssemblyWindow(IReadOnlyList<FusionCadObject> assemblies)
    {
        Title="Add Existing Assembly";Width=600;Height=520;MinWidth=460;MinHeight=360;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Background=(Brush)Application.Current.FindResource("DwmShellBrush");
        var panel=new StackPanel { Margin=new Thickness(24) };
        panel.Children.Add(new TextBlock { Text="Add Existing Assembly",FontSize=24,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White });
        panel.Children.Add(new TextBlock { Text="Select one of this project's saved CAD assemblies to use as the parent assembly.",Foreground=Brushes.LightGray,Margin=new Thickness(0,8,0,12),TextWrapping=TextWrapping.Wrap });
        var list=new ListBox { ItemsSource=assemblies,DisplayMemberPath="Name",MinHeight=250,Background=Brushes.Transparent,Foreground=Brushes.White };
        panel.Children.Add(list);
        var status=new TextBlock { Foreground=Brushes.LightGray,Margin=new Thickness(0,8,0,0),
            Text=assemblies.Count==0?"This project has no other saved CAD assemblies.":$"{assemblies.Count} assemblies available." };
        panel.Children.Add(status);
        var buttons=new StackPanel { Orientation=Orientation.Horizontal,Margin=new Thickness(0,18,0,0) };
        var save=new Button { Content="Save",Style=(Style)Application.Current.FindResource("PrimaryButtonStyle"),Margin=new Thickness(0,0,8,0) };
        void Select()
        {
            if(list.SelectedItem is not FusionCadObject selected || selected.Model is not CAD.CAD_Assembly assembly)
            { status.Text="Select an assembly.";return; }
            SelectedAssembly=assembly;DialogResult=true;
        }
        save.Click+=(_,_)=>Select();list.MouseDoubleClick+=(_,_)=>Select();
        buttons.Children.Add(save);buttons.Children.Add(new Button { Content="Cancel",IsCancel=true,Style=(Style)Application.Current.FindResource("GhostButtonStyle") });
        panel.Children.Add(buttons);Content=panel;
    }
}

internal sealed class ExistingDesignSystemWindow : Window
{
    public SE_System? SelectedSystem { get; private set; }
    public ExistingDesignSystemWindow(IReadOnlyList<SE_System> systems)
    {
        Title="Add Existing System";Width=600;Height=520;MinWidth=460;MinHeight=360;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Background=(Brush)Application.Current.FindResource("DwmShellBrush");
        var panel=new StackPanel { Margin=new Thickness(24) };
        panel.Children.Add(new TextBlock { Text="Add Existing System",FontSize=24,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White });
        panel.Children.Add(new TextBlock { Text="Select one of this project's systems.",Foreground=Brushes.LightGray,Margin=new Thickness(0,8,0,12) });
        var list=new ListBox { ItemsSource=systems,DisplayMemberPath="Name",MinHeight=250,Background=Brushes.Transparent,Foreground=Brushes.White };
        panel.Children.Add(list);
        var status=new TextBlock { Foreground=Brushes.LightGray,Margin=new Thickness(0,8,0,0),
            Text=systems.Count==0?"This project has no systems.":$"{systems.Count} systems available." };
        panel.Children.Add(status);
        var buttons=new StackPanel { Orientation=Orientation.Horizontal,Margin=new Thickness(0,18,0,0) };
        var save=new Button { Content="Save",Style=(Style)Application.Current.FindResource("PrimaryButtonStyle"),Margin=new Thickness(0,0,8,0) };
        save.Click+=(_,_)=>{if(list.SelectedItem is not SE_System selected){status.Text="Select a system.";return;}SelectedSystem=selected;DialogResult=true;};
        list.MouseDoubleClick+=(_,_)=>{if(list.SelectedItem is SE_System selected){SelectedSystem=selected;DialogResult=true;}};
        buttons.Children.Add(save);buttons.Children.Add(new Button { Content="Cancel",IsCancel=true,Style=(Style)Application.Current.FindResource("GhostButtonStyle") });
        panel.Children.Add(buttons);Content=panel;
    }
}
