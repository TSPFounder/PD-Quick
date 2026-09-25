using System.Text;
using System.Text.Json;
using CAD.Scripting;

namespace DWM.Shared.Tooling.Cad;

public sealed record FusionProjectFile(string Id, string Name, string Type, string Folder, string Extension, string Note);
public sealed record FusionProjectContents(List<FusionProjectFile> Files);
public sealed class FusionProjectContentsService(ICADScriptRunner runner)
{
    private const string FindProject = """
        import adsk.core, adsk.fusion, base64, json
        request = json.loads(base64.b64decode('PAYLOAD').decode('utf-8'))
        app = adsk.core.Application.get()
        project = None
        for hub in app.data.dataHubs:
            project = hub.dataProjects.itemById(request['projectId'])
            if project is not None:
                break
        if project is None:
            raise RuntimeError('Project unavailable. Check your Fusion account and project access.')
        """;

    public async Task<FusionProjectContents> ListAsync(string projectId)
    {
        var script = FindProject + "\n" + """
            files = []
            original = app.activeDocument
            def classify(file):
                ext = file.fileExtension.lower().lstrip('.')
                if ext in ('f2d', 'dwg', 'dxf'):
                    return 'Drawing', ''
                if ext in ('lbr', 'flbr'):
                    return 'Electronics Library', ''
                if ext in ('sch', 'brd', 'fsch', 'fbrd', 'fprj', 'epro'):
                    return 'Electronics', ''
                if ext not in ('f3d', 'f3z'):
                    return 'Other', ''
                doc = None
                owned = False
                try:
                    for opened in app.documents:
                        if opened.dataFile and opened.dataFile.id == file.id:
                            doc = opened
                            break
                    if doc is None:
                        doc = app.documents.open(file, False)
                        owned = doc is not None
                    if doc is None:
                        raise RuntimeError('Design could not be inspected.')
                    design = adsk.fusion.Design.cast(doc.products.itemByProductType('DesignProductType'))
                    if design is None:
                        return 'Design (type unavailable)', 'No mechanical design product was available.'
                    intent = design.designIntent
                    kinds = {
                        adsk.fusion.DesignIntentTypes.PartDesignIntentType: 'Part',
                        adsk.fusion.DesignIntentTypes.AssemblyDesignIntentType: 'Assembly',
                        adsk.fusion.DesignIntentTypes.HybridDesignIntentType: 'Hybrid'
                    }
                    return kinds.get(intent, 'Design (type unavailable)'), ''
                except Exception as ex:
                    return 'Design (type unavailable)', str(ex)
                finally:
                    if owned and doc is not None:
                        doc.close(False)
            def walk(folder, path):
                for file in folder.dataFiles:
                    kind, note = classify(file)
                    files.append({'Id':file.id, 'Name':file.name, 'Type':kind,
                                  'Folder':path, 'Extension':file.fileExtension, 'Note':note})
                for child in folder.dataFolders:
                    walk(child, path + '/' + child.name)
            try:
                walk(project.rootFolder, project.name)
            finally:
                if original is not None and original.isValid:
                    original.activate()
            print(json.dumps({'Files': files}))
            """;
        using var json = await ExecuteAsync(script, new { projectId });
        return json.RootElement.Deserialize<FusionProjectContents>()
            ?? throw new InvalidOperationException("Fusion returned no project contents.");
    }

    public async Task OpenFileAsync(string projectId, string fileId)
    {
        using var result = await ExecuteAsync(FindProject + "\n" + """
            file = app.data.findFileById(request['fileId'])
            if file is None or file.parentProject.id != project.id:
                raise RuntimeError('The selected file is no longer available in this project.')
            doc = app.documents.open(file, True)
            if doc is None:
                raise RuntimeError('Fusion could not open the selected file.')
            doc.activate()
            print(json.dumps({'ok':True}))
            """, new { projectId, fileId });
        RequireSuccess(result);
    }

    public async Task NewAsync(string projectId, string type, string? sourceId = null)
    {
        var command = type switch
        {
            "Part" => "NewPartDocumentCommand",
            "Assembly" => "NewAssemblyDocumentCommand",
            "Hybrid" => "NewHybridDocumentCommand",
            "Electronics" => "NewElectronDesignDocumentCommand",
            "Drawing" => "NewFusionDrawingDocumentCommand",
            "Electronics Library" => "NewElectronLbrDocumentCommand",
            _ => throw new ArgumentException("Choose a supported file type.", nameof(type))
        };
        if (type == "Drawing" && string.IsNullOrWhiteSpace(sourceId))
            throw new ArgumentException("Select a Part, Assembly, or Hybrid design for the drawing.");
        using var result = await ExecuteAsync(FindProject + "\n" + """
            app.data.activeHub = project.parentHub
            app.data.activeProject = project
            app.data.isDataPanelVisible = True
            app.data.refreshDataPanel()
            command = app.userInterface.commandDefinitions.itemById(request['command'])
            if command is None:
                raise RuntimeError('This creation command is unavailable in your Fusion version.')
            if request['type'] == 'Drawing':
                file = app.data.findFileById(request['sourceId'])
                if file is None or file.parentProject.id != project.id:
                    raise RuntimeError('The drawing source is no longer available in this project.')
                doc = app.documents.open(file, True)
                if doc is None:
                    raise RuntimeError('Fusion could not open the drawing source.')
                doc.activate()
                design = adsk.fusion.Design.cast(doc.products.itemByProductType('DesignProductType'))
                if design is None:
                    raise RuntimeError('Select a mechanical design as the drawing source.')
            if not command.execute():
                raise RuntimeError('Fusion could not start the creation workflow.')
            print(json.dumps({'ok':True}))
            """, new { projectId, type, command, sourceId });
        RequireSuccess(result);
    }

    private static void RequireSuccess(JsonDocument json)
    {
        if (!json.RootElement.TryGetProperty("ok", out var ok) || ok.ValueKind != JsonValueKind.True)
            throw new InvalidOperationException("Fusion did not confirm the action.");
    }

    private async Task<JsonDocument> ExecuteAsync(string source, object payload)
    {
        source = source.Replace("PAYLOAD", Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload))));
        ScriptResult result;
        try
        {
            result = await runner.ExecuteAsync(new GeneratedPackage
            {
                Language = ScriptLanguage.Python, Kind = ScriptKind.Script,
                Metadata = new ScriptMetadata { Name = "PDQuickProjectContents" },
                EntryFile = "PDQuickProjectContents.py",
                Files = new Dictionary<string, string> { ["PDQuickProjectContents.py"] = source }
            });
        }
        catch (HttpRequestException ex)
        {
            throw new InvalidOperationException("Could not reach Fusion. Open Fusion and enable the DWM Fusion add-in.", ex);
        }
        catch (OperationCanceledException ex)
        {
            throw new InvalidOperationException("Fusion stopped responding. Check Fusion before repeating a New action.", ex);
        }
        if (!result.Success) throw new InvalidOperationException(result.Error ?? "Fusion could not complete the action.");
        try { return JsonDocument.Parse(result.Output ?? ""); }
        catch (JsonException ex) { throw new InvalidOperationException("Fusion returned an unreadable response. Check Fusion before repeating a New action.", ex); }
    }
}
