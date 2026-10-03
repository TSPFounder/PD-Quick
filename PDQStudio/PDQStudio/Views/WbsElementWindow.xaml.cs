using System.Windows;
using SE_Library;
using PDQStudio.Services;
namespace PDQStudio.Views;
public partial class WbsElementWindow : Window
{
    private readonly WbsElementStore _store;
    private readonly string _project;
    private readonly WBS_Element _element;
    private readonly bool _isNew;
    public string SavedId => _element.Id;
    public WbsElementWindow(WbsElementStore store,string project,string wbs,WBS_Element? element=null)
    {
        InitializeComponent(); _store=store; _project=project; _isNew=element is null;
        _element=element ?? new WBS_Element { WbsId=wbs };
        NameInput.Text=_element.Name; CodeInput.Text=_element.Code; DescriptionInput.Text=_element.Description;
        TypeInput.ItemsSource=Enum.GetValues<MissionElement.ElementTypeEnum>(); TypeInput.SelectedItem=_element.ElementType;
        if(!_isNew) Title=Heading.Text="Edit WBS Element";
        if (project == WbsStore.ReferenceProjectId)
        {
            Title = Heading.Text = "Standard WBS Element";
            NameInput.IsReadOnly = CodeInput.IsReadOnly = DescriptionInput.IsReadOnly = true;
            TypeInput.IsEnabled = false;
            SaveButton.Visibility = Visibility.Collapsed;
        }
    }
    private void Save_Click(object sender,RoutedEventArgs e)
    {
        try
        {
            var updated=new WBS_Element { Id=_element.Id,WbsId=_element.WbsId,Name=NameInput.Text.Trim(),Description=DescriptionInput.Text,Code=CodeInput.Text.Trim(),ElementType=(MissionElement.ElementTypeEnum)TypeInput.SelectedItem };
            _store.Save(_project,updated,_isNew); DialogResult=true;
        }
        catch(Exception ex) { ErrorText.Text="Could not save element: "+ex.Message; }
    }
}
