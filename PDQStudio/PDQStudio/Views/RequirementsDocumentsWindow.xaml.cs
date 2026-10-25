using System.IO;
using System.Windows;
using Microsoft.Win32;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Views;
public partial class RequirementsDocumentsWindow : Window
{
    private readonly RequirementsStore _store;
    private readonly string _projectId, _projectName, _missionId, _missionName;
    public RequirementsDocumentsWindow(RequirementsStore store, string projectId, string projectName, Mission mission)
    {
        InitializeComponent();
        _store = store; _projectId = projectId; _projectName = projectName;
        _missionId = mission.MissionID; _missionName = mission.MissionName;
        ContextText.Text = $"Project: {projectName}\nMission: {_missionName}";
    }
    private const int SimulinkCatalogIndex = 3, SimulinkCatalogAndWorkbookIndex = 4;
    private void Create_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var simulink = FormatInput.SelectedIndex >= SimulinkCatalogIndex;
            var format = simulink ? RequirementsDocumentFormat.Excel : (RequirementsDocumentFormat)FormatInput.SelectedIndex;
            var extension = simulink ? RmiRequirementCatalog.Extension
                : format switch { RequirementsDocumentFormat.Word => ".docx", RequirementsDocumentFormat.Excel => ".xlsx", _ => ".md" };
            var safeName = string.Concat((_missionName + " Requirements").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            var dialog = new SaveFileDialog { Title = simulink ? "Save Simulink Link Catalog" : "Save Requirements Document", FileName = safeName + extension,
                DefaultExt = extension, Filter = simulink ? $"PD Quick requirement catalog (*{extension})|*{extension}" : $"Requirements document (*{extension})|*{extension}",
                AddExtension = true, OverwritePrompt = true };
            if (dialog.ShowDialog(this) != true) return;
            var requirements = _store.Load(_projectId, _missionId);
            if (simulink)
            {
                var withWorkbook = FormatInput.SelectedIndex == SimulinkCatalogAndWorkbookIndex;
                var workbook = Path.ChangeExtension(dialog.FileName, ".xlsx");
                if (withWorkbook && File.Exists(workbook) && MessageBox.Show(this, $"{Path.GetFileName(workbook)} already exists. Replace it?",
                    "Requirements Documents", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                var export = RmiRequirementCatalog.ExportForSimulink(dialog.FileName, withWorkbook, _projectId, _projectName, _missionId, _missionName, requirements);
                StatusText.Text = $"Saved {export.Count} requirements to:\n{export.CatalogPath}" + (export.WorkbookPath is { } saved ? "\n" + saved : "") +
                    "\n\nIn MATLAB, link a block with pdq_link(gcb, '<catalog>', '<RequirementID>')" +
                    (export.WorkbookPath is null ? "." : ", adding 'excel', '<workbook>' for the Excel route.");
                return;
            }
            // Same IDs as the .pdqreq catalog, so Simulink Excel links ('?<id>') find their rows.
            var rows = RmiRequirementCatalog.DocumentRows(requirements);
            RequirementsDocumentExporter.Save(dialog.FileName, format, _projectName, _missionName, rows);
            StatusText.Text = $"Saved {rows.Count} requirements to:\n{dialog.FileName}";
        }
        catch (Exception ex) { StatusText.Text = "Could not create document: " + ex.Message; }
    }
}
