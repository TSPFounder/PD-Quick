"""PD Quick bridge. Lengths in metres, angles in degrees, stable actor tags.

Asset paths must identify existing StaticMesh assets or Actor Blueprints.
Blank material means keep the asset's material; overrides affect slot zero.
"""
import json
import math
import os
import uuid
import unreal
import toolset_registry


def _tag(project, placement):
    return 'PDQuick:' + str(uuid.UUID(project)) + ':' + str(uuid.UUID(placement))


def _context(layout):
    requested = os.path.normcase(os.path.abspath(layout['UnrealProjectPath']))
    actual = os.path.normcase(os.path.abspath(unreal.Paths.convert_relative_path_to_full(unreal.Paths.get_project_file_path())))
    if requested != actual:
        raise ValueError('Connected Unreal project does not match the selected .uproject.')
    levels = unreal.get_editor_subsystem(unreal.LevelEditorSubsystem)
    level = levels.get_current_level().get_outermost().get_name()
    if not layout['LevelPath'].startswith('/Game/') or level != layout['LevelPath']:
        raise ValueError('Open the saved level ' + layout['LevelPath'] + ' in Unreal first. Current level: ' + level)
    if unreal.get_editor_subsystem(unreal.UnrealEditorSubsystem).get_game_world():
        raise ValueError('Stop Play in Editor before editing the facility.')
    return levels, unreal.get_editor_subsystem(unreal.EditorActorSubsystem)


def _read(actor, item):
    data = dict(item)
    pos = actor.get_actor_location()
    rot = actor.get_actor_rotation()
    data.update(Name=actor.get_actor_label(), X=pos.x/100, Y=pos.y/100, Z=pos.z/100,
                Pitch=rot.pitch, Yaw=rot.yaw, Roll=rot.roll, ActorPath=actor.get_path_name(),
                Visible=not actor.get_editor_property('hidden'))
    return data


def _execute(request):
    if request.get('Operation', '').startswith('project_'):
        from pdquick_projects import execute
        return execute(request)
    layout = request['Layout']
    operation = request['Operation']
    levels, subsystem = _context(layout)
    actors = subsystem.get_all_level_actors()
    if operation == 'inspect':
        result, missing = [], []
        for item in layout['Placements']:
            matches = [a for a in actors if a.actor_has_tag(_tag(layout['ProjectId'], item['Id']))]
            if len(matches) > 1:
                raise ValueError('Duplicate linked actors for ' + item['Name'])
            if matches:
                result.append(_read(matches[0], item))
            else:
                missing.append(item['Name'])
        return dict(Ok=True, Placements=result, Missing=missing)
    if operation == 'save':
        if not levels.save_current_level():
            raise RuntimeError('Unreal could not save the current level.')
        return dict(Ok=True)
    if operation != 'apply':
        raise ValueError('Unsupported operation.')
    # Validate the entire request before touching the scene.
    prepared = []
    for item in layout['Placements']:
        tag = _tag(layout['ProjectId'], item['Id'])
        if not all(math.isfinite(item[k]) for k in ('X','Y','Z','Yaw','Pitch','Roll')):
            raise ValueError('Invalid transform for ' + item['Name'])
        asset = unreal.load_asset(item['AssetPath'])
        if not isinstance(asset, (unreal.StaticMesh, unreal.Blueprint)):
            raise ValueError('Choose a StaticMesh or Actor Blueprint asset: ' + item['AssetPath'])
        actor_class = None
        if isinstance(asset, unreal.Blueprint):
            actor_class = unreal.EditorAssetLibrary.load_blueprint_class(item['AssetPath'])
            if not actor_class or not unreal.MathLibrary.class_is_child_of(actor_class, unreal.Actor.static_class()):
                raise ValueError('Blueprint must derive from Actor.')
        material = unreal.load_asset(item['MaterialPath']) if item.get('MaterialPath') else None
        if item.get('MaterialPath') and not isinstance(material, unreal.MaterialInterface):
            raise ValueError('Material not found: ' + item['MaterialPath'])
        matches = [a for a in actors if a.actor_has_tag(tag)]
        if len(matches) > 1:
            raise ValueError('Duplicate linked actors for ' + item['Name'])
        existing = matches[0] if matches else None
        asset_tag = 'PDQuickAsset:' + item['AssetPath']
        if existing and not existing.actor_has_tag(asset_tag):
            raise ValueError('Asset mapping changed for an existing actor. Use a new placement.')
        prepared.append((item,tag,asset_tag,asset,actor_class,material,existing))
    results, created, originals = [], [], []
    # One editor undo action; recover only actors touched by this request on failure.
    try:
        with unreal.ScopedEditorTransaction('PD Quick equipment placement'):
            for item,tag,asset_tag,asset,actor_class,material,actor in prepared:
                location = unreal.Vector(item['X']*100, item['Y']*100, item['Z']*100)
                rotation = unreal.Rotator(pitch=item['Pitch'], yaw=item['Yaw'], roll=item['Roll'])
                if actor is not None:
                    originals.append((actor, actor.get_actor_location(), actor.get_actor_rotation(),
                                      actor.get_actor_label(), actor.get_editor_property('hidden'),
                                      actor.is_temporarily_hidden_in_editor(), actor.get_folder_path(),
                                      [(m,m.get_material(0)) for m in actor.get_components_by_class(unreal.MeshComponent)]))
                if actor is None:
                    actor = subsystem.spawn_actor_from_class(actor_class or unreal.StaticMeshActor, location, rotation)
                    if actor is None:
                        raise RuntimeError('Could not spawn ' + item['Name'])
                    created.append(actor)
                    if actor_class is None:
                        actor.static_mesh_component.set_static_mesh(asset)
                    actor.set_editor_property('tags', [tag,asset_tag])
                    # CraftingStations defaults to a green construction-preview ghost.
                    # Facility placements represent finished equipment, not build previews.
                    if item['AssetPath'].startswith('/Game/CraftingStations/'):
                        base = unreal.load_class(None, '/Game/CraftingStations/Blueprints/BP_CraftingStationMaster.BP_CraftingStationMaster_C')
                        if base and unreal.MathLibrary.class_is_child_of(actor.get_class(), base):
                            actor.set_editor_property('Completed?', True)
                            actor.call_method('UserConstructionScript')
                actor.modify()
                actor.set_actor_label(item['Name'])
                actor.set_actor_location_and_rotation(location,rotation,False,True)
                actor.set_actor_hidden_in_game(not item['Visible'])
                actor.set_is_temporarily_hidden_in_editor(not item['Visible'])
                actor.set_folder_path('PDQuick/' + layout['ProjectId'])
                if material:
                    meshes = actor.get_components_by_class(unreal.MeshComponent)
                    if not meshes:
                        raise ValueError('Actor has no mesh for a material override: ' + item['Name'])
                    for mesh in meshes:
                        mesh.modify()
                        mesh.set_material(0, material)
                results.append(_read(actor,item))
    except Exception:
        for actor in created:
            subsystem.destroy_actor(actor)
        for actor,pos,rot,label,hidden,temp_hidden,folder,materials in originals:
            actor.set_actor_location_and_rotation(pos,rot,False,True)
            actor.set_actor_label(label)
            actor.set_actor_hidden_in_game(hidden)
            actor.set_is_temporarily_hidden_in_editor(temp_hidden)
            actor.set_folder_path(folder)
            for mesh,original in materials:
                mesh.set_material(0,original)
        raise
    return dict(Ok=True, Placements=results, Missing=[])


@unreal.uclass()
class PDQuickFacilityTools(unreal.ToolsetDefinition):
    """Project-scoped PD Quick facility equipment placement and inspection."""

    @toolset_registry.tool_call
    @staticmethod
    def execute(request_json: str) -> str:
        """Apply, inspect, or save equipment in the already-open matching project and level.

        Args:
            request_json: JSON request containing Operation and Layout.

        Returns:
            JSON with Ok, Placements, Missing, or Error.
        """
        try:
            return json.dumps(_execute(json.loads(request_json)))
        except Exception as error:
            return json.dumps(dict(Ok=False, Error=str(error)))
