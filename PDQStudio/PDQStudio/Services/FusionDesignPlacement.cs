using System.IO;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using CAD.Scripting;
using Microsoft.Data.Sqlite;

namespace PDQStudio.Services;

public sealed record FusionDesignPlacement(string DesignId, string Name, string Kind,
    string? ParentDesignId, string? ParentName, bool HasParent)
{
    public CAD.CAD_FusionModelReference? ParentFusionModel { get; init; }
    public CAD.CAD_FusionModelReference? ChildFusionModel { get; init; }
    public bool IsSubassembly => Kind == "Assembly" && HasParent;

    public string? SubassemblyLinkError
    {
        get
        {
            if (!IsSubassembly)
                return null;
            if (ParentFusionModel is not { ProjectId.Length: > 0, DocumentId.Length: > 0 })
                return $"Link the saved Fusion model for {ParentName} in Edit Design > MyModel and save the design.";
            if (ChildFusionModel is not { ProjectId.Length: > 0, DocumentId.Length: > 0 })
                return $"Link the saved Fusion model for {Name} in Edit Design > MyModel and save the design.";
            if (ParentFusionModel.ProjectId != ChildFusionModel.ProjectId)
                return "Fusion requires a linked subassembly and its parent document to be in the same Fusion project.";
            if (ParentFusionModel.DocumentId == ChildFusionModel.DocumentId)
                return "The subassembly and its parent are linked to the same Fusion document. Select the subassembly's own model.";
            return null;
        }
    }
}

/// <summary>Reads the assigned parent without hydrating whole CAD object graphs.</summary>
public sealed class FusionDesignPlacementStore(string database)
{
    public FusionDesignPlacement Load(string projectId, ProjectDesign design)
    {
        var kind = design.Model.ModelType switch
        {
            CAD.CAD_Model.CAD_ModelTypeEnum.Assembly => "Assembly",
            CAD.CAD_Model.CAD_ModelTypeEnum.Component => "Part",
            _ => throw new InvalidOperationException("Select an assembly or component design.")
        };
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource=database, Mode=SqliteOpenMode.ReadOnly, Pooling=false }.ToString());
        db.Open();
        using var cmd=db.CreateCommand();
        string table=kind=="Assembly" ? "CAD_Assembly" : "CAD_Part";
        string path=kind=="Assembly" ? "MyParentAssembly" : "MyAssembly";
        cmd.CommandText=$"""
            SELECT json_extract(DataJson,'$.{path}.AssemblyId'),json_extract(DataJson,'$.{path}.Name'),json_type(DataJson,'$.{path}'),
                   json_extract(DataJson,'$.MyModel.FusionModel')
            FROM [{table}] WHERE ProjectId=$project AND DesignId=$design LIMIT 2;
            """;
        cmd.Parameters.AddWithValue("$project",projectId);cmd.Parameters.AddWithValue("$design",design.Id);
        string? parentId,parentName; bool hasParent;
        CAD.CAD_FusionModelReference? childFusionModel = null;
        using (var reader=cmd.ExecuteReader())
        {
            if(!reader.Read()) throw new InvalidOperationException("Open Edit for this design and save its assembly or component properties first.");
            parentId=reader.IsDBNull(0)?null:reader.GetString(0);
            parentName=reader.IsDBNull(1)?null:reader.GetString(1);
            hasParent=!reader.IsDBNull(2) && reader.GetString(2)!="null";
            if (kind == "Assembly" && !reader.IsDBNull(3))
                childFusionModel = JsonSerializer.Deserialize<CAD.CAD_FusionModelReference>(reader.GetString(3));
            if(reader.Read()) throw new InvalidOperationException("More than one saved CAD object is linked to this design. Resolve the duplicate before adding it to Fusion.");
        }
        if (kind=="Part" && !hasParent)
            throw new InvalidOperationException("Assign a parent assembly in Edit Design before adding this component to Fusion.");
        string? parentDesignId=null;
        CAD.CAD_FusionModelReference? parentFusionModel = null;
        if(hasParent)
        {
            if(string.IsNullOrWhiteSpace(parentId) && string.IsNullOrWhiteSpace(parentName))
                throw new InvalidOperationException("The saved parent assembly has no identity. Select the parent again in Edit Design.");
            using var parent=db.CreateCommand();
            const string fields = "DesignId, DisplayName, json_extract(DataJson, '$.MyModel.FusionModel')";
            parent.CommandText=parentId is not null
                ? $"SELECT {fields} FROM CAD_Assembly WHERE ProjectId=$project AND RecordId=$id"
                : $"SELECT {fields} FROM CAD_Assembly WHERE ProjectId=$project AND DisplayName=$name COLLATE NOCASE LIMIT 2";
            parent.Parameters.AddWithValue("$project",projectId);
            parent.Parameters.AddWithValue("$id",(object?)parentId??DBNull.Value);
            parent.Parameters.AddWithValue("$name",(object?)parentName??DBNull.Value);
            using var r=parent.ExecuteReader();
            if(!r.Read()) throw new InvalidOperationException("The assigned parent assembly is not in this project. Add the parent first.");
            parentDesignId=r.IsDBNull(0)?null:r.GetString(0);parentName=r.GetString(1);
            if (!r.IsDBNull(2))
                parentFusionModel = JsonSerializer.Deserialize<CAD.CAD_FusionModelReference>(r.GetString(2));
            if(r.Read()) throw new InvalidOperationException("The parent assembly name is ambiguous. Select the exact parent in Edit Design.");
        }
        return new(design.Id,design.Model.Name ?? "Unnamed design",kind,parentDesignId,parentName,hasParent)
        {
            ParentFusionModel = parentFusionModel,
            ChildFusionModel = childFusionModel ?? design.Model.FusionModel
        };
    }
}

public sealed class FusionDesignPlacementService(ICADScriptRunner runner)
{
    public async Task<string> AddAsync(string fusionProjectId,FusionDesignPlacement placement)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fusionProjectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(placement.DesignId);
        ArgumentException.ThrowIfNullOrWhiteSpace(placement.Name);
        if (placement.SubassemblyLinkError is { } linkError)
            throw new InvalidOperationException(linkError);
        var target = placement.ParentFusionModel;
        if (target is not null && !string.Equals(target.ProjectId, fusionProjectId, StringComparison.Ordinal))
            throw new InvalidOperationException("Select the Fusion project that contains the parent assembly’s linked model.");
        var payload=Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new {
            projectId=fusionProjectId, designId=placement.DesignId, name=placement.Name,
            parentId=placement.ParentDesignId, parentName=placement.ParentName, hasParent=placement.HasParent,
            targetDocumentId=target?.DocumentId,
            childDocumentId=placement.IsSubassembly ? placement.ChildFusionModel?.DocumentId : null
        })));
        var script=$$"""
import adsk.core, adsk.fusion, base64, json
r = json.loads(base64.b64decode('{{payload}}').decode('utf-8'))
app = adsk.core.Application.get()
doc = app.activeDocument
if r['targetDocumentId']:
    target_file = app.data.findFileById(r['targetDocumentId'])
    if target_file is None or target_file.parentProject is None or target_file.parentProject.id != r['projectId']:
        raise RuntimeError('The parent assembly linked model is unavailable in this Fusion project. Check the MyModel link in Edit Design.')
    doc = next((item for item in app.documents if item.dataFile and item.dataFile.id == target_file.id), None)
    if doc is None:
        doc = app.documents.open(target_file, True)
    if doc is None:
        raise RuntimeError('Fusion could not open the linked parent assembly model.')
    doc.activate()
if doc is None or doc.dataFile is None:
    raise RuntimeError('Open a saved Fusion design in the chosen project first, or link the parent assembly in Edit Design > MyModel.')
design = adsk.fusion.Design.cast(doc.products.itemByProductType('DesignProductType'))
if design is None:
    raise RuntimeError('The Fusion document is not a mechanical design.')
try:
    project = doc.dataFile.parentProject
    project_id = project.id if project else None
except Exception as exc:
    raise RuntimeError('Fusion cannot read the active design\'s project yet. Wait for the design to finish saving and syncing, then reopen it and try again. Fusion reported: ' + str(exc))
if not project_id:
    raise RuntimeError('Fusion cannot identify the active design\'s project. Save and reopen the design, then try again.')
if project_id != r['projectId']:
    raise RuntimeError('The active Fusion design belongs to a different project.')
if not r['childDocumentId'] and hasattr(design, 'designIntent') and hasattr(adsk.fusion, 'DesignIntentTypes'):
    if design.designIntent != adsk.fusion.DesignIntentTypes.HybridDesignIntentType:
        raise RuntimeError('PDQ_HYBRID_REQUIRED: This operation creates internal components and needs a Hybrid Design. In Fusion, expand Document Settings, click the edit icon beside Design Type, select Hybrid Design, and save the design before retrying.')
root = design.rootComponent
parent = root
if r['hasParent'] and not r['targetDocumentId']:
    matches = []
    if r['parentId']:
        for attr in design.findAttributes('PDQDesign', r['parentId']):
            occ = adsk.fusion.Occurrence.cast(attr.parent)
            if occ and occ.isValid:
                matches.append(occ)
    if not matches and r['parentName']:
        for occ in root.allOccurrences:
            if occ.component.name == r['parentName']:
                matches.append(occ)
        if root.name == r['parentName']:
            if matches:
                raise RuntimeError('Parent assembly matches the root and another occurrence in Fusion. Resolve the ambiguity first.')
            parent = root
        elif not matches:
            raise RuntimeError('Parent assembly "' + r['parentName'] + '" is not in this Fusion design. Add the parent first.')
    if len(matches) > 1:
        raise RuntimeError('Parent assembly matches more than one occurrence in Fusion. Resolve the ambiguity first.')
    if matches:
        parent = matches[0].component
    elif not r['parentName']:
        raise RuntimeError('Parent assembly is not in this Fusion design. Add the parent first.')
def references_child(occ):
    if not occ.isReferencedComponent:
        return False
    reference = occ.documentReference
    return reference is not None and reference.dataFile is not None and reference.dataFile.id == r['childDocumentId']

previous = design.findAttributes('PDQDesign', r['designId'])
if r['childDocumentId']:
    existing = [occ for occ in parent.occurrences if references_child(occ)]
    if existing:
        print(json.dumps({'designId':r['designId'], 'name':r['name'], 'existing':True}))
    else:
        if previous or any(occ.component.name == r['name'] for occ in parent.occurrences):
            raise RuntimeError('A component already represents this design in Fusion. Review the existing occurrence before adding the linked model.')
        child_file = app.data.findFileById(r['childDocumentId'])
        if child_file is None or child_file.parentProject is None or child_file.parentProject.id != project_id:
            raise RuntimeError('The linked subassembly file is unavailable in the parent Fusion project. Check its MyModel link in Edit Design.')
        if child_file.id == doc.dataFile.id:
            raise RuntimeError('A Fusion assembly cannot reference itself.')
        entity = parent.occurrences.addByInsert(child_file, adsk.core.Matrix3D.create(), True)
        if entity is None or not entity.isValid:
            raise RuntimeError('Fusion could not insert the linked subassembly into the parent design.')
        print(json.dumps({'designId':r['designId'], 'name':r['name'], 'existing':False}))
elif previous:
    direct = [o for o in parent.occurrences if o.attributes.itemByName('PDQDesign', r['designId'])]
    if len(previous) != 1 or len(direct) != 1:
        raise RuntimeError('This design already exists elsewhere in Fusion. Check its parent before retrying.')
    print(json.dumps({'designId':r['designId'], 'name':direct[0].component.name, 'existing':True}))
else:
    if any(o.component.name == r['name'] for o in parent.occurrences):
        raise RuntimeError('A component with this name already exists under the parent without a PD Quick identity. Resolve the duplicate first.')
    entity = None
    try:
        entity = parent.occurrences.addNewComponent(adsk.core.Matrix3D.create())
        if entity is None or not entity.isValid:
            raise RuntimeError('Fusion did not create a valid component.')
        entity.component.name = r['name']
        if entity.attributes.add('PDQDesign', r['designId'], r['name']) is None:
            raise RuntimeError('Could not record the design identity.')
        app.activeViewport.refresh()
        print(json.dumps({'designId':r['designId'], 'name':r['name'], 'existing':False}))
    except:
        if entity is not None and entity.isValid:
            entity.deleteMe()
        raise
""";
        ScriptResult result;
        try { result=await runner.ExecuteAsync(new GeneratedPackage { Language=ScriptLanguage.Python,Kind=ScriptKind.Script,Metadata=new ScriptMetadata { Name="PDQPlaceDesign" },EntryFile="place.py",Files=new Dictionary<string,string>{{"place.py",script}} }); }
        catch(HttpRequestException ex) when(IsConnectionRefused(ex))
        { throw new InvalidOperationException("Cannot connect to the DWM Fusion add-in on port 18750. In Fusion, open Utilities > Add-Ins, run DWM_FusionAddIn, and open a saved design in the chosen project before trying again.",ex); }
        catch(Exception ex) when(ex is HttpRequestException or OperationCanceledException)
        { throw new InvalidOperationException("Fusion did not confirm the operation. Check the active design before retrying.",ex); }
        if(!result.Success)
        {
            const string marker="PDQ_HYBRID_REQUIRED: ";
            var error=result.Error??"Fusion rejected the placement.";
            var position=error.LastIndexOf(marker,StringComparison.Ordinal);
            if(position>=0) error=error[(position+marker.Length)..].Split('\n')[0].Trim();
            else if (error.StartsWith("Traceback", StringComparison.Ordinal))
            {
                var runtimeError = error.Split('\n').LastOrDefault(line => line.StartsWith("RuntimeError: ", StringComparison.Ordinal));
                if (runtimeError is not null) error = runtimeError["RuntimeError: ".Length..].Trim();
            }
            throw new InvalidOperationException(error);
        }
        using var receipt=JsonDocument.Parse(result.Output??"{}");
        if(!receipt.RootElement.TryGetProperty("designId",out var id)||id.GetString()!=placement.DesignId)
            throw new InvalidOperationException("Fusion returned no matching receipt. Check the active design before retrying.");
        return (receipt.RootElement.GetProperty("existing").GetBoolean()?"Already in Fusion: ":"Added to Fusion: ")+receipt.RootElement.GetProperty("name").GetString()+". Save the Fusion design to keep the change.";
    }

    private static bool IsConnectionRefused(Exception error)
    {
        for (Exception? current = error; current != null; current = current.InnerException)
            if (current is SocketException socket && socket.SocketErrorCode == SocketError.ConnectionRefused)
                return true;
        return false;
    }
}
