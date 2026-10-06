using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Win32;

namespace PDQStudio.ViewModels;

public sealed partial class WorldDetailViewModel
{
    private const string Unity64Editor = @"C:\Program Files\Unity\Hub\Editor\6000.4.0f1\Editor\Unity.exe";
    [ObservableProperty] private string _unity64Status = string.Empty;
    private string? _unity64ProjectPath;

    private void LaunchUnity64()
    {
        if (!File.Exists(Unity64Editor))
        {
            Unity64Status = "Unity 6.4 (6000.4.0f1) is not installed at " + Unity64Editor;
            return;
        }
        var picker = new OpenFolderDialog
        {
            Title = "Select a Unity 6.4 project folder",
            Multiselect = false,
            InitialDirectory = _unity64ProjectPath ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };
        if (picker.ShowDialog() != true) return;
        try
        {
            var project = picker.FolderName;
            var versionFile = Path.Combine(project, "ProjectSettings", "ProjectVersion.txt");
            if (!Directory.Exists(Path.Combine(project, "Assets")) || !File.Exists(versionFile))
                throw new InvalidOperationException("Select the Unity project root containing Assets and ProjectSettings.");
            var version = File.ReadLines(versionFile).FirstOrDefault(line => line.StartsWith("m_EditorVersion:", StringComparison.Ordinal))?
                .Split(':', 2)[1].Trim();
            if (version != "6000.4.0f1")
                throw new InvalidOperationException($"This project uses Unity {version ?? "(unknown version)"}. This card launches 6000.4.0f1. Use a matching project or upgrade it in Unity first.");
            var start = new ProcessStartInfo(Unity64Editor) { UseShellExecute = false, WorkingDirectory = project };
            start.ArgumentList.Add("-projectPath");
            start.ArgumentList.Add(project);
            using var process = Process.Start(start);
            if (process is null) throw new InvalidOperationException("Unity could not be started.");
            _unity64ProjectPath = project;
            Unity64Status = "Unity 6.4 launch requested: " + project;
        }
        catch (Exception ex) { Unity64Status = "Could not launch Unity: " + ex.Message; }
    }
}
