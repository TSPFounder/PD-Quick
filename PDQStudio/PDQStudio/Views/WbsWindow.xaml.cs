using System.Windows;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Views;
public partial class WbsWindow : Window
{
    private readonly WbsStore _store;
    private WbsRecord? _record;
    private WbsElementStore? _elements;
    private readonly string _projectId;
    private readonly WBS_Manager _manager;
    public WbsRecord? SavedRecord { get; private set; }
    private sealed record TemplateChoice(string? Id, string Name);
    private sealed record SystemChoice(string? Id, string Name);
    private sealed record LevelChoice(int? Level, string Name);
    private List<WBS_Element> _allElements = new();
    private bool _updatingFilters;
    private string? _spreadsheet;
    public WbsWindow(WbsStore store, string projectId, WBS_Manager manager, string defaultName, WorkBreakdownStructure? existing = null)
    {
        InitializeComponent();
        LevelFilterMode.SelectedIndex = 0;
        _store = store; _projectId = projectId; _manager = manager;
        NameInput.Text = defaultName;
        if (existing is null)
        {
            var choices = new List<TemplateChoice> { new(null, "None — start with an empty WBS") };
            try { choices.AddRange(store.Load(WbsStore.ReferenceProjectId).Where(x => x.IsReference).Select(x => new TemplateChoice(x.Id, x.Name))); }
            catch (Exception ex) { ErrorText.Text = "Could not load templates: " + ex.Message; }
            TemplateInput.ItemsSource = choices;
            TemplateInput.SelectedIndex = 0;
            return;
        }
        TemplatePanel.Visibility = Visibility.Collapsed;
        SystemMappingPanel.Visibility = Visibility.Collapsed;
        Title = "WBS — " + existing.Name;
        Heading.Text = existing.Name;
        NameInput.Text = existing.Name; VersionInput.Text = existing.Version;
        LevelInput.Text = existing.ControlAccountLevel.ToString();
        NameInput.IsReadOnly = VersionInput.IsReadOnly = LevelInput.IsReadOnly = true;
        PathText.Text = "JSON file: " + existing.Path;
        ContentsPanel.Visibility = Visibility.Visible;
        _record = store.Load(projectId).Single(x => x.JsonPath == existing.Path);
        _projectId = _record.ProjectId;
        if (_record.SystemId is not null)
        {
            var system = new SystemsLibraryStore(store.DatabasePath).Load(projectId).FirstOrDefault(x => x.ID == _record.SystemId);
            PathText.Text += "\nMapped system: " + (system is null ? _record.SystemId : $"{system.Name} ({system.SystemType})");
        }
        if (_record.IsReference)
        {
            AddElementButton.IsEnabled = false;
            LevelInput.Text = "Not assigned (standard reference)";
            PathText.Text = "Standard reference (read-only). " + PathText.Text;
        }
        _elements = new WbsElementStore(store.DatabasePath);
        RefreshElements();

        SaveButton.Visibility = Visibility.Collapsed;
        CloseButton.Content = "Close";
    }
    public void SelectElement(string id)
    {
        var selected = _allElements.FirstOrDefault(x => x.Id == id);
        if (selected is null) return;
        ElementsList.SelectedItem = selected;
        ElementsList.ScrollIntoView(selected);
    }
    private void RefreshElements(string? id = null)
    {
        if (_record is null || _elements is null) return;
        var selectedId = id ?? (ElementsList.SelectedItem as WBS_Element)?.Id;
        var level = (LevelFilter.SelectedItem as LevelChoice)?.Level;
        _allElements = _elements.Load(_projectId, _record.Id);
        _updatingFilters = true;
        try
        {
            var levels = _allElements.Select(x => x.Level).Where(x => x > 0).ToList();
            if (level.HasValue) levels.Add(level.Value);
            var choices = new List<LevelChoice> { new(null, "All levels") };
            choices.AddRange(levels.Distinct().OrderBy(x => x).Select(x => new LevelChoice(x, $"Level {x}")));
            LevelFilter.ItemsSource = choices;
            LevelFilter.SelectedItem = choices.First(x => x.Level == level);
        }
        finally { _updatingFilters = false; }
        ApplyLevelFilter(selectedId);
    }
    private void LevelFilterChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_updatingFilters || _record is null) return;
        ApplyLevelFilter((ElementsList.SelectedItem as WBS_Element)?.Id);
    }
    private void ApplyLevelFilter(string? selectedId)
    {
        var level = (LevelFilter.SelectedItem as LevelChoice)?.Level;
        LevelFilterMode.IsEnabled = level.HasValue;
        var includeAbove = LevelFilterMode.SelectedIndex == 1;
        var rows = _allElements.Where(x => !level.HasValue ||
            (includeAbove ? x.Level > 0 && x.Level <= level.Value : x.Level == level.Value)).ToList();
        ElementsList.ItemsSource = rows;
        ElementsHeading.Text = level.HasValue ? $"Elements ({rows.Count} of {_allElements.Count})" : $"Elements ({rows.Count})";
        ElementsList.SelectedItem = rows.FirstOrDefault(x => x.Id == selectedId) ?? rows.FirstOrDefault();
        EmptyText.Text = _allElements.Count == 0 ? "This WBS has no elements yet." : "No elements match the selected level filter.";
        EmptyText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }
    private void ElementSelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        OpenElementButton.IsEnabled = ElementsList.SelectedItem is WBS_Element;
        RemoveElementButton.IsEnabled = _record?.IsReference != true && ElementsList.SelectedItem is WBS_Element;
    }
    private void AddElement_Click(object sender, RoutedEventArgs e) => ShowElement(null);
    private void OpenElement_Click(object sender, RoutedEventArgs e)
    {
        if (ElementsList.SelectedItem is WBS_Element element) ShowElement(element);
    }
    private void ShowElement(WBS_Element? element)
    {
        if (_elements is null || _record is null) return;
        try
        {
            var popup = new WbsElementWindow(_elements, _projectId, _record.Id, element) { Owner = this };
            if (popup.ShowDialog() == true) RefreshElements(popup.SavedId);
        }
        catch (Exception ex) { ErrorText.Text = ex.Message; }
    }
    private void RemoveElement_Click(object sender, RoutedEventArgs e)
    {
        if (_elements is null || ElementsList.SelectedItem is not WBS_Element element) return;
        if (MessageBox.Show(this, $"Remove '{element.Name}' from the database and delete its JSON file?", "Remove WBS Element", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        try { _elements.Remove(_projectId, element); RefreshElements(); ErrorText.Text = ""; }
        catch (Exception ex) { ErrorText.Text = "Could not remove element: " + ex.Message; }
    }
    private void MapToSystem_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var selected = (SystemInput.SelectedItem as SystemChoice)?.Id;
            var choices = new List<SystemChoice> { new(null, "None — no system mapping") };
            choices.AddRange(new SystemsLibraryStore(_store.DatabasePath).Load(_projectId)
                .Where(x => x.SystemType is SE_System.SystemTypeEnum.SoI or SE_System.SystemTypeEnum.SoS)
                .Select(x => new SystemChoice(x.ID, $"{x.Name} ({x.SystemType})")));
            SystemInput.ItemsSource = choices;
            SystemInput.SelectedItem = choices.FirstOrDefault(x => x.Id == selected) ?? choices[0];
            SystemInput.Visibility = Visibility.Visible;
            SystemInput.IsDropDownOpen = true;
            SystemMappingText.Text = choices.Count == 1
                ? "No SoI or SoS systems in this project. Add one on the Systems tab first."
                : "Choose a system. The mapping will be stored when you click Save.";
            ErrorText.Text = "";
        }
        catch (Exception ex) { ErrorText.Text = "Could not load systems: " + ex.Message; }
    }
    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!int.TryParse(LevelInput.Text, out var level) || level < 0)
                throw new ArgumentException("Enter a non-negative whole number for the control account level.");
            var rows = _spreadsheet is null ? null : WbsSpreadsheet.Read(_spreadsheet, SpreadsheetSheet.SelectedItem as string ?? throw new ArgumentException("Select a worksheet."));
            SavedRecord = _store.Create(_projectId, NameInput.Text, VersionInput.Text, level, _manager, (TemplateInput.SelectedItem as TemplateChoice)?.Id, (SystemInput.SelectedItem as SystemChoice)?.Id, rows);
            DialogResult = true;
        }
        catch (Exception ex) { ErrorText.Text = "Could not save WBS: " + ex.Message; }
    }
    private void Spreadsheet_Click(object sender,RoutedEventArgs e)
    {
        var picker=new Microsoft.Win32.OpenFileDialog{Title="Select WBS spreadsheet",Filter="Excel workbooks (*.xlsx;*.xlsm)|*.xlsx;*.xlsm",CheckFileExists=true};
        if(picker.ShowDialog(this)!=true)return;
        try
        {
            var sheets=WbsSpreadsheet.Sheets(picker.FileName);if(sheets.Count==0)throw new System.IO.InvalidDataException("The workbook has no worksheets.");
            _spreadsheet=picker.FileName;TemplateInput.SelectedIndex=0;SpreadsheetSheet.ItemsSource=sheets;SpreadsheetSheet.Visibility=Visibility.Visible;ClearSpreadsheetButton.Visibility=Visibility.Visible;
            SpreadsheetSheet.SelectedItem=sheets.FirstOrDefault(x=>x.Equals("Space System WBS",StringComparison.OrdinalIgnoreCase))??sheets[0];
        }
        catch(Exception ex){_spreadsheet=null;SpreadsheetInfo.Text="";ErrorText.Text="Could not open spreadsheet: "+ex.Message;}
    }
    private void ClearSpreadsheet_Click(object sender,RoutedEventArgs e)
    {_spreadsheet=null;SpreadsheetSheet.ItemsSource=null;SpreadsheetSheet.Visibility=Visibility.Collapsed;ClearSpreadsheetButton.Visibility=Visibility.Collapsed;SpreadsheetInfo.Text="";ErrorText.Text="";}
    private void SpreadsheetSheet_Changed(object sender,System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if(_spreadsheet is null||SpreadsheetSheet.SelectedItem is not string sheet)return;
        try{var rows=WbsSpreadsheet.Read(_spreadsheet,sheet);SpreadsheetInfo.Text=$"{System.IO.Path.GetFileName(_spreadsheet)} — {rows.Count} elements. Save creates a new WBS with these elements.";ErrorText.Text="";}
        catch(Exception ex){SpreadsheetInfo.Text="Correct the spreadsheet and select it again before saving.";ErrorText.Text=ex.Message;}
    }
}
