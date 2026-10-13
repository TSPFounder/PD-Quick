using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using CAD;
using PDQStudio.Services;

namespace PDQStudio.Views;

/// <summary>Explicit push/pull editor: local layout edits never silently overwrite the UE scene.</summary>
public sealed class UnrealFacilityWindow : Window
{
    private readonly UnrealFacilityStore store = new();
    private readonly ManufacturingToolStore tools = new();
    private readonly FacilityLayout layout;
    private readonly ObservableCollection<EquipmentPlacement> placements;
    private readonly StackPanel body = new() { Margin = new Thickness(22) };
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,12,0,0) };
    private readonly DataGrid grid = new() { AutoGenerateColumns=false, CanUserAddRows=false, CanUserDeleteRows=false, MinHeight=250, Height=310, SelectionMode=DataGridSelectionMode.Extended };
    private readonly TextBox project = new(), level = new(), endpoint = new();
    private readonly ComboBox equipment = new() { Width=210, DisplayMemberPath="Name" };
    private readonly TextBox name = new() { Width=150 };
    private readonly ComboBox type = new() { Width=150, ItemsSource=Enum.GetValues<ManufacturingTool.ToolTypeEnum>(), SelectedIndex=0 };
    private readonly TextBox columns = new() { Width=45,Text="3" }, spacing = new() { Width=60,Text="3" };
    private bool busy;

    public UnrealFacilityWindow(string projectId, string projectName)
    {
        Title="Manufacturing Facility — "+projectName; Width=1250; Height=880;
        Background=new SolidColorBrush(Color.FromRgb(25,29,33)); Foreground=Brushes.White;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        layout=store.Load(projectId); placements=new(layout.Placements);
        Content=new ScrollViewer { Content=body, VerticalScrollBarVisibility=ScrollBarVisibility.Auto };
        body.Children.Add(new TextBlock {Text="Manufacturing Facility",FontSize=26,Margin=new Thickness(0,0,0,15)});
        Field("Unreal project (.uproject)",project,layout.UnrealProjectPath);
        var setup=Row(); Button(setup,"Browse project",()=>Browse()); Button(setup,"Install Unreal bridge",()=>Install());
        Field("Level asset path (open this saved level in Unreal, e.g. /Game/Maps/Factory)",level,layout.LevelPath);
        Field("Local Unreal MCP endpoint",endpoint,layout.Endpoint);
        var connection=Row(); Button(connection,"Connect / Inspect",()=>Run("inspect",false));
        body.Children.Add(new TextBlock {Text="Equipment",FontSize=19,Margin=new Thickness(0,14,0,6)});
        var create=Row(); create.Children.Add(new TextBlock{Text="Name ",VerticalAlignment=VerticalAlignment.Center}); create.Children.Add(name);create.Children.Add(type);
        Button(create,"Create equipment",()=>CreateEquipment());
        var add=Row(); add.Children.Add(equipment); Button(add,"Add equipment instance",()=>Add()); Button(add,"Refresh equipment",()=>LoadTools());
        body.Children.Add(new TextBlock{Text="Positions are metres; angles are degrees. Asset/material paths use Unreal Copy Reference paths. Material overrides affect slot 0 on each mesh; blank keeps the current material.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,8)});
        TextColumn("Name","Name",140);TextColumn("Asset path","AssetPath",240);
        foreach(var field in new[]{"X","Y","Z","Yaw","Pitch","Roll"}) TextColumn(field,field,65);
        grid.Columns.Add(new DataGridCheckBoxColumn{Header="Visible",Binding=new Binding("Visible")});
        TextColumn("Material override","MaterialPath",230);TextColumn("Actor (readback)","ActorPath",220,true);
        grid.ItemsSource=placements;body.Children.Add(grid);
        var arrange=Row(); arrange.Children.Add(new TextBlock{Text="Columns ",VerticalAlignment=VerticalAlignment.Center});arrange.Children.Add(columns);
        arrange.Children.Add(new TextBlock{Text="  Spacing (m) ",VerticalAlignment=VerticalAlignment.Center});arrange.Children.Add(spacing);
        Button(arrange,"Arrange selected in rows",()=>Arrange());Button(arrange,"Remove local placement",()=>Remove());
        body.Children.Add(new TextBlock{Text="Row arrangement starts at (0,0), preserving height and rotation. Spacing is centre-to-centre; this does not check aisle clearance. Removing a local placement does not delete its Unreal actor.",TextWrapping=TextWrapping.Wrap});
        var actions=Row();Button(actions,"Save layout to DB + JSON",()=>Save());Button(actions,"Place / Update selected in Unreal",()=>Run("apply",true));
        Button(actions,"Read positions from Unreal",()=>Run("inspect",false));Button(actions,"Save Unreal level",()=>Run("save",false));
        body.Children.Add(status);
        LoadTools();
    }
    private void Field(string label, TextBox box,string value) { body.Children.Add(new TextBlock{Text=label,Margin=new Thickness(0,8,0,3)});box.Text=value;body.Children.Add(box); }
    private WrapPanel Row(){var row=new WrapPanel{Margin=new Thickness(0,8,0,4)};body.Children.Add(row);return row;}
    private void Button(Panel panel,string text,Action action)
    {
        var button=new Button{Content=text,Padding=new Thickness(12,7,12,7),Margin=new Thickness(0,0,8,4),Background=Brushes.DarkCyan,Foreground=Brushes.White};
        button.Click+=(_,_)=>{if(busy)return;try{action();}catch(Exception ex){status.Text=ex.Message;}};panel.Children.Add(button);
    }
    private void TextColumn(string title,string property,double width,bool readOnly=false)=>grid.Columns.Add(new DataGridTextColumn{Header=title,Binding=new Binding(property){UpdateSourceTrigger=UpdateSourceTrigger.LostFocus},Width=width,IsReadOnly=readOnly});
    private void LoadTools(){equipment.ItemsSource=tools.Load(layout.ProjectId);equipment.SelectedIndex=0;}
    private void CreateEquipment()
    {
        var tool=new ManufacturingTool{Name=name.Text,ToolType=(ManufacturingTool.ToolTypeEnum)type.SelectedItem};
        tools.Save(layout.ProjectId,tool);LoadTools(); equipment.SelectedItem=((IEnumerable<ManufacturingTool>)equipment.ItemsSource).First(t=>t.Id==tool.Id);name.Clear();
        status.Text="Equipment saved to the manufacturing tools table and JSON. Add an instance to the layout.";
    }
    private void Add()
    {
        if(equipment.SelectedItem is not ManufacturingTool tool) throw new InvalidOperationException("Select equipment first.");
        var asset=placements.FirstOrDefault(p=>p.ToolId==tool.Id)?.AssetPath ?? "";
        var item=new EquipmentPlacement{ToolId=tool.Id,Name=tool.Name,AssetPath=asset};placements.Add(item);grid.SelectedItem=item;
    }
    private void Commit()
    {
        if(!grid.CommitEdit(DataGridEditingUnit.Cell,true)||!grid.CommitEdit(DataGridEditingUnit.Row,true))throw new InvalidOperationException("Fix invalid grid values before continuing.");
        layout.UnrealProjectPath=project.Text.Trim();layout.LevelPath=level.Text.Trim();layout.Endpoint=endpoint.Text.Trim();layout.Placements=placements.ToList();
    }
    private void Save(){Commit();status.Text="Saved layout: "+store.Save(layout);}
    private void Arrange(){Commit();UnrealFacilityStore.ArrangeRows(grid.SelectedItems.Cast<EquipmentPlacement>().ToList(),int.Parse(columns.Text),double.Parse(spacing.Text));grid.Items.Refresh();status.Text="Local layout arranged. Select rows and use Place / Update to apply it in Unreal.";}
    private void Remove()
    {
        var selected=grid.SelectedItems.Cast<EquipmentPlacement>().ToArray();
        if(selected.Length==0)return;
        if(!RemovalConfirmation.Confirm(this,$"Remove {selected.Length} selected local placement(s)? Unreal actors will remain in the scene."))return;
        foreach(var row in selected)placements.Remove(row);
        status.Text="Local placements removed. Save the layout to persist this change. Unreal actors were not deleted.";
    }
    private void Browse(){var picker=new Microsoft.Win32.OpenFileDialog{Filter="Unreal projects|*.uproject"};if(picker.ShowDialog(this)==true)project.Text=picker.FileName;}
    private void Install()
    {
        Commit();if(!File.Exists(layout.UnrealProjectPath)||Path.GetExtension(layout.UnrealProjectPath)!=".uproject")throw new ArgumentException("Choose an existing .uproject.");
        var source=Path.Combine(AppContext.BaseDirectory,"UnrealBridge","PDQuickFacility");
        var target=Path.Combine(Path.GetDirectoryName(layout.UnrealProjectPath)!,"Plugins","PDQuickFacility");
        foreach(var file in Directory.GetFiles(source,"*",SearchOption.AllDirectories))
        {
            var dest=Path.Combine(target,Path.GetRelativePath(source,file));Directory.CreateDirectory(Path.GetDirectoryName(dest)!);File.Copy(file,dest,true);
        }
        var doc=JsonNode.Parse(File.ReadAllText(layout.UnrealProjectPath))!.AsObject();
        var plugins=doc["Plugins"] as JsonArray ?? new JsonArray();if(doc["Plugins"] is null)doc["Plugins"]=plugins;
        foreach(var pluginName in new[]{"PDQuickFacility","ModelContextProtocol"})
        {
            var entry=plugins.FirstOrDefault(p=>p?["Name"]?.GetValue<string>()==pluginName);
            if(entry is null)plugins.Add(new JsonObject{["Name"]=pluginName,["Enabled"]=true});else entry["Enabled"]=true;
        }
        File.Copy(layout.UnrealProjectPath,layout.UnrealProjectPath+".pdquick-"+DateTime.UtcNow.ToString("yyyyMMddHHmmssfff")+".bak");
        File.WriteAllText(layout.UnrealProjectPath,doc.ToJsonString(new JsonSerializerOptions{WriteIndented=true}));store.Save(layout);
        status.Text="Bridge installed. Restart Unreal, open the matching saved level, and run ModelContextProtocol.StartServer in its console (or enable MCP Auto Start Server). Then Connect / Inspect.";
    }
    private async void Run(string operation,bool selected)
    {
        if(busy)return;
        try
        {
            Commit();var chosen=selected?grid.SelectedItems.Cast<EquipmentPlacement>().ToList():placements.ToList();
            if(selected&&chosen.Count==0)throw new InvalidOperationException("Select equipment rows first.");
            // Persist intended state before external work. Retrying uses stable actor IDs.
            store.Save(layout);
            var request=new FacilityLayout{ProjectId=layout.ProjectId,UnrealProjectPath=layout.UnrealProjectPath,LevelPath=layout.LevelPath,Endpoint=layout.Endpoint,Placements=chosen};
            busy=true;body.IsEnabled=false;status.Text="Connecting to Unreal…";
            using var client=new UnrealFacilityClient(layout.Endpoint);await client.ConnectAsync();
            var response=await client.ExecuteAsync(operation,request);
            if(response.TryGetProperty("Placements",out var rows))
            {
                var read=JsonSerializer.Deserialize<List<EquipmentPlacement>>(rows.GetRawText(),UnrealFacilityStore.JsonOptions)!;
                foreach(var item in read){var index=placements.ToList().FindIndex(p=>p.Id==item.Id);if(index>=0)placements[index]=item;}
                layout.Placements=placements.ToList();store.Save(layout);
            }
            var missing=response.TryGetProperty("Missing",out var absent)?string.Join(", ",absent.EnumerateArray().Select(x=>x.GetString())):"";
            status.Text=operation=="apply"?"Equipment updated in Unreal. Layout saved to DB and JSON; use Save Unreal level to save the scene.":operation=="save"?"Unreal level saved.":"Scene inspected; matching actor positions saved to DB and JSON.";
            if(missing.Length>0)status.Text+=" Not placed in this level: "+missing;
        }
        catch(Exception ex){status.Text="Unreal operation did not complete: "+ex.Message+" If the connection dropped, inspect the scene before retrying.";}
        finally{busy=false;body.IsEnabled=true;}
    }
}
