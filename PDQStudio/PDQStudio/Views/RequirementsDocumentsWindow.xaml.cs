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
    private void Create_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var format = (RequirementsDocumentFormat)FormatInput.SelectedIndex;
            var extension = format switch { RequirementsDocumentFormat.Word => ".docx", RequirementsDocumentFormat.Excel => ".xlsx", _ => ".md" };
            var safeName = string.Concat((_missionName + " Requirements").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            var dialog = new SaveFileDialog { Title = "Save Requirements Document", FileName = safeName + extension,
                DefaultExt = extension, Filter = $"Requirements document (*{extension})|*{extension}", AddExtension = true, OverwritePrompt = true };
            if (dialog.ShowDialog(this) != true) return;
            var requirements = _store.Load(_projectId, _missionId);
            var rows = requirements.MissionRequirements.Select(r => new RequirementDocumentRow("Mission Requirements", r.ID ?? "", r.Title ?? ""))
                .Concat(requirements.SystemRequirements.Select(r => new RequirementDocumentRow("System Requirements", r.RequirementNumber, r.Title))).ToArray();
            RequirementsDocumentExporter.Save(dialog.FileName, format, _projectName, _missionName, rows);
            StatusText.Text = $"Saved {rows.Length} requirements to:\n{dialog.FileName}";
        }
        catch (Exception ex) { StatusText.Text = "Could not create document: " + ex.Message; }
    }
}
