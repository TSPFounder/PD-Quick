using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using PDQStudio.Services;

namespace PDQStudio.Views;

public partial class ProjectDocumentLibraryView : UserControl
{
    private readonly ProjectDocumentsStore store = new();
    private IReadOnlyList<ProjectDocument> projectDocuments = [];

    public static readonly DependencyProperty ProjectIdProperty = DependencyProperty.Register(
        nameof(ProjectId), typeof(string), typeof(ProjectDocumentLibraryView), new PropertyMetadata("", ProjectChanged));

    public string ProjectId
    {
        get => (string)GetValue(ProjectIdProperty);
        set => SetValue(ProjectIdProperty, value);
    }

    public ProjectDocumentLibraryView()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            ProjectDocumentsStore.LinksChanged += RefreshLinks;
            Run(() =>
            {
                var templates = ProjectDocumentTemplates.List();
                TemplateType.ItemsSource = new[] { new ProjectDocumentTemplate("All documents", null) }.Concat(templates).ToArray();
                TemplateType.SelectedIndex = 0;
                Reload();
                if (templates.Count == 0) Status.Text = "No Word templates were found.";
            });
        };
        Unloaded += (_, _) => ProjectDocumentsStore.LinksChanged -= RefreshLinks;
    }

    private static void ProjectChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var view = (ProjectDocumentLibraryView)sender;
        if (view.IsLoaded) view.Run(view.Reload);
    }

    private void RefreshLinks(string database, string project)
    {
        if (!string.Equals(database, store.DatabasePath, StringComparison.OrdinalIgnoreCase)) return;
        _ = Dispatcher.InvokeAsync(() =>
        {
            if (IsLoaded && project == ProjectId) Run(Reload);
        });
    }

    private void Reload()
    {
        projectDocuments = string.IsNullOrWhiteSpace(ProjectId) ? [] : store.ListProject(ProjectId);
        UpdateList();
    }

    private void UpdateList()
    {
        var selectedPath = (Documents.SelectedItem as ProjectDocument)?.FilePath;
        var type = TemplateType.SelectedItem as ProjectDocumentTemplate;
        var documents = projectDocuments
            .Where(document => type?.FilePath is null || string.Equals(document.TemplateName, type.Name, StringComparison.OrdinalIgnoreCase))
            .OrderBy(document => document.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        Documents.ItemsSource = documents;
        Documents.SelectedItem = documents.FirstOrDefault(document =>
            string.Equals(document.FilePath, selectedPath, StringComparison.OrdinalIgnoreCase));
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        AddDocument.IsEnabled = !string.IsNullOrWhiteSpace(ProjectId) &&
            TemplateType.SelectedItem is ProjectDocumentTemplate { FilePath: not null };
        RenameDocument.IsEnabled = LinkedArtifacts.IsEnabled = OpenDocument.IsEnabled = RemoveDocument.IsEnabled = Documents.SelectedItem is ProjectDocument;
        PreviewHtml.IsEnabled = Documents.SelectedItem is ProjectDocument document &&
            Path.GetExtension(document.FilePath).Equals(".docx", StringComparison.OrdinalIgnoreCase);
    }

    private void TemplateType_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateList();
    private void Documents_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateButtons();

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(ProjectId) ||
            TemplateType.SelectedItem is not ProjectDocumentTemplate { FilePath: not null } template) return;
        Run(() =>
        {
            var picker = new SaveFileDialog
            {
                Title = "Save project document", Filter = "Word documents (*.docx)|*.docx",
                DefaultExt = ".docx", AddExtension = true, FileName = template.Name, OverwritePrompt = false
            };
            if (picker.ShowDialog(Window.GetWindow(this)) != true) return;
            ProjectDocumentTemplates.Create(template, picker.FileName);
            try { store.AddTemplated(ProjectId, picker.FileName, template.Name); }
            catch (Exception ex)
            {
                throw new IOException($"Document saved to {picker.FileName}, but the project link could not be saved. {ex.Message}", ex);
            }
            Reload();
            Documents.SelectedItem = Documents.Items.OfType<ProjectDocument>().FirstOrDefault(document =>
                document.FilePath.Equals(picker.FileName, StringComparison.OrdinalIgnoreCase));
        });
    }

    private void Rename_Click(object sender, RoutedEventArgs e)
    {
        if (Documents.SelectedItem is not ProjectDocument document) return;
        Run(() =>
        {
            var dialog = new RenameDocumentWindow(document.Name) { Owner = Window.GetWindow(this) };
            if (dialog.ShowDialog() != true) return;
            var path = store.Rename(ProjectId, document, dialog.DocumentName);
            Reload();
            Documents.SelectedItem = Documents.Items.OfType<ProjectDocument>().FirstOrDefault(item =>
                item.FilePath.Equals(path, StringComparison.OrdinalIgnoreCase));
        });
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        if (Documents.SelectedItem is not ProjectDocument document) return;
        Run(() =>
        {
            if (!File.Exists(document.FilePath))
                throw new FileNotFoundException("The linked file could not be found.", document.FilePath);
            using var process = Process.Start(new ProcessStartInfo(document.FilePath) { UseShellExecute = true });
        });
    }

    private void PreviewHtml_Click(object sender, RoutedEventArgs e)
    {
        if (Documents.SelectedItem is not ProjectDocument document) return;
        Run(() => new ProjectHtmlPreviewWindow(store, ProjectId, document.FilePath)
            { Owner = Window.GetWindow(this) }.ShowDialog());
    }

    private void EvidenceCoverage_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(ProjectId)) return;
        Run(() => new ProjectEvidenceCoverageWindow(store, ProjectId) { Owner = Window.GetWindow(this) }.ShowDialog());
    }

    private void LinkedArtifacts_Click(object sender, RoutedEventArgs e)
    {
        if (Documents.SelectedItem is not ProjectDocument document) return;
        Run(() => new ProjectDocumentArtifactsWindow(store, ProjectId, document)
            { Owner = Window.GetWindow(this) }.ShowDialog());
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (Documents.SelectedItem is not ProjectDocument document) return;
        Run(() =>
        {
            store.RemoveFromProject(ProjectId, document.FilePath);
        });
    }

    private void Run(Action action)
    {
        Status.Text = "";
        try { action(); }
        catch (Exception ex) { Status.Text = ex.Message; }
    }
}
