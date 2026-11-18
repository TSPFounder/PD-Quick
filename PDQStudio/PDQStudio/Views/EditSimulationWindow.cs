using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using PDQStudio.Services;

namespace PDQStudio.Views;

public sealed class EditSimulationWindow : Window
{
    private readonly SimulationsStore store;
    private SimulationRecord record;
    private readonly TextBox name=new(), description=new(), projectPath=new(), endpoint=new(), engine=new(), ueName=new(), destination=new();
    private readonly ListBox packs=new(){SelectionMode=SelectionMode.Extended,DisplayMemberPath="Display",MinHeight=140};
    private readonly TextBlock status=new(){TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,8)};
    private readonly List<UnrealAssetPack> available=new();
    private readonly List<Control> actions=new();
    private readonly List<string> roots=new();
    private bool busy;
    public SimulationRecord SavedRecord => record;

    public EditSimulationWindow(SimulationRecord record,SimulationsStore store)
    {
        this.record=record;this.store=store;
        Title="Edit Simulation";Width=1000;Height=850;MinWidth=700;MinHeight=650;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Background=new SolidColorBrush(Color.FromRgb(25,29,33));Foreground=Brushes.White;
        var body=new DockPanel{Margin=new Thickness(25)};Content=body;
        var header=new TextBlock{Text="Edit Simulation",FontSize=28,Margin=new Thickness(0,0,0,14)};DockPanel.SetDock(header,Dock.Top);body.Children.Add(header);
        var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);body.Children.Add(footer);footer.Children.Add(status);
        var buttons=new WrapPanel();footer.Children.Add(buttons);
        Button(buttons,"Create UE Project",CreateProjectAsync);
        Button(buttons,"Save",()=>{Save();status.Text="Simulation saved.";return Task.CompletedTask;});
        Button(buttons,"Show",()=>{status.Text=UnrealSimulationSetup.ShowEditor(engine.Text,projectPath.Text);return Task.CompletedTask;});
        Button(buttons,"Close",()=>{Close();return Task.CompletedTask;});
        var top=new StackPanel();var form=new ScrollViewer{Content=top,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=490};
        DockPanel.SetDock(form,Dock.Top);body.Children.Add(form);
        SizeChanged+=(_,_)=>form.MaxHeight=Math.Max(180,ActualHeight-360);
        Field(top,"Name",name,record.Name);Field(top,"Description",description,record.Description);
        Field(top,"Unreal project (.uproject)",projectPath,record.UnrealProjectPath);
        FolderField(top,"UE 5.8 installation",engine,UnrealSimulationSetup.DefaultEngine,false);
        var safeName=System.Text.RegularExpressions.Regex.Replace(record.Name,"[^A-Za-z0-9_]","_");
        if(safeName.Length==0||!char.IsAsciiLetter(safeName[0]))safeName="Simulation_"+safeName;
        safeName=safeName[..Math.Min(safeName.Length,64)];
        Field(top,"New UE project name (letters, numbers, underscores)",ueName,safeName);
        FolderField(top,"New project folder (must not already exist)",destination,Path.Combine(UnrealSimulationSetup.DefaultProjectDirectory,safeName),true);
        Field(top,"Local Unreal MCP endpoint",endpoint,record.McpEndpoint);
        var connect=new WrapPanel{Margin=new Thickness(0,8,0,0)};top.Children.Add(connect);
        Button(connect,"Start UE 5.8 MCP",()=>{UnrealSimulationSetup.StartHost(engine.Text);status.Text="UE 5.8 is starting. Wait for the editor to finish loading, then click Refresh Asset Packs. If needed, run ModelContextProtocol.StartServer in its console.";return Task.CompletedTask;});
        Button(connect,"Refresh Asset Packs",LoadPacksAsync);
        Button(connect,"Add Asset Pack Folder",AddPackAsync);
        top.Children.Add(new TextBlock{Text="Asset Packs",FontSize=19,Margin=new Thickness(0,10,0,4)});
        top.Children.Add(new TextBlock{Text="Ctrl/Shift-click to select several downloaded content packs. Browse to packs containing a Content folder. Complete Content trees are copied; Fab cloud purchases must first be downloaded through Epic Games Launcher.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,8)});
        ScrollViewer.SetVerticalScrollBarVisibility(packs,ScrollBarVisibility.Auto);ScrollViewer.SetHorizontalScrollBarVisibility(packs,ScrollBarVisibility.Auto);
        packs.ItemsSource=available;body.Children.Add(packs);
        foreach(var path in record.AssetPackPaths)
            available.Add(new(Path.GetFileName(Path.GetDirectoryName(path))??path,path,"Saved selection"));
        packs.Items.Refresh();foreach(var pack in available)packs.SelectedItems.Add(pack);
        roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"Unreal Projects"));
        roots.Add(UnrealSimulationSetup.DefaultProjectDirectory);
        if(record.UnrealProjectPath.Length>0)roots.Add(Path.GetDirectoryName(record.UnrealProjectPath)!);
        Closing+=(_,e)=>{if(busy)e.Cancel=true;};
        status.Text="Use an existing UE 5.8 MCP session with the updated PD Quick bridge, or click Start UE 5.8 MCP. Refresh Asset Packs after it has loaded.";
        Loaded+=async(_,_)=>{busy=true;SetEnabled(false);try{await LoadPacksAsync();}catch(Exception ex){status.Text="Start UE 5.8 MCP, wait for the editor to load, then Refresh Asset Packs. "+ex.Message;}finally{busy=false;SetEnabled(true);}};
    }
    private void FolderField(Panel panel, string label, TextBox box, string value, bool projectDestination)
    {
        panel.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 5, 0, 2) });
        var row = new DockPanel();
        panel.Children.Add(row);
        box.Text = value;
        System.Windows.Automation.AutomationProperties.SetName(box, label);
        Button(row, "Browse…", () =>
        {
            var picker = new OpenFolderDialog
            {
                Title = projectDestination ? "Choose parent folder for the new UE project" : "Select Unreal Engine 5.8 installation folder",
                Multiselect = false
            };
            var initial = projectDestination ? Path.GetDirectoryName(box.Text.Trim()) : box.Text.Trim();
            if (Directory.Exists(initial)) picker.InitialDirectory = initial;
            if (picker.ShowDialog(this) == true)
                box.Text = projectDestination ? Path.Combine(picker.FolderName, ueName.Text.Trim()) : picker.FolderName;
            return Task.CompletedTask;
        });
        var browse = (Control)row.Children[0];
        DockPanel.SetDock(browse, Dock.Right);
        browse.Margin = new Thickness(8, 0, 0, 0);
        browse.ToolTip = projectDestination ? "Choose the parent folder where the new UE project will be created" : "Choose the UE 5.8 engine installation";
        System.Windows.Automation.AutomationProperties.SetName(browse, projectDestination ? "Browse UE project destination" : "Browse UE installation");
        row.Children.Add(box);
        actions.Add(box);
    }

    private void Field(Panel panel,string label,TextBox box,string value)
    {panel.Children.Add(new TextBlock{Text=label,Margin=new Thickness(0,5,0,2)});box.Text=value;panel.Children.Add(box);actions.Add(box);}
    private void Button(Panel panel,string label,Func<Task> action)
    {
        var button=new Button{Content=label,Padding=new Thickness(12,6,12,6),Margin=new Thickness(0,0,8,5)};
        actions.Add(button);panel.Children.Add(button);
        if(label=="Close"){button.Click+=(_,_)=>{if(!busy)Close();};return;}
        button.Click+=async(_,_)=>{if(busy)return;busy=true;SetEnabled(false);try{await action();}catch(Exception ex){status.Text=ex.Message;}finally{busy=false;SetEnabled(true);}};
    }
    private void SetEnabled(bool enabled){foreach(var control in actions)control.IsEnabled=enabled;packs.IsEnabled=enabled;}
    private void Save()
    {
        record=store.Update(record with{Name=name.Text,Description=description.Text,UnrealProjectPath=projectPath.Text,
            McpEndpoint=endpoint.Text.Trim(),AssetPackPaths=packs.SelectedItems.Cast<UnrealAssetPack>().Select(p=>p.Path).ToArray()});
    }
    private async Task LoadPacksAsync()
    {
        status.Text="Reading available asset packs through Unreal MCP…";
        using var client=new UnrealFacilityClient(endpoint.Text.Trim(),TimeSpan.FromMinutes(15));await client.ConnectAsync();
        var response=await client.ExecuteProjectAsync("project_asset_packs",new{SearchRoots=roots});
        var selected=packs.SelectedItems.Cast<UnrealAssetPack>().Select(p=>p.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach(var pack in JsonSerializer.Deserialize<List<UnrealAssetPack>>(response.GetProperty("AssetPacks").GetRawText())??new())
            if(!available.Any(p=>p.Path.Equals(pack.Path,StringComparison.OrdinalIgnoreCase)))available.Add(pack);
        packs.Items.Refresh();foreach(var pack in available.Where(p=>selected.Contains(p.Path)))packs.SelectedItems.Add(pack);
        status.Text=$"{available.Count} downloaded asset packs available. Select packs before Create UE Project.";
        if(response.TryGetProperty("Warnings",out var warnings))status.Text+=" "+string.Join(" ",warnings.EnumerateArray().Select(w=>w.GetString()));
    }
    private async Task AddPackAsync()
    {
        var picker=new OpenFolderDialog{Title="Select an asset pack/project folder containing Content"};
        if(picker.ShowDialog(this)!=true)return;
        roots.Add(picker.FolderName);await LoadPacksAsync();
    }
    private async Task CreateProjectAsync()
    {
        if(!string.IsNullOrWhiteSpace(projectPath.Text))throw new InvalidOperationException("This simulation already has a UE project. Clear its project path and Save before creating a replacement.");
        // Save the simulation's identity and selection first; a connection loss must not create a second record.
        Save();status.Text="Creating the UE 5.8 project and copying selected asset packs through MCP…";
        using var client=new UnrealFacilityClient(endpoint.Text.Trim(),TimeSpan.FromMinutes(15));await client.ConnectAsync();
        var result=await client.ExecuteProjectAsync("project_create",new{ProjectId=record.ProjectId,SimulationId=record.Id,
            ProjectName=ueName.Text.Trim(),Destination=destination.Text.Trim(),Description=description.Text,AssetPackPaths=record.AssetPackPaths});
        var path=result.GetProperty("UnrealProjectPath").GetString()??throw new InvalidOperationException("Unreal did not return a project path.");
        if(!File.Exists(path))throw new IOException("Unreal reported success but the project file is missing: "+path);
        projectPath.Text=path;
        try{Save();status.Text="UE 5.8 project created with the selected asset packs. Simulation saved: "+path;}
        catch(Exception ex){status.Text="UE project created at "+path+", but the simulation record could not be updated. Click Save again. "+ex.Message;}
    }
}
