# Manufacturing facility editing through Unreal MCP

In PD Quick, open a project, select **Make**, then **Manufacturing Facility…**.

## First connection

1. Browse to an existing UE 5.8 `.uproject` and click **Install Unreal bridge**. This copies only the bundled `PDQuickFacility` plugin into that project, enables the bridge and Unreal MCP, and backs up the `.uproject` before updating it.
2. Restart Unreal. Open a saved level, and copy its package path into the facility window (for example `/Game/Maps/Factory`, without the `.Factory` suffix).
3. In Unreal's console, run `ModelContextProtocol.StartServer`, or enable MCP Auto Start Server in Editor Preferences. The default endpoint is `http://127.0.0.1:8000/mcp`.
4. Click **Connect / Inspect**. The bridge rejects mismatched Unreal projects, mismatched levels, and Play in Editor sessions.

## Equipment and layout

- Create equipment with a name and `ManufacturingTool.ToolTypeEnum` type, or choose an existing project-owned tool. Creating equipment saves its record and individual JSON through `ManufacturingToolStore`.
- **Add equipment instance** creates a local placement row. Multiple instances may reference the same tool. Give each row an existing StaticMesh or Actor Blueprint asset path from the chosen Unreal project. Existing actors cannot be silently replaced by a different asset mapping.
- Positions are metres, converted to Unreal centimetres. Rotation is degrees. Scale comes from the source asset.
- Select one or more rows and click **Place / Update selected in Unreal**. Stable project/placement tags make retries update existing actors. A full request is validated before edits; a failed edit attempts to restore only the actors touched by that request.
- **Arrange selected in rows** changes the local layout starting at X=0,Y=0. Spacing is centre-to-centre; it does not account for equipment bounds or certify aisle clearance. Height and rotation are preserved.
- The **Visible** column updates game visibility and the editor's temporary visibility. A material override assigns an existing material to slot 0 of each mesh component. Blank preserves current materials; it does not reset overrides. This initial editor does not create material instances or edit arbitrary shader parameters.
- **Read positions from Unreal** explicitly imports linked actors' names, transforms, and visibility into the DB/JSON layout. Missing actors are reported, not deleted from the database. Actor paths are refreshed from the scene.
- **Save layout to DB + JSON** stores the local definition. **Save Unreal level** separately saves the entire current level, including other unsaved level edits.
- Removing a local placement does not delete its Unreal actor. The window currently manages one facility layout per PD Quick project. Save before closing to retain local grid edits.

## Storage and consistency

`FacilityLayouts` stores the project association, Unreal project/level, local endpoint, JSON export path, and layout snapshot. `UnrealAssetMappings` maps project/tool IDs to asset paths. `EquipmentPlacements` stores individual instances, transforms, visibility, material paths, and actor paths. Existing `ManufacturingTools` records supply equipment definitions.

All three facility tables live in PDQuick.db. Layout JSON is in `FacilityLayouts/<ProjectId>.json` beside the database. The SQLite update and file replacement use a transaction with file recovery on failure. Scene operations are a separate operation across processes; intended data is saved first, successful readback is saved afterward. If a connection drops, inspect before retrying. IDs prevent duplicate creation but this is not a distributed transaction.

Only localhost HTTP endpoints are accepted. The custom bridge exposes a fixed `apply`/`inspect`/`save` operation set, not arbitrary script execution.

## Validation

Automated C# tests cover project isolation, SQL/JSON updates, file-failure rollback, numeric validation, layout arrangement, MCP discovery/result parsing, and rejection of remote endpoints.

The integration was also exercised against the installed UE 5.8 in a separate test project: spawn a StaticMeshActor, update without duplication, inspect transforms, save and reopen the level, reject a wrong level, and perform inspect/apply/save through the actual C# MCP client. It has not been exercised with every Marketplace equipment Blueprint.
