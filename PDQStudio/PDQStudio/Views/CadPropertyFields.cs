using System.Collections;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PDQStudio.Services;

namespace PDQStudio.Views;

/// <summary>A bounded, lazy property tree. Edits apply only to the popup's detached working copy.</summary>
internal sealed class CadPropertyFields
{
    public FrameworkElement View { get; }
    private readonly List<CadPropertyFields> _children=new();
    private Action _apply=()=>{};
    public void Apply()
    {
        _apply();
        foreach(var child in _children)child.Apply();
    }
    internal static string ItemLabel(object? item,int index)
    {
        if(item is null)return $"{index+1}. (not set)";
        if(CadPropertyEditing.IsScalar(item.GetType()))return $"{index+1}. {item}";
        foreach(var key in new[]{"Name","FullName","Title","PartNumber","ID","Id"})
        {
            var property=item.GetType().GetProperty(key);
            if(property?.GetIndexParameters().Length==0 && property.GetValue(item) is { } label && !string.IsNullOrWhiteSpace(label.ToString()))
                return $"{index+1}. {label} ({item.GetType().Name})";
        }
        return $"{index+1}. {item.GetType().Name}";
    }
    private static TextBlock Label(string text)
    {
        var label = new TextBlock
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 5)
        };
        label.SetResourceReference(TextBlock.ForegroundProperty, "DwmCadPropertyLabelBrush");
        return label;
    }
    private static Button Button(string title,Action action)
    {
        var button=new Button { Content=title,Style=(Style)Application.Current.FindResource("GhostButtonStyle"),Margin=new Thickness(0,6,8,6),HorizontalAlignment=HorizontalAlignment.Left };
        button.Click+=(_,_)=>action();return button;
    }
    public CadPropertyFields(string name,Type type,Func<object?> get,Action<object?>? set,HashSet<object>? ancestors=null,
        Func<object,Task<string>>? createInFusion=null,Func<Type,object?>? selectExisting=null,bool showFusionActions=true,
        Func<Type,object?>? addNewItem=null,Func<Type,object?>? addExistingItem=null,string existingItemLabel="Add Existing Item",
        Func<CAD.CAD_FusionModelReference?, CAD.CAD_FusionModelReference?>? selectFusionModel=null,
        Action? collectionChanged=null)
    {
        ancestors??=new HashSet<object>(ReferenceEqualityComparer.Instance);
        var panel=new StackPanel();
        if(CadPropertyEditing.IsScalar(type))
        {
            panel.Children.Add(Label(name+(set is null?" (read-only)":"")));
            if(type==typeof(CAD.ManufacturingTool.ToolTypeEnum))
            {
                var originalValue=get();
                var choices=new ComboBox {ItemsSource=Enum.GetValues<CAD.ManufacturingTool.ToolTypeEnum>(),SelectedItem=originalValue,IsEditable=false,IsEnabled=set is not null,MinWidth=100,MaxDropDownHeight=300};
                System.Windows.Automation.AutomationProperties.SetName(choices,name);
                panel.Children.Add(choices);
                _apply=()=>
                {
                    if(set is null || Equals(choices.SelectedItem,originalValue))return;
                    if(choices.SelectedItem is not CAD.ManufacturingTool.ToolTypeEnum selected)throw new ArgumentException(name+": Select a tool type.");
                    set(selected);
                };
                View=panel;return;
            }
            var value=get(); var original=Convert.ToString(value,CultureInfo.InvariantCulture)??"";
            var text=new TextBox { Text=original,IsReadOnly=set is null,TextWrapping=TextWrapping.Wrap,MinWidth=100 };
            System.Windows.Automation.AutomationProperties.SetName(text,name);
            panel.Children.Add(text);
            var underlying=Nullable.GetUnderlyingType(type)??type;
            if(underlying.IsEnum)panel.Children.Add(Label("Values: "+string.Join(", ",Enum.GetNames(underlying))));
            if(underlying==typeof(bool))panel.Children.Add(Label("True or False"));
            _apply=()=>
            {
                if(set is null || text.Text==original)return;
                try { set(CadPropertyEditing.Parse(text.Text,type)); }
                catch(Exception ex) { text.Focus();throw new ArgumentException(name+": "+ex.Message,ex); }
            };
            View=panel;return;
        }
        var expander=new Expander { Header=Label(name),IsExpanded=false,Content=panel,Foreground=Brushes.White };
        View=new Border { BorderBrush=new SolidColorBrush(Color.FromRgb(75,88,105)),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(4),Padding=new Thickness(12),Margin=new Thickness(0,8,0,4),Child=expander };
        var error = new TextBlock
        {
            Foreground = Brushes.Salmon, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 5)
        };
        var built=false;
        void Safe(Action action) { try { action();error.Text=""; }catch(Exception ex){ error.Text=ex.Message; } }
        Button FusionButton(string title,Func<object?> selected,Type candidate)
        {
            var button=Button(title,()=>{});
            var mapping=FusionObjectCreator.Mapping(candidate);
            button.ToolTip=mapping??"This type has no creation mapping; additional geometry or references may be required.";
            ToolTipService.SetShowOnDisabled(button,true);
            button.IsEnabled=createInFusion is not null && mapping is not null;
            button.Click+=async(_,_)=>
            {
                if(createInFusion is null)return;
                button.IsEnabled=false;
                try
                {
                    Apply();var item=selected();
                    if(item is null)throw new InvalidOperationException("Create or select an item first.");
                    error.Text=await createInFusion(item);
                }
                catch(Exception ex){error.Text=ex.Message;}
                finally {button.IsEnabled=mapping is not null;}
            };
            return button;
        }
        void Build()
        {
            panel.Children.Clear();_children.Clear();
            var value=get();
            if(selectFusionModel is not null && set is not null && type==typeof(CAD.CAD_Model))
            {
                var model=value as CAD.CAD_Model;
                panel.Children.Add(Label("Linked Fusion Document"));
                var document = new TextBlock
                {
                    Text = model?.FusionModel?.Name ?? "No document linked",
                    TextWrapping = TextWrapping.Wrap
                };
                document.SetResourceReference(TextBlock.ForegroundProperty, "DwmTextBrush");
                panel.Children.Add(document);
                panel.Children.Add(Button("Add Existing Fusion Model",()=>Safe(()=>
                {
                    var selected=selectFusionModel(model?.FusionModel);
                    if(selected is null)return;
                    Apply();
                    var draft=model??new CAD.CAD_Model();
                    draft.FusionModel=selected;
                    draft.CAD_AppName=CAD.CAD_Model.CAD_AppEnum.Fusion360;
                    if(model is null)set(draft);
                    Build();
                })));
            }
            if(value is null)
            {
                if(typeof(IEnumerable).IsAssignableFrom(type))
                    panel.Children.Add(new ListBox { MinHeight=90,MaxHeight=210,Background=Brushes.Transparent,Foreground=Brushes.White });
                panel.Children.Add(Label("Not set"));
                if(set is not null)
                {
                    var choices=new WrapPanel();
                    choices.Children.Add(Button("Create "+type.Name,()=>Safe(()=>{set(CadPropertyEditing.Create(type));Build();collectionChanged?.Invoke();})));
                    if(selectExisting is not null && type.FullName=="SE_Library.SE_System")
                        choices.Children.Add(Button("Add Existing",()=>Safe(()=>{var selected=selectExisting(type);if(selected is not null){set(selected);Build();}})));
                    if(selectExisting is not null && type.FullName=="CAD.CAD_Assembly")
                        choices.Children.Add(Button(name=="MyAssembly"?"Add Existing":"Add Existing Assembly",()=>Safe(()=>{var selected=selectExisting(type);if(selected is not null){set(selected);Build();}})));
                    panel.Children.Add(choices);
                }
                if(showFusionActions)panel.Children.Add(FusionButton("Create in Fusion",get,type));
                panel.Children.Add(error);return;
            }
            if(selectExisting is not null && name=="MyAssembly" && set is not null)
                panel.Children.Add(Button("Add Existing",()=>Safe(()=>{Apply();var chosen=selectExisting(type);if(chosen is not null){set(chosen);Build();}})));
            if(ancestors.Contains(value))
            {
                panel.Children.Add(Label("Reference to an enclosing object. Edit its fields in the enclosing section."));return;
            }
            var next=new HashSet<object>(ancestors,ReferenceEqualityComparer.Instance) { value };
            if(value is IList items && (value is not Array || ((Array)value).Rank==1))
            {
                var itemType=type.IsArray?type.GetElementType()!:type.IsGenericType?type.GetGenericArguments()[0]:typeof(object);
                var listbox=new ListBox { MinHeight=90,MaxHeight=210,Background=Brushes.Transparent,Foreground=Brushes.White,HorizontalContentAlignment=HorizontalAlignment.Stretch };
                System.Windows.Automation.AutomationProperties.SetName(listbox,name+" items");
                panel.Children.Add(listbox);
                var buttons=new WrapPanel();panel.Children.Add(buttons);
                var detail=new StackPanel();panel.Children.Add(detail);
                var empty=Label("No items");panel.Children.Add(empty);
                var selected=-1;var switching=false;
                void Fill(int select)
                {
                    empty.Visibility=items.Count==0?Visibility.Visible:Visibility.Collapsed;
                    switching=true;listbox.Items.Clear();
                    for(var i=0;i<items.Count;i++) listbox.Items.Add(ItemLabel(items[i],i));
                    listbox.SelectedIndex=select;switching=false;
                }
                void Select(int index)
                {
                    detail.Children.Clear();_children.Clear();selected=index;
                    if(index<0)return;
                    var actual=items[index]?.GetType()??itemType;
                    var field=new CadPropertyFields("Selected item",actual,()=>items[index],items.IsReadOnly?null:v=>items[index]=v,next,createInFusion,selectExisting,showFusionActions);
                    _children.Add(field);detail.Children.Add(field.View);
                }
                var edit=Button("Edit item",()=>Safe(()=>
                {
                    if(selected<0)return;
                    if(detail.Children.Count>0 && detail.Children[0] is Border border && border.Child is Expander child)child.IsExpanded=true;
                    else if(detail.Children.Count>0)detail.Children[0].Focus();
                }));
                var remove=Button("Remove item",()=>Safe(()=>
                {
                    if(selected<0)return;
                    if(!RemovalConfirmation.Confirm(View,$"Remove {ItemLabel(items[selected],selected)} from {name}?"))return;
                    // Validate other pending fields before changing collection membership.
                    Apply();
                    if(items is Array oldArray && set is not null)
                    {
                        var replacement=Array.CreateInstance(itemType,items.Count-1);
                        for(int i=0,j=0;i<items.Count;i++)if(i!=selected)replacement.SetValue(items[i],j++);
                        set(replacement);
                    }
                    else items.RemoveAt(selected);
                    Build();
                    collectionChanged?.Invoke();
                }));
                var canResize=(!items.IsReadOnly&&!items.IsFixedSize)||(items is Array && set is not null);
                var add=Button(addNewItem is null?"Add item":"Add New",()=>Safe(()=>
                {
                    Apply();
                    if(addNewItem is not null)
                    {
                        // The popup persists and adds the object only after Save succeeds.
                        var saved=addNewItem(itemType);
                        if(saved is null)return;
                        Fill(items.Count-1);Select(items.Count-1);edit.IsEnabled=true;remove.IsEnabled=canResize;
                        collectionChanged?.Invoke();
                        return;
                    }
                    var item=CadPropertyEditing.Create(itemType);
                    if(items is Array && set is not null)
                    {
                        var replacement=Array.CreateInstance(itemType,items.Count+1);items.CopyTo(replacement,0);replacement.SetValue(item,items.Count);set(replacement);Build();
                    }
                    else { items.Add(item);Fill(items.Count-1);Select(items.Count-1);edit.IsEnabled=true;remove.IsEnabled=canResize; }
                    collectionChanged?.Invoke();
                }));
                add.IsEnabled=canResize;buttons.Children.Add(add);buttons.Children.Add(edit);buttons.Children.Add(remove);
                if(addExistingItem is not null)
                {
                    var existing=Button(existingItemLabel,()=>Safe(()=>
                    {
                        Apply();
                        if(addExistingItem(itemType) is null)return;
                        Fill(items.Count-1);Select(items.Count-1);edit.IsEnabled=true;remove.IsEnabled=canResize;
                        collectionChanged?.Invoke();
                    }));
                    existing.IsEnabled=canResize;buttons.Children.Insert(1,existing);
                }
                if(showFusionActions)buttons.Children.Add(FusionButton("Create Selected in Fusion",()=>selected<0?null:items[selected],itemType));
                listbox.SelectionChanged+=(_,_)=>
                {
                    if(switching)return;
                    var requested=listbox.SelectedIndex;
                    try
                    {
                        Apply();Fill(requested);Select(requested);error.Text="";
                        edit.IsEnabled=requested>=0;remove.IsEnabled=canResize&&requested>=0;
                    }
                    catch(Exception ex) { switching=true;listbox.SelectedIndex=selected;switching=false;error.Text=ex.Message; }
                };
                Fill(items.Count>0?0:-1);Select(listbox.SelectedIndex);
                edit.IsEnabled=selected>=0;remove.IsEnabled=canResize&&selected>=0;

            }
            else
            if(value is Array array)
            {
                var itemType=type.GetElementType()!;
                void AddIndex(int dimension,int[] indices)
                {
                    if(dimension==array.Rank)
                    {
                        var index=(int[])indices.Clone();
                        var field=new CadPropertyFields("["+string.Join(", ",index)+"]",itemType,()=>array.GetValue(index),v=>array.SetValue(v,index),next,createInFusion,selectExisting,showFusionActions);
                        _children.Add(field);panel.Children.Add(field.View);return;
                    }
                    for(int i=0;i<array.GetLength(dimension);i++){indices[dimension]=i;AddIndex(dimension+1,indices);}
                }
                AddIndex(0,new int[array.Rank]);
                if(array.Rank==1&&set is not null)
                {
                    panel.Children.Add(Button("Add item",()=>Safe(()=>{Apply();var result=Array.CreateInstance(itemType,array.Length+1);Array.Copy(array,result,array.Length);result.SetValue(CadPropertyEditing.Create(itemType),array.Length);set(result);Build();})));
                    if(array.Length>0)panel.Children.Add(Button("Remove last item",()=>Safe(()=>{if(!RemovalConfirmation.Confirm(View,$"Remove the last item from {name}?"))return;Apply();var result=Array.CreateInstance(itemType,array.Length-1);Array.Copy(array,result,result.Length);set(result);Build();})));
                }
            }
            else
            {
                foreach(var p in CadPropertyEditing.Properties(value.GetType())
                    .Where(p => value is not CAD.CAD_Model ||
                        (p.Name != nameof(CAD.CAD_Model.FusionModel) &&
                         (selectFusionModel is null || p.Name != nameof(CAD.CAD_Model.Name)))))
                {
                    var setter=p.GetSetMethod(true);
                    var field=new CadPropertyFields(p.Name,p.PropertyType,()=>p.GetValue(value),setter is null?null:v=>p.SetValue(value,v),next,createInFusion,selectExisting,showFusionActions);
                    _children.Add(field);panel.Children.Add(field.View);
                }
            }
            if(showFusionActions && value is not IEnumerable)panel.Children.Add(FusionButton("Create in Fusion",get,value.GetType()));
            if(set is not null&&!type.IsValueType)panel.Children.Add(Button("Clear "+name,()=>Safe(()=>{if(!RemovalConfirmation.Confirm(View,$"Clear {name} and remove its assigned value or items?"))return;set(null);Build();collectionChanged?.Invoke();})));
            panel.Children.Add(error);
        }
        // Collection properties show their item list immediately, including empty lists.
        if(typeof(IList).IsAssignableFrom(type) || type.IsArray ||
            type.GetInterfaces().Concat(new[]{type}).Any(t=>t.IsGenericType && t.GetGenericTypeDefinition()==typeof(IReadOnlyList<>)))
        {
            built=true;Safe(Build);expander.IsExpanded=true;
        }
        expander.Expanded+=(_,e)=> { if(ReferenceEquals(e.OriginalSource,expander)&&!built) { built=true;Safe(Build); } };
    }
}
