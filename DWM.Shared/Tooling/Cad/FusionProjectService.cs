using System.Text;
using System.Text.Json;
using CAD.Scripting;

namespace DWM.Shared.Tooling.Cad;

public sealed record FusionProjectResult(string Id, string Name, string Hub);

/// <summary>Creates a cloud project through the existing Fusion main-thread script bridge.</summary>
public sealed class FusionProjectService(ICADScriptRunner runner)
{
    /// <summary>Shows the exact saved cloud project in Fusion's Data Panel.</summary>
    public async Task OpenAsync(string projectId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(projectId))
            throw new ArgumentException("Select a saved Fusion project.", nameof(projectId));
        var payload = Convert.ToBase64String(Encoding.UTF8.GetBytes(
            JsonSerializer.Serialize(new { id = projectId })));
        var source = $$"""
            import adsk.core, base64, json
            request = json.loads(base64.b64decode('{{payload}}').decode('utf-8'))
            app = adsk.core.Application.get()
            data = app.data
            project = None
            hubs = data.dataHubs
            for i in range(hubs.count):
                hub = hubs.item(i)
                project = hub.dataProjects.itemById(request['id'])
                if project is not None:
                    break
            if project is None:
                raise RuntimeError('The saved project is unavailable. Check your Fusion account and access; the project may have been deleted.')
            data.activeHub = project.parentHub
            data.isDataPanelVisible = True
            data.activeProject = project
            # Changing activeProject can leave the Data Panel displaying the previous project.
            if not data.refreshDataPanel():
                raise RuntimeError('Fusion selected the project but could not refresh the Data Panel. Try Edit again.')
            active = data.activeProject
            if active is None or active.id != request['id']:
                raise RuntimeError('Fusion did not activate the selected project.')
            print(json.dumps({'id': active.id}))
            """;
        ScriptResult result;
        try
        {
            result = await runner.ExecuteAsync(new GeneratedPackage
            {
                Language = ScriptLanguage.Python,
                Kind = ScriptKind.Script,
                Metadata = new ScriptMetadata { Name = "PDQuickOpenProject" },
                EntryFile = "PDQuickOpenProject.py",
                Files = new Dictionary<string, string> { ["PDQuickOpenProject.py"] = source }
            }, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new InvalidOperationException("Could not reach Fusion. Open Fusion and enable the DWM Fusion add-in, then click Edit again.", ex);
        }
        catch (OperationCanceledException ex)
        {
            throw new InvalidOperationException("Fusion did not finish responding. Check its Data Panel before trying Edit again.", ex);
        }
        if (!result.Success)
            throw new InvalidOperationException(result.Error ?? "Fusion could not open the selected project.");
        try
        {
            using var json = JsonDocument.Parse(result.Output ?? "");
            if (json.RootElement.GetProperty("id").GetString() != projectId)
                throw new FormatException("Unexpected project ID.");
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new InvalidOperationException("Fusion did not confirm that the selected project opened.", ex);
        }
    }
    public async Task<FusionProjectResult> CreateAsync(string name, string? description,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Enter a project name.", nameof(name));
        var payload = Convert.ToBase64String(Encoding.UTF8.GetBytes(
            JsonSerializer.Serialize(new { name = name.Trim(), description = description ?? "" })));
        // Encode user text as data, never executable Python.
        var source = $$"""
            import adsk.core, base64, json
            request = json.loads(base64.b64decode('{{payload}}').decode('utf-8'))
            app = adsk.core.Application.get()
            hub = app.data.activeHub
            if hub is None:
                raise RuntimeError('Sign in to Fusion and select a hub in the Data Panel.')
            hub_name = hub.name
            projects = hub.dataProjects
            for i in range(projects.count):
                if projects.item(i).name.casefold() == request['name'].casefold():
                    raise RuntimeError('A project with this name already exists in the selected hub. Choose another name.')
            project = projects.add(request['name'], request['description'])
            if project is None:
                raise RuntimeError('Fusion could not create the project. Check your connection and permission to create projects in this hub.')
            print(json.dumps({'id': project.id, 'name': project.name, 'hub': hub_name}))
            """;
        ScriptResult result;
        try
        {
            result = await runner.ExecuteAsync(new GeneratedPackage
            {
                Language = ScriptLanguage.Python,
                Kind = ScriptKind.Script,
                Metadata = new ScriptMetadata { Name = "PDQuickNewProject" },
                EntryFile = "PDQuickNewProject.py",
                Files = new Dictionary<string, string> { ["PDQuickNewProject.py"] = source }
            }, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new InvalidOperationException(
                "Could not reach Fusion. Open Fusion and enable the DWM Fusion add-in. If the connection dropped during creation, check the Data Panel before trying again.", ex);
        }
        catch (OperationCanceledException ex)
        {
            throw new InvalidOperationException(
                "Fusion did not finish responding. Check its Data Panel before retrying; the project may have been created.", ex);
        }
        if (!result.Success)
            throw new InvalidOperationException(result.Error ?? "Fusion reported a project creation failure.");
        try
        {
            using var json = JsonDocument.Parse(result.Output ?? "");
            var root = json.RootElement;
            var id = root.GetProperty("id").GetString();
            var projectName = root.GetProperty("name").GetString();
            var hubName = root.GetProperty("hub").GetString();
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(projectName) || string.IsNullOrWhiteSpace(hubName))
                throw new FormatException("Incomplete project receipt.");
            return new(id, projectName, hubName);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new InvalidOperationException(
                "Fusion returned no valid creation receipt. Check the Data Panel before trying again; the project may have been created.", ex);
        }
    }
}
