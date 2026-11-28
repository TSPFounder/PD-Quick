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
    private IReadOnlyDictionary<string, CAD.CAD_Assembly>? _savedAssemblies;
    private string? _draftDesignName;

    private void OpenObjectLinkedWork_Click(object sender, RoutedEventArgs e) => LinkedWorkLauncher.Show(this, _viewModel.ProjectId, "Design", _viewModel.DesignId, _viewModel.DesignName);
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
        _draftDesignName = null;
        var model=_viewModel.Model;var type=model.GetType();
        var ancestors=new HashSet<object>(ReferenceEqualityComparer.Instance){model};
        var properties = CadPropertyEditing.Properties(type).ToArray();
        var representation = properties.FirstOrDefault(p => p.Name == "MyModel" && p.PropertyType == typeof(CAD.CAD_Model));
        var designName = representation is null ? null :
            properties.FirstOrDefault(p => p.Name == "Name") ?? properties.FirstOrDefault(p => p.Name == "Title");
        DesignNameEditor.Content = null;
        DesignNameEditor.Visibility = designName is null ? Visibility.Collapsed : Visibility.Visible;
        DesignNameText.Visibility = designName is null ? Visibility.Visible : Visibility.Collapsed;
        foreach(var property in properties.Where(p=>p.Name is not ("AssemblyId" or "ConfigurationItemId"))
            .OrderBy(p=>p.Name=="ManufacturingTools" ? 1 : 0))
        {
            var setter=property.GetSetMethod(true);
            if (property == designName)
            {
                var nameField = new CadPropertyFields("PD Quick Design Name", property.PropertyType,
                    () => property.GetValue(model) ?? _viewModel.DesignName,
                    setter is null ? null : value => property.SetValue(model, value));
                _fields.Add(nameField);
                DesignNameEditor.Content = nameField.View;
                if (model is CAD.CAD_Assembly assembly)
                    nameField.View.AddHandler(TextBox.TextChangedEvent, new TextChangedEventHandler((_, args) =>
                    {
                        if (args.OriginalSource is not TextBox input) return;
                        _draftDesignName = input.Text;
                        if (AssemblyTree.Items.Count > 0 && AssemblyTree.Items[0] is TreeViewItem root)
                            root.Header = AssemblyNodeLabel(input.Text, _viewModel.DesignName,
                                assembly.IsConfigurationItem ? "Configuration Item" : "Assembly");
                    }));
                continue;
            }
            Func<Type,object?>? addExisting=null;
            if(property.Name=="MySubassemblies" && model is CAD.CAD_Assembly parent)
                addExisting=_=>AddExistingSubassembly(parent);
            else if(property.Name=="ManufacturingTools")
                addExisting=_=>AddExistingManufacturingTool((System.Collections.IList)property.GetValue(model)!);
            var field=new CadPropertyFields(property == representation ? "CAD Representation" : property.Name,
                property.PropertyType,()=>property.GetValue(model),
                setter is null?null:value=>property.SetValue(model,value),ancestors,selectExisting:SelectExisting,
                addExistingItem:addExisting,existingItemLabel:property.Name=="ManufacturingTools"?"Add Existing Item":"Add Existing",
                selectFusionModel:property == representation ? SelectFusionModel : null,
                collectionChanged: model is CAD.CAD_Assembly && property.Name is ("MySubassemblies" or "MyComponents")
                    ? UpdateAssemblyStructure : null);
            _fields.Add(field);PropertyFieldsPanel.Children.Add(field.View);
        }
        UpdateAssemblyStructure();
    }

    private void UpdateAssemblyStructure()
    {
        AssemblyTree.Items.Clear();
        AssemblyStructure.Visibility = _viewModel.Model is CAD.CAD_Assembly ? Visibility.Visible : Visibility.Collapsed;
        if (_viewModel.Model is not CAD.CAD_Assembly assembly) return;

        try
        {
            var ancestors = new HashSet<CAD.CAD_Assembly>(ReferenceEqualityComparer.Instance);
            var ancestorIds = new HashSet<string>(StringComparer.Ordinal);
            TreeViewItem BuildNode(CAD.CAD_Assembly reference, bool root = false)
            {
                var id = reference.AssemblyId;
                var model = reference;
                if (!root && !string.IsNullOrWhiteSpace(id))
                {
                    _savedAssemblies ??= _viewModel.LoadProjectAssemblies()
                        .ToDictionary(row => row.Id, row => (CAD.CAD_Assembly)row.Model, StringComparer.Ordinal);
                    if (reference.MySubassemblies is not { Count: > 0 } && reference.MyComponents is not { Count: > 0 })
                        model = _savedAssemblies.GetValueOrDefault(id) ?? reference;
                }

                var kind = reference.IsConfigurationItem || model.IsConfigurationItem ? "Configuration Item" : "Assembly";
                var title = root
                    ? AssemblyNodeLabel(_draftDesignName ?? model.Name, _viewModel.DesignName, kind)
                    : AssemblyNodeLabel(reference.Name ?? model.Name, "Unnamed assembly", kind);
                var node = new TreeViewItem { Header = title, IsExpanded = root };
                if (ancestors.Contains(model) || (id is not null && ancestorIds.Contains(id)))
                {
                    node.Header = $"{title} (circular reference)";
                    return node;
                }

                ancestors.Add(model);
                if (id is not null) ancestorIds.Add(id);
                foreach (var child in model.MySubassemblies ?? [])
                    if (child is not null) node.Items.Add(BuildNode(child));
                foreach (var component in model.MyComponents ?? [])
                    if (component is not null)
                        node.Items.Add(new TreeViewItem
                        {
                            Header = string.IsNullOrWhiteSpace(component.Name)
                                ? "Unnamed component"
                                : $"{component.Name} (Component)"
                        });
                ancestors.Remove(model);
                if (id is not null) ancestorIds.Remove(id);
                return node;
            }

            AssemblyTree.Items.Add(BuildNode(assembly, root: true));
        }
        catch (Exception ex)
        {
            AssemblyTree.Items.Add(new TreeViewItem { Header = "Could not load the assembly structure.", ToolTip = ex.Message });
        }
    }

    private static string AssemblyNodeLabel(string? name, string fallback, string kind) =>
        $"{(string.IsNullOrWhiteSpace(name) ? fallback : name)} ({kind})";

    private CAD.CAD_FusionModelReference? SelectFusionModel(CAD.CAD_FusionModelReference? current)
    {
        var parent = _viewModel.SavedParentFusionModel();
        if (parent is null && !_viewModel.HasLinkedFusionProject)
            throw new InvalidOperationException("Link a Fusion project before selecting a Fusion model.");

        var projectId = parent?.ProjectId ?? _viewModel.FusionProjectId;
        var projectLabel = parent is null ? _viewModel.FusionProjectName : $"Fusion project containing {parent.Name}";
        var picker = new ExistingFusionModelWindow(projectLabel, current?.DocumentId,
            () => _viewModel.ListFusionModelsAsync(projectId, parent?.DocumentId)) { Owner = this };
        if (picker.ShowDialog() != true || picker.SelectedModel is not { } file) return null;
        _viewModel.Status = $"Selected {file.Name}. Click Save to keep the Fusion model link.";
        return new(projectId, file.Id, file.Name);
    }

    private object? AddExistingManufacturingTool(System.Collections.IList items)
    {
        var used=items.OfType<CAD.ManufacturingTool>().Select(t=>t.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var tools=new ManufacturingToolStore().Load(_viewModel.ProjectId).Where(t=>!used.Contains(t.Id)).ToList();
        var popup=new ExistingManufacturingToolWindow(tools){Owner=this};
        if(popup.ShowDialog()!=true || popup.SelectedTool is not { } tool)return null;
        items.Add(tool);
        return tool;
    }

    private object? AddExistingSubassembly(CAD.CAD_Assembly parent)
    {
        var existing = parent.MySubassemblies;
        var choices = new FusionCadObjectStore().SubassemblyChoices(_viewModel.ProjectId, _viewModel.DesignId)
            .Where(choice => choice.Model is CAD.CAD_Assembly candidate && !existing.Any(child =>
                child.AssemblyId == candidate.AssemblyId || (candidate.ConfigurationItemId is not null
                    && child.ConfigurationItemId == candidate.ConfigurationItemId))).ToArray();
        var popup=new ExistingDesignAssemblyWindow(choices,selectChild:true){Owner=this};
        if(popup.ShowDialog()!=true || popup.SelectedAssembly is not { } child)return null;
        child.IsSubAssembly=true;
        child.MyParentAssembly=new CAD.CAD_Assembly {AssemblyId=parent.AssemblyId,Name=parent.Name,Version=parent.Version,Description=parent.Description};
        parent.MySubassemblies.Add(child);
        return child;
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
            var assemblies=new FusionCadObjectStore().AssemblyDesignChoices(_viewModel.ProjectId,_viewModel.DesignId);
            var popup=new ExistingDesignAssemblyWindow(assemblies){Owner=this};
            return popup.ShowDialog()==true?popup.SelectedAssembly:null;
        }
        return null;
    }

    private void ApplyFields()
    {
        foreach(var field in _fields)field.Apply();
    }

    private void EditGeometry_Click(object sender,RoutedEventArgs e)
    {
        try
        {
            var draft=_viewModel.CreateGeometryDraft();
            var dialog=new CadGeometryWindow(draft,_viewModel.SavedStations,_viewModel.FusionProjectId,
                _viewModel.FusionProjectName,_viewModel.DesignId,_viewModel.DesignName) { Owner=this };
            if(dialog.ShowDialog()==true)
            {
                _viewModel.SetGeometryDraft(draft);
                _viewModel.Status="Geometry changes are staged. Click Save to store them with the design.";
            }
        }
        catch(Exception ex) { _viewModel.Status="Could not open CAD geometry: "+ex.Message; }
    }

    private void Save_Click(object sender,RoutedEventArgs e)
    {
        try{ApplyFields();_viewModel.Save(_viewModel.Model);DialogResult=true;}
        catch(Exception ex){_viewModel.Status="Could not save the design: "+ex.Message;}
    }

    private void VerifyInterface_Click(object sender,RoutedEventArgs e)
    {
        try
        {
            ApplyFields();
            var interfaces=_viewModel.Model switch
            {
                CAD.CAD_Assembly assembly=>assembly.MyInterfaces,
                CAD.CAD_Part part=>part.MyInterfaces,
                _=>new List<CAD.CAD_Interface>()
            };
            new FusionInterfaceVerificationWindow(interfaces,_viewModel.FusionProjectId,_viewModel.FusionProjectName) { Owner=this }.ShowDialog();
        }
        catch(Exception ex) { _viewModel.Status="Could not open interface verification: "+ex.Message; }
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
    public ExistingDesignAssemblyWindow(IReadOnlyList<FusionCadObject> assemblies,bool selectChild=false)
    {
        Title=selectChild?"Add Existing Subassembly":"Add Existing Assembly";Width=600;Height=520;MinWidth=460;MinHeight=360;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Background=(Brush)Application.Current.FindResource("DwmShellBrush");
        var layout=new DockPanel { Margin=new Thickness(24) };Content=layout;
        var panel=new StackPanel();DockPanel.SetDock(panel,Dock.Top);layout.Children.Add(panel);
        panel.Children.Add(new TextBlock { Text=Title,FontSize=24,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White });
        panel.Children.Add(new TextBlock { Text=selectChild?"Select an assembly design or Configuration Item from this project.":"Select one of this project's assembly designs to use as the parent assembly.",Foreground=Brushes.LightGray,Margin=new Thickness(0,8,0,12),TextWrapping=TextWrapping.Wrap });
        var list=new ListBox { ItemsSource=assemblies,DisplayMemberPath="Name",Background=Brushes.Transparent,Foreground=Brushes.White };
        ScrollViewer.SetVerticalScrollBarVisibility(list,ScrollBarVisibility.Auto);
        ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Auto);
        var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);layout.Children.Add(footer);
        var status=new TextBlock { Foreground=Brushes.LightGray,Margin=new Thickness(0,8,0,0),
            Text=selectChild ? $"{assemblies.Count} subassembly choices available." : assemblies.Count==0?"This project has no other assembly designs.":$"{assemblies.Count} assemblies available." };
        footer.Children.Add(status);
        var buttons=new StackPanel { Orientation=Orientation.Horizontal,Margin=new Thickness(0,18,0,0) };
        var save=new Button { Content="Save",Style=(Style)Application.Current.FindResource("PrimaryButtonStyle"),Margin=new Thickness(0,0,8,0) };
        void Select()
        {
            if(list.SelectedItem is not FusionCadObject selected || selected.Model is not CAD.CAD_Assembly assembly)
            { status.Text=selectChild ? "Select a subassembly." : "Select an assembly.";return; }
            SelectedAssembly=assembly;DialogResult=true;
        }
        save.Click+=(_,_)=>Select();list.MouseDoubleClick+=(_,_)=>Select();
        buttons.Children.Add(save);buttons.Children.Add(new Button { Content="Cancel",IsCancel=true,Style=(Style)Application.Current.FindResource("GhostButtonStyle") });
        footer.Children.Add(buttons);layout.Children.Add(list);
    }
}

internal sealed class ExistingDesignSystemWindow : Window
{
    public SE_System? SelectedSystem { get; private set; }
    public ExistingDesignSystemWindow(IReadOnlyList<SE_System> systems)
    {
        Title="Add Existing System";Width=650;Height=580;MinWidth=460;MinHeight=380;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Background=(Brush)Application.Current.FindResource("DwmShellBrush");
        // A bounded fill area gives the list a viewport instead of growing a StackPanel off screen.
        var layout=new DockPanel { Margin=new Thickness(24) };Content=layout;
        var header=new StackPanel();DockPanel.SetDock(header,Dock.Top);layout.Children.Add(header);
        header.Children.Add(new TextBlock { Text="Add Existing System",FontSize=24,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White });
        header.Children.Add(new TextBlock { Text="Select one of this project's systems.",Foreground=Brushes.LightGray,Margin=new Thickness(0,8,0,12) });
        var filterRow=new StackPanel { Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,12) };header.Children.Add(filterRow);
        filterRow.Children.Add(new TextBlock { Text="WBS Level",Foreground=Brushes.LightGray,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,12,0) });
        var filter=new ComboBox { ItemsSource=SystemWbsLevel.Options(systems),SelectedItem="All",Width=160 };
        System.Windows.Automation.AutomationProperties.SetName(filter,"WBS Level");filterRow.Children.Add(filter);

        var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);layout.Children.Add(footer);
        var status=new TextBlock { Foreground=Brushes.LightGray,Margin=new Thickness(0,8,0,0),TextWrapping=TextWrapping.Wrap };footer.Children.Add(status);
        var buttons=new StackPanel { Orientation=Orientation.Horizontal,Margin=new Thickness(0,12,0,0) };footer.Children.Add(buttons);
        var save=new Button { Content="Save",IsEnabled=false,Style=(Style)Application.Current.FindResource("PrimaryButtonStyle"),Margin=new Thickness(0,0,8,0) };
        buttons.Children.Add(save);buttons.Children.Add(new Button { Content="Cancel",IsCancel=true,Style=(Style)Application.Current.FindResource("GhostButtonStyle") });
        var list=new ListBox { DisplayMemberPath="Name",Background=Brushes.Transparent,Foreground=Brushes.White };
        ScrollViewer.SetVerticalScrollBarVisibility(list,ScrollBarVisibility.Auto);
        ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Auto);
        System.Windows.Automation.AutomationProperties.SetName(list,"Available Systems");layout.Children.Add(list);
        void Filter()
        {
            var selectedId=(list.SelectedItem as SE_System)?.ID;
            var level=filter.SelectedItem as string??"All";
            var rows=systems.Where(s=>level=="All" || (level=="None" ? SystemWbsLevel.GetLevel(s)<=0 : SystemWbsLevel.GetLevel(s).ToString(System.Globalization.CultureInfo.InvariantCulture)==level)).ToList();
            list.ItemsSource=rows;list.SelectedItem=rows.FirstOrDefault(s=>s.ID==selectedId);
            save.IsEnabled=list.SelectedItem is SE_System;
            status.Text=systems.Count==0?"This project has no available systems.":$"{rows.Count} of {systems.Count} systems shown (WBS Level: {level}).";
        }
        filter.SelectionChanged+=(_,_)=>Filter();list.SelectionChanged+=(_,_)=>save.IsEnabled=list.SelectedItem is SE_System;
        void Select(){if(list.SelectedItem is not SE_System selected){status.Text="Select a system.";return;}SelectedSystem=selected;DialogResult=true;}
        save.Click+=(_,_)=>Select();list.MouseDoubleClick+=(_,_)=>{if(list.SelectedItem is SE_System)Select();};
        Filter();
    }

}
