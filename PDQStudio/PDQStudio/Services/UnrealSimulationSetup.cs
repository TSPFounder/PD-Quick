using System.Diagnostics;
using System.Collections.Concurrent;
using System.Text;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.IO;
using System.Text.Json;

namespace PDQStudio.Services;

public sealed record UnrealAssetPack(string Name, string Path, string Kind)
{
    public string Display => $"{Name} — {Path}";
}

/// <summary>Starts an ordinary UE editor process hosting the bundled MCP tools.</summary>
public static class UnrealSimulationSetup
{
    public const string DefaultEndpoint = "http://127.0.0.1:8000/mcp";
    public static string DefaultEngine => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Epic Games", "UE_5.8");
    public static string DefaultProjectDirectory
    {
        get
        {
            for(var folder=new DirectoryInfo(AppContext.BaseDirectory);folder is not null;folder=folder.Parent)
                if(File.Exists(Path.Combine(folder.FullName,"Build-Portable.ps1")))return Path.Combine(folder.FullName,"UnrealProjects");
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"Unreal Projects");
        }
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindowAsync(IntPtr window, int command);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(IntPtr window);

    private static readonly ConcurrentDictionary<string, int> shownProjects = new(StringComparer.OrdinalIgnoreCase);
    private delegate bool WindowCallback(IntPtr window, IntPtr parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(WindowCallback callback, IntPtr parameter);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr window, StringBuilder text, int length);

    private static string WindowTitle(IntPtr window)
    {
        var text = new StringBuilder(1024);
        GetWindowText(window, text, text.Capacity);
        return text.ToString();
    }

    private static IntPtr EditorWindow(Process process)
    {
        if (process.MainWindowHandle != IntPtr.Zero) return process.MainWindowHandle;
        IntPtr found = IntPtr.Zero;
        EnumWindows((window, _) =>
        {
            GetWindowThreadProcessId(window, out var processId);
            if (processId != process.Id || !WindowTitle(window).Contains("Unreal Editor", StringComparison.OrdinalIgnoreCase)) return true;
            found = window;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    private static string BringForward(IntPtr window)
    {
        ShowWindowAsync(window, IsIconic(window) ? 9 : 5);
        return SetForegroundWindow(window) ? "Unreal Editor shown." : "Unreal Editor is open. Select its taskbar icon to bring it forward.";
    }

    public static string ShowEditor(string engineDirectory, string projectPath)
    {
        projectPath = projectPath.Trim();
        if (projectPath.Length > 0)
        {
            if (!Path.IsPathFullyQualified(projectPath) || !Path.GetExtension(projectPath).Equals(".uproject", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Choose an absolute path to an Unreal .uproject file.");
            projectPath = Path.GetFullPath(projectPath);
            if (!File.Exists(projectPath)) throw new FileNotFoundException("The Unreal project file was not found.", projectPath);
        }
        if (shownProjects.TryGetValue(projectPath, out var launchedId))
        {
            try
            {
                using var launched = Process.GetProcessById(launchedId);
                if (!launched.HasExited && launched.ProcessName.Equals("UnrealEditor", StringComparison.OrdinalIgnoreCase))
                {
                    var window = EditorWindow(launched);
                    return window == IntPtr.Zero ? "Unreal Editor is starting. Click Show again when it finishes loading." : BringForward(window);
                }
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception) { }
            shownProjects.TryRemove(projectPath, out _);
        }
        var projectName = Path.GetFileNameWithoutExtension(projectPath);
        var editors = Process.GetProcessesByName("UnrealEditor");
        bool starting = false;
        try
        {
            foreach (var editor in editors)
            {
                try
                {
                    var window = EditorWindow(editor);
                    if (window == IntPtr.Zero) { starting = true; continue; }
                    var title = WindowTitle(window);
                    if (projectName.Length > 0 && !title.Equals(projectName, StringComparison.OrdinalIgnoreCase) &&
                        !title.StartsWith(projectName + " ", StringComparison.OrdinalIgnoreCase)) continue;
                    return BringForward(window);
                }
                catch (Exception ex) when (ex is InvalidOperationException or Win32Exception) { }
            }
        }
        finally { foreach (var editor in editors) editor.Dispose(); }
        if (starting && projectPath.Length == 0) return "Unreal Editor is starting. Click Show again when it finishes loading.";
        if (projectPath.Length == 0)
        {
            StartHost(engineDirectory, showWindow: true);
            return "Opening the Unreal Editor MCP host…";
        }
        var engine = Path.GetFullPath(engineDirectory.Trim());
        using var version = JsonDocument.Parse(File.ReadAllText(Path.Combine(engine, "Engine", "Build", "Build.version")));
        if (version.RootElement.GetProperty("MajorVersion").GetInt32() != 5 || version.RootElement.GetProperty("MinorVersion").GetInt32() != 8)
            throw new ArgumentException("Choose an Unreal Engine 5.8 installation.");
        var executable = Path.Combine(engine, "Engine", "Binaries", "Win64", "UnrealEditor.exe");
        if (!File.Exists(executable)) throw new FileNotFoundException("UnrealEditor.exe was not found.", executable);
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(projectPath)!, WindowStyle = ProcessWindowStyle.Normal };
        start.ArgumentList.Add(projectPath);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Unreal Editor could not be started.");
        shownProjects[projectPath] = process.Id;
        return "Opening Unreal project: " + projectPath;
    }

    public static void StartHost(string engineDirectory, bool showWindow = false)
    {
        var engine = Path.GetFullPath(engineDirectory);
        var version = JsonDocument.Parse(File.ReadAllText(Path.Combine(engine,"Engine","Build","Build.version")));
        using (version)
            if (version.RootElement.GetProperty("MajorVersion").GetInt32()!=5 || version.RootElement.GetProperty("MinorVersion").GetInt32()!=8)
                throw new ArgumentException("Choose an Unreal Engine 5.8 installation.");
        var exe=Path.Combine(engine,"Engine","Binaries","Win64","UnrealEditor.exe");
        if (!File.Exists(exe)) throw new FileNotFoundException("UnrealEditor.exe was not found.",exe);
        // A separate host means no existing user project needs changing or restarting.
        // Use a fresh folder on each launch so loaded Python modules are never replaced in place.
        var host=Path.Combine(Path.GetDirectoryName(SystemsLibraryStore.DefaultPath)!,"UnrealMcpHosts",Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(host);
        var bridge=Path.Combine(AppContext.BaseDirectory,"UnrealBridge","PDQuickFacility");
        foreach(var source in Directory.GetFiles(bridge,"*",SearchOption.AllDirectories))
        {
            if (source.Contains("__pycache__")) continue;
            var target=Path.Combine(host,"Plugins","PDQuickFacility",Path.GetRelativePath(bridge,source));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);File.Copy(source,target);
        }
        var project=Path.Combine(host,"PDQuickMcpHost.uproject");
        File.WriteAllText(project,JsonSerializer.Serialize(new {FileVersion=3,EngineAssociation="5.8",Plugins=new[]{new{Name="PDQuickFacility",Enabled=true}}}));
        var start=new ProcessStartInfo(exe){UseShellExecute=false,WorkingDirectory=host,WindowStyle=showWindow ? ProcessWindowStyle.Normal : ProcessWindowStyle.Hidden};
        start.ArgumentList.Add(project);start.ArgumentList.Add("-ExecCmds=ModelContextProtocol.StartServer");start.ArgumentList.Add("-NoSplash");
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Unreal Editor could not be started.");
        shownProjects[""] = process.Id;
    }
}
