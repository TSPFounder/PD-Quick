using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using PDQStudio.Services;

namespace PDQStudio.Views;

public partial class ProjectDocumentsView : UserControl
{
    private readonly ProjectDocumentsStore store = new();

    public static readonly DependencyProperty ProjectIdProperty = DependencyProperty.Register(
        nameof(ProjectId), typeof(string), typeof(ProjectDocumentsView), new PropertyMetadata("", ScopeChanged));

    public static readonly DependencyProperty SectionProperty = DependencyProperty.Register(
        nameof(Section), typeof(string), typeof(ProjectDocumentsView), new PropertyMetadata("", ScopeChanged));

    public string ProjectId
    {
        get => (string)GetValue(ProjectIdProperty);
        set => SetValue(ProjectIdProperty, value);
    }

    public string Section
    {
        get => (string)GetValue(SectionProperty);
        set => SetValue(SectionProperty, value);
    }

    public ProjectDocumentsView()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            ProjectDocumentsStore.LinksChanged += RefreshLinks;
            Reload();
        };
        Unloaded += (_, _) => ProjectDocumentsStore.LinksChanged -= RefreshLinks;
    }

    private static void ScopeChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var view = (ProjectDocumentsView)sender;
        if (view.IsLoaded) view.Reload();
    }

    private bool HasScope => !string.IsNullOrWhiteSpace(ProjectId) && !string.IsNullOrWhiteSpace(Section);

    private void RefreshLinks(string database, string project)
    {
        if (!string.Equals(database, store.DatabasePath, StringComparison.OrdinalIgnoreCase)) return;
        _ = Dispatcher.InvokeAsync(() =>
        {
            if (IsLoaded && project == ProjectId) Reload();
        });
    }

    private void Reload()
    {
        var selectedPath = (DocumentList.SelectedItem as ProjectDocument)?.FilePath;
        DocumentList.ItemsSource = null;
        Run(() =>
        {
            if (!HasScope) return;
            var documents = store.List(ProjectId, Section)
                .OrderBy(document => document.Name, StringComparer.OrdinalIgnoreCase).ToArray();
            DocumentList.ItemsSource = documents;
            DocumentList.SelectedItem = documents.FirstOrDefault(document =>
                string.Equals(document.FilePath, selectedPath, StringComparison.OrdinalIgnoreCase));
        });
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        if (!HasScope) return;
        Run(() =>
        {
            var picker = new OpenFileDialog { Title = "Select documents", Multiselect = true, CheckFileExists = true };
            if (picker.ShowDialog(Window.GetWindow(this)) != true) return;
            store.Add(ProjectId, Section, picker.FileNames);
        });
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        if (DocumentList.SelectedItem is not ProjectDocument document) return;
        Run(() =>
        {
            if (!File.Exists(document.FilePath))
                throw new FileNotFoundException("The linked file could not be found.", document.FilePath);
            using var process = Process.Start(new ProcessStartInfo(document.FilePath) { UseShellExecute = true });
        });
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (!HasScope || DocumentList.SelectedItem is not ProjectDocument document) return;
        Run(() =>
        {
            store.Remove(ProjectId, Section, document.FilePath);
        });
    }

    private void DocumentList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        OpenDocument.IsEnabled = RemoveDocument.IsEnabled = DocumentList.SelectedItem is ProjectDocument;
    }

    private void Run(Action action)
    {
        Status.Text = "";
        try { action(); }
        catch (Exception ex) { Status.Text = ex.Message; }
    }
}
