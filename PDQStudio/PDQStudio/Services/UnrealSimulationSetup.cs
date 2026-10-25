using System.Diagnostics;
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

    public static void StartHost(string engineDirectory)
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
        var start=new ProcessStartInfo(exe){UseShellExecute=false,WorkingDirectory=host,WindowStyle=ProcessWindowStyle.Hidden};
        start.ArgumentList.Add(project);start.ArgumentList.Add("-ExecCmds=ModelContextProtocol.StartServer");start.ArgumentList.Add("-NoSplash");
        Process.Start(start)?.Dispose();
    }
}
