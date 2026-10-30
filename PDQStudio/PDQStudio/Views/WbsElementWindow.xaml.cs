using System.Windows;
using System.Windows.Controls;
using System.Collections.ObjectModel;
using SE_Library;
using PDQStudio.Services;
namespace PDQStudio.Views;
public partial class WbsElementWindow : Window
{
    private readonly WbsElementStore _store;
    private readonly string _project;
    private readonly WBS_Element _element;
    private readonly bool _isNew;
    private readonly ObservableCollection<WbsWorkItem> _workItems = new();
    public string SavedId => _element.Id;
    public WbsElementWindow(WbsElementStore store,string project,string wbs,WBS_Element? element=null)
    {
        InitializeComponent(); _store=store; _project=project; _isNew=element is null;
        _element=element ?? new WBS_Element { WbsId=wbs };
        if(!_isNew) foreach(var item in _store.LoadWorkItems(project,wbs,_element.Id)) _workItems.Add(item);
        WorkItemsList.ItemsSource=_workItems;
        NameInput.Text=_element.Name; CodeInput.Text=_element.Code; DescriptionInput.Text=_element.Description;
        TypeInput.ItemsSource=Enum.GetValues<MissionElement.ElementTypeEnum>(); TypeInput.SelectedItem=_element.ElementType;
        if(!_isNew) Title=Heading.Text="Edit WBS Element";
        if (project == WbsStore.ReferenceProjectId)
        {
            Title = Heading.Text = "Standard WBS Element";
            NameInput.IsReadOnly = CodeInput.IsReadOnly = DescriptionInput.IsReadOnly = true;
            TypeInput.IsEnabled = false;
            SaveButton.Visibility = Visibility.Collapsed;
            AddWorkButton.Visibility = RemoveWorkButton.Visibility = Visibility.Collapsed;
        }
    }
    private void Save_Click(object sender,RoutedEventArgs e)
    {
        try
        {
            var updated=new WBS_Element { Id=_element.Id,WbsId=_element.WbsId,Name=NameInput.Text.Trim(),Description=DescriptionInput.Text,Code=CodeInput.Text.Trim(),ElementType=(MissionElement.ElementTypeEnum)TypeInput.SelectedItem };
            _store.Save(_project,updated,_isNew,_workItems.ToList()); DialogResult=true;
        }
        catch(Exception ex) { ErrorText.Text="Could not save element: "+ex.Message; }
    }
    private void AddWork_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var popup=new WbsWorkItemPicker(_store.AvailableWorkItems(_project)) { Owner=this };
            if(popup.ShowDialog()==true && popup.Selected is { } item && !_workItems.Any(x=>x.Type==item.Type && x.Id==item.Id)) _workItems.Add(item);
        }
        catch(Exception ex) { ErrorText.Text="Could not load work items: "+ex.Message; }
    }
    private void RemoveWork_Click(object sender, RoutedEventArgs e)
    {
        if(WorkItemsList.SelectedItem is WbsWorkItem item && MessageBox.Show(this,$"Remove the link to '{item.Name}'?", "Remove work item",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes) _workItems.Remove(item);
    }
}

internal sealed class WbsWorkItemPicker : Window
{
    private readonly IReadOnlyList<WbsWorkItem> _items;
    private readonly ComboBox _type = new();
    private readonly ListBox _list = new() { MinHeight=260 };
    public WbsWorkItem? Selected => _list.SelectedItem as WbsWorkItem;
    public WbsWorkItemPicker(IReadOnlyList<WbsWorkItem> items)
    {
        _items=items; Title="Add Work Item"; Width=620; Height=520; MinHeight=400; WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Background=(System.Windows.Media.Brush)Application.Current.FindResource("DwmShellBrush");
        var grid=new Grid { Margin=new Thickness(24) };
        grid.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto }); grid.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height=new GridLength(1,GridUnitType.Star) }); grid.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
        var heading=new TextBlock { Text="Add Work Item",FontSize=22,Foreground=System.Windows.Media.Brushes.White,Margin=new Thickness(0,0,0,12) }; grid.Children.Add(heading);
        var filter=new StackPanel { Margin=new Thickness(0,0,0,10) }; filter.Children.Add(new TextBlock { Text="Work item type",Foreground=System.Windows.Media.Brushes.White });
        _type.ItemsSource=new[]{"Design","Analysis","Make","System","Mission","Requirement","Simulation"}; _type.SelectionChanged+=(_,_)=>Refresh(); filter.Children.Add(_type); Grid.SetRow(filter,1); grid.Children.Add(filter);
        _list.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty,ScrollBarVisibility.Auto); Grid.SetRow(_list,2); grid.Children.Add(_list);
        var buttons=new StackPanel { Orientation=Orientation.Horizontal,Margin=new Thickness(0,12,0,0) };
        var add=new Button { Content="Add",Margin=new Thickness(0,0,8,0),MinWidth=80,IsEnabled=false }; add.Click+=(_,_)=>DialogResult=true;
        _list.SelectionChanged+=(_,_)=>add.IsEnabled=Selected is not null;
        buttons.Children.Add(add); buttons.Children.Add(new Button { Content="Cancel",IsCancel=true,MinWidth=80 }); Grid.SetRow(buttons,3); grid.Children.Add(buttons);
        Content=grid; _type.SelectedIndex=0;
    }
    private void Refresh() => _list.ItemsSource=_items.Where(x=>x.Type==(string)_type.SelectedItem).ToList();
}
