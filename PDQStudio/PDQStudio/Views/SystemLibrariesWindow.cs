using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Views;

internal sealed class SystemLibrariesWindow : Window
{
    private readonly SystemsLibraryStore store;
    private readonly string projectId;
    private readonly Action<string> saved;
    private readonly TabControl tabs=new();
    private readonly HierarchyEditor draft;
    private readonly TextBlock status=new(){Foreground=Brushes.Salmon,TextWrapping=TextWrapping.Wrap};
    private readonly Button save;
    private readonly CheckBox saveJson=new(){Content="Save JSON files",IsChecked=true,Foreground=Brushes.LightGray,Margin=new Thickness(0,8,0,0)};
    private bool saving;
    private readonly SE_System? parentSystem;

    public SystemLibrariesWindow(SystemsLibraryStore store,string projectId,Action<string> saved, SE_System? parentSystem = null, Func<Window, bool>? addComponent = null)
    {
        this.parentSystem = parentSystem;
        this.store=store;this.projectId=projectId;this.saved=saved;
        Title = "Build Hierarchy";Width=1250;Height=850;MinWidth=850;MinHeight=550;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Background=(Brush)Application.Current.FindResource("DwmShellBrush");
        tabs.Background=(Brush)Application.Current.FindResource("DwmCardBrush");
        var dock=new DockPanel{Margin=new Thickness(24),Background=Background};Content=dock;
        var header=new StackPanel();DockPanel.SetDock(header,Dock.Top);dock.Children.Add(header);
        header.Children.Add(new TextBlock{Text=parentSystem is null ? Title : $"{Title} — {parentSystem.Name}",FontSize=26,Foreground=Brushes.White});
        header.Children.Add(new TextBlock{Text="Build a SoI → Configuration Item → Subsystem hierarchy. Select a tree item, choose a library class, and click Add Selected Object. Switch library tabs on the right to mix objects in one hierarchy. Save creates the entire system and all its objects in this project." + (parentSystem is null ? "" : $" The new hierarchy will be attached to {parentSystem.Name}. Add Component opens the component editor and saves directly to this system."),Foreground=Brushes.LightGray,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,16)});
        var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);dock.Children.Add(footer);footer.Children.Add(status);
        footer.Children.Add(saveJson);
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,12,0,0)};footer.Children.Add(buttons);
        save=MakeButton("Save",Save);buttons.Children.Add(save);buttons.Children.Add(MakeButton("Close",()=>Close()));
        if (addComponent is not null)
            buttons.Children.Insert(0, MakeButton("Add Component", () =>
            {
                if (saving) return;
                try
                {
                    if (addComponent(this)) status.Text = $"Component added to {parentSystem?.Name}.";
                }
                catch (Exception ex) { Report(ex); }
            }));

        var libraries = SystemLibraryCatalog.Load()
            .Where(library => !string.Equals(library.Assembly, "SolidPropulsionToolkit", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(library.Assembly, "MissileDatcomLibrary2", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        draft=new HierarchyEditor(libraries,tabs,Report,store,projectId,parentSystem?.ID);
        dock.Children.Add(draft.View);
        Closing+=(_,e)=>{if(saving)e.Cancel=true;};UpdateSave();
    }
    private void Report(Exception ex)=>status.Text=ex.GetBaseException().Message;
    private void UpdateSave()=>save.IsEnabled=!saving&&!draft.Saved;
    private async void Save()
    {
        if(draft.Saved)return;
        try
        {
            draft.Apply();SystemLibraryNode.Validate(draft.Root);
            var exportJson=saveJson.IsChecked==true;
            saving=true;saveJson.IsEnabled=false;draft.View.IsEnabled=false;UpdateSave();status.Text="Saving system hierarchy…";
            var id=await Task.Run(()=>store.SaveLibraryHierarchy(projectId,draft.Root,exportJson,message=>Dispatcher.BeginInvoke(new Action(()=>status.Text=message)), parentSystem));
            draft.Saved=true;draft.View.IsEnabled=false;saved(id);status.Text=$"Saved {draft.Root.System.Name}. It and all its library objects are available in this project."+(exportJson?"":" JSON files were not exported; object properties are saved in the database.");
        }
        catch(Exception ex){Report(ex);}
        finally{saving=false;saveJson.IsEnabled=!draft.Saved;draft.View.IsEnabled=!draft.Saved;UpdateSave();}
    }
    private static Button MakeButton(string text,Action action)
    {
        var button=new Button{Content=text,Style=(Style)Application.Current.FindResource("GhostButtonStyle"),Margin=new Thickness(0,4,10,4)};
        button.Click+=(_,_)=>action();return button;
    }

    private sealed class HierarchyEditor
    {
        public FrameworkElement View {get;}
        public SystemLibraryNode Root {get;}
        public bool Saved {get;set;}
        private readonly TreeView tree=new(){Foreground=Brushes.White};
        private readonly TextBox name=new();
        private readonly TextBox description=new(){AcceptsReturn=true,Height=55,TextWrapping=TextWrapping.Wrap};
        private readonly ListBox objects=new(){DisplayMemberPath="Name"};
        private readonly List<SystemLibraryType> types=[];
        private readonly Action<Exception> report;
        private readonly SystemsLibraryStore store;
        private readonly string projectId;
        private readonly string? parentSystemId;
        private SystemLibraryNode selected;
        private TreeViewItem? selectedTree;
        public HierarchyEditor(IReadOnlyList<SystemLibraryDefinition> libraries,TabControl tabs,Action<Exception> report,SystemsLibraryStore store,string projectId,string? parentSystemId)
        {
            this.store=store;this.projectId=projectId;
            this.parentSystemId=parentSystemId;this.report=report;Root=new("New System",SE_System.SystemTypeEnum.SoI);selected=Root;name.Text=Root.System.Name;
            var card=(Brush)Application.Current.FindResource("DwmCardBrush");
            tree.Background=card;objects.Background=card;objects.Foreground=Brushes.White;
            tree.Resources[SystemColors.InactiveSelectionHighlightBrushKey]=new SolidColorBrush(Color.FromRgb(32,66,85));
            tree.Resources[SystemColors.InactiveSelectionHighlightTextBrushKey]=Brushes.White;
            var grid=new Grid{Margin=new Thickness(12)};View=grid;
            grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
            grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(10)});
            grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
            var left=new DockPanel();grid.Children.Add(left);
            var controls=new StackPanel();DockPanel.SetDock(controls,Dock.Top);left.Children.Add(controls);
            controls.Children.Add(Label("System hierarchy"));
            var commands=new WrapPanel();controls.Children.Add(commands);
            commands.Children.Add(MakeButton("Add Configuration Item",()=>Run(()=>Add(false))));
            commands.Children.Add(MakeButton("Add Subsystem",()=>Run(()=>Add(true))));
            commands.Children.Add(MakeButton("Add Existing System",()=>Run(AddExisting)));
            commands.Children.Add(MakeButton("Remove",()=>Run(Remove)));
            controls.Children.Add(Label("Selected item name"));controls.Children.Add(name);
            controls.Children.Add(Label("Description"));controls.Children.Add(description);
            controls.Children.Add(MakeButton("Edit Object Properties",()=>Run(Edit)));
            left.Children.Add(tree);
            var right=new DockPanel();Grid.SetColumn(right,2);grid.Children.Add(right);
            var searchPanel=new StackPanel();DockPanel.SetDock(searchPanel,Dock.Top);right.Children.Add(searchPanel);
            searchPanel.Children.Add(tabs);
            var availableLabel=Label("Available Objects");searchPanel.Children.Add(availableLabel);
            var search=new TextBox{Margin=new Thickness(0,4,0,12)};searchPanel.Children.Add(search);
            System.Windows.Automation.AutomationProperties.SetName(search,"Search available library objects");
            var add=MakeButton("Add Selected Object",()=>Run(Place));DockPanel.SetDock(add,Dock.Bottom);right.Children.Add(add);
            right.Children.Add(objects);
            var libraryStatus=Label("");searchPanel.Children.Add(libraryStatus);
            void Filter()=>objects.ItemsSource=types.Where(t=>(t.Type.FullName??t.Name).Contains(search.Text,StringComparison.OrdinalIgnoreCase)).ToList();
            void LoadLibrary()
            {
                if((tabs.SelectedItem as TabItem)?.Tag is not SystemLibraryDefinition library)return;
                types.Clear();objects.SelectedItem=null;libraryStatus.Text="";
                availableLabel.Text="Available Objects — "+library.Name;
                try{types.AddRange(SystemLibraryCatalog.Types(library));if(types.Count==0)libraryStatus.Text="No constructible object classes are available in this library.";}
                catch(Exception ex){libraryStatus.Text="Could not load library: "+ex.GetBaseException().Message;}
                Filter();
            }
            tabs.SelectionChanged+=(_,e)=>{if(e.Source==tabs)LoadLibrary();};
            foreach(var library in libraries)tabs.Items.Add(new TabItem{Header=library.Name,Tag=library});
            tabs.SelectedIndex=0;LoadLibrary();
            search.TextChanged+=(_,_)=>Filter();
            objects.MouseDoubleClick+=(_,_)=>Run(Place);
            tree.SelectedItemChanged+=(_,_)=>
            {
                if(tree.SelectedItem is not TreeViewItem item)return;
                Apply();selectedTree=item;selected=(SystemLibraryNode)item.Tag;name.Text=selected.System.Name;description.Text=selected.System.Description??"";name.IsReadOnly=description.IsReadOnly=selected.IsExisting;
            };
            Rebuild(Root);
        }
        private static TextBlock Label(string text)=>new(){Text=text,Foreground=Brushes.LightGray,Margin=new Thickness(0,5,0,5),TextWrapping=TextWrapping.Wrap};
        private void Run(Action action){try{Apply();action();}catch(Exception ex){report(ex);}}
        public void Apply(){selected.System.Name=name.Text;selected.System.Description=description.Text;if(selectedTree is not null)selectedTree.Header=selected.Label;}
        private void Add(bool subsystem)
        {
            if(subsystem&&selected.System.SystemType==SE_System.SystemTypeEnum.SoI)throw new ArgumentException("Select a Configuration Item before adding a subsystem.");
            var parent=subsystem?selected:Root;
            var node=new SystemLibraryNode(subsystem?"New Subsystem":"New Configuration Item",subsystem?SE_System.SystemTypeEnum.Subsystem:SE_System.SystemTypeEnum.ConfigurationItem);
            parent.Children.Add(node);Rebuild(node);
        }
        private void AddExisting()
        {
            var ids=new HashSet<string>();
            void Collect(SystemLibraryNode node){ids.Add(node.System.ID!);foreach(var child in node.Children)Collect(child);}
            Collect(Root);
            if(parentSystemId is not null)ids.Add(parentSystemId);
            var popup=new ExistingDesignSystemWindow(store.LoadLibrarySystemChoices(projectId).Where(s=>!ids.Contains(s.ID!)).ToList()){Owner=Window.GetWindow(View)};
            if(popup.ShowDialog()!=true||popup.SelectedSystem is not {ID:{ } id})return;
            var branch=store.LoadLibraryExistingSystem(projectId,id);
            bool Overlaps(SystemLibraryNode node)=>ids.Contains(node.System.ID!)||node.Children.Any(Overlaps);
            if(Overlaps(branch))throw new InvalidOperationException("This system or one of its subsystems is already in the tree. Select another system.");
            selected.Children.Add(branch);Rebuild(branch);
        }
        private void Place()
        {
            if(objects.SelectedItem is not SystemLibraryType item)throw new ArgumentException("Select an available object first.");
            var model=CadPropertyEditing.Create(item.Type);
            var popup=new LibraryObjectWindow(item.Name,model,item.Name){Owner=Window.GetWindow(View)};
            if(popup.ShowDialog()!=true)return;
            AddObject(item,model,popup.ObjectName);
        }
        private void AddObject(SystemLibraryType item,object model,string objectName)
        {
            var kind=selected==Root?SE_System.SystemTypeEnum.ConfigurationItem:SE_System.SystemTypeEnum.Subsystem;
            var node=new SystemLibraryNode(objectName,kind,item,model);
            selected.Children.Add(node);Rebuild(node);
        }
        private void Edit()
        {
            if(selected.Model is null)throw new ArgumentException("This is a system container. Edit its name and description above, or add a library object to it.");
            var copy=ObjectPropertyColumns.DeserializeObject(ObjectPropertyColumns.SerializeObject(selected.Model),selected.Model.GetType());
            var popup=new LibraryObjectWindow(selected.ObjectType!.Name,copy,selected.System.Name!){Owner=Window.GetWindow(View)};
            if(popup.ShowDialog()!=true)return;
            // Replace the detached draft while retaining its system identity and descendants.
            var replacement=new SystemLibraryNode(popup.ObjectName,selected.System.SystemType,selected.ObjectType,copy);
            replacement.System.ID=selected.System.ID;replacement.System.Description=selected.System.Description;
            foreach(var child in selected.Children)replacement.Children.Add(child);
            var parent=FindParent(Root,selected)!;var index=parent.Children.IndexOf(selected);parent.Children[index]=replacement;Rebuild(replacement);
        }
        private void Remove()
        {
            if(selected==Root)throw new ArgumentException("The SoI root cannot be removed.");
            if(!RemovalConfirmation.Confirm(View,$"Remove '{selected.System.Name}' and its descendants from this draft?"))return;
            var parent=FindParent(Root,selected)!;parent.Children.Remove(selected);Rebuild(parent);
        }
        private static SystemLibraryNode? FindParent(SystemLibraryNode root,SystemLibraryNode target)
        {
            foreach(var child in root.Children){if(child==target)return root;var found=FindParent(child,target);if(found is not null)return found;}return null;
        }
        private void Rebuild(SystemLibraryNode focus)
        {
            Apply();selectedTree=null;tree.Items.Clear();
            TreeViewItem Build(SystemLibraryNode node)
            {
                var view=new TreeViewItem{Header=node.Label,Tag=node,IsExpanded=true,Foreground=Brushes.White};
                foreach(var child in node.Children)view.Items.Add(Build(child));if(node==focus)selectedTree=view;return view;
            }
            tree.Items.Add(Build(Root));selected=focus;name.Text=focus.System.Name;description.Text=focus.System.Description??"";name.IsReadOnly=description.IsReadOnly=focus.IsExisting;selectedTree!.IsSelected=true;
        }
    }
}

internal sealed class LibraryObjectWindow : Window
{
    public string ObjectName {get;private set;}="";
    public LibraryObjectWindow(string type,object model,string initialName, bool editLibraryItem = false)
    {
        Title="Library Object — "+type;Width=800;Height=750;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Background=(Brush)Application.Current.FindResource("DwmShellBrush");
        var dock=new DockPanel{Margin=new Thickness(24)};Content=dock;
        var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);dock.Children.Add(top);
        top.Children.Add(new TextBlock{Text=type,FontSize=24,Foreground=Brushes.White});
        if (!editLibraryItem) top.Children.Add(new TextBlock{Text="Name in system hierarchy",Foreground=Brushes.LightGray,Margin=new Thickness(0,12,0,4)});
        var name=new TextBox{Text=initialName,Visibility=editLibraryItem ? Visibility.Collapsed : Visibility.Visible,Margin=new Thickness(0,0,0,12)};top.Children.Add(name);
        var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);dock.Children.Add(footer);
        var error=new TextBlock{Foreground=Brushes.Salmon,TextWrapping=TextWrapping.Wrap};footer.Children.Add(error);
        var buttons=new StackPanel{Orientation=Orientation.Horizontal};footer.Children.Add(buttons);
        var ok=new Button{Content=editLibraryItem ? "Apply" : "Save to Hierarchy",Style=(Style)Application.Current.FindResource("PrimaryButtonStyle"),Margin=new Thickness(0,12,12,0)};buttons.Children.Add(ok);
        buttons.Children.Add(new Button{Content="Cancel",IsCancel=true,Style=(Style)Application.Current.FindResource("GhostButtonStyle"),Margin=new Thickness(0,12,0,0)});
        var panel=new StackPanel();dock.Children.Add(new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        var fields=new List<CadPropertyFields>();var ancestors=new HashSet<object>(ReferenceEqualityComparer.Instance){model};
        foreach(var property in CadPropertyEditing.Properties(model.GetType()).Where(p=>(!editLibraryItem || p.Name is not ("Description" or "SystemType")) && p.Name is not ("ID" or "Id" or "Name" or "ParentSystem" or "Subsystems" or "MySystem" or "LibraryObjects")&&!p.Name.StartsWith("Current",StringComparison.OrdinalIgnoreCase)))
        {
            var setter=property.GetSetMethod(true);var field=new CadPropertyFields(property.Name,property.PropertyType,()=>property.GetValue(model),setter is null?null:v=>property.SetValue(model,v),ancestors,showFusionActions:false);fields.Add(field);panel.Children.Add(field.View);
        }
        ok.Click+=(_,_)=>{try{if(!editLibraryItem && string.IsNullOrWhiteSpace(name.Text))throw new ArgumentException("Enter an object name.");foreach(var field in fields)field.Apply();ObjectName=name.Text.Trim();DialogResult=true;}catch(Exception ex){error.Text=ex.GetBaseException().Message;}};
    }
}
