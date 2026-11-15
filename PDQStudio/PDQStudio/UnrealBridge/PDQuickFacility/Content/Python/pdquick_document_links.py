"""Unreal Editor commands for project and asset document links."""

from pathlib import Path
import uuid
import unreal
from dwm_document_catalog import export_target, show_documents

_TAG = "DWM.DocumentTargetId"
_OWNER = "DWM.LinkedDocuments"


def target(project_only, register):
    project = Path(unreal.Paths.convert_relative_path_to_full(unreal.Paths.get_project_file_path()))
    identity = project.parent / "Config" / "DWMDocumentProjectId.txt"
    if not identity.is_file() and register:
        identity.parent.mkdir(parents=True, exist_ok=True)
        try:
            with identity.open("x", encoding="ascii") as stream:
                stream.write(str(uuid.uuid4()))
        except FileExistsError:
            pass
    if not identity.is_file():
        raise ValueError("Export a document target once to register this Unreal project.")
    scope = str(uuid.UUID(identity.read_text(encoding="ascii").strip()))
    result = dict(kind="Unreal Project", nativeId=scope, scope=scope,
                  name=project.stem, locator=str(project))
    if project_only:
        return result
    assets = unreal.EditorUtilityLibrary.get_selected_assets()
    if len(assets) != 1:
        raise ValueError("Select exactly one asset or level in the Content Browser.")
    asset = assets[0]
    subsystem = unreal.get_editor_subsystem(unreal.EditorAssetSubsystem)
    asset_id = subsystem.get_metadata_tag(asset, _TAG)
    if not asset_id and register:
        asset_id = str(uuid.uuid4())
        subsystem.set_metadata_tag(asset, _TAG, asset_id)
        if not subsystem.save_loaded_asset(asset, only_if_is_dirty=False):
            subsystem.remove_metadata_tag(asset, _TAG)
            raise ValueError("Could not save the asset identity. Check it out and export the target again.")
    if not asset_id:
        raise ValueError("Export a document target once to register this asset.")
    result.update(kind="Unreal Asset or Level", nativeId=str(uuid.UUID(asset_id)),
                  name=asset.get_path_name())
    return result


def run(action, project_only):
    try:
        exporting = action == "export"
        selection = target(project_only, exporting)
        if exporting:
            unreal.log("Document target exported to " + export_target(selection))
        else:
            show_documents(selection)
    except Exception as exc:
        unreal.log_error("Linked Documents: " + str(exc))


def register_menu():
    menus = unreal.ToolMenus.get()
    menus.unregister_owner_by_name(_OWNER)
    menu = menus.extend_menu("LevelEditor.MainMenu.Tools")
    for suffix, title, action, project in (
        ("ViewProject", "Project Linked Documents", "open", True),
        ("ViewAsset", "Selected Asset Linked Documents", "open", False),
        ("ExportProject", "Export Project Document Target", "export", True),
        ("ExportAsset", "Export Selected Asset Document Target", "export", False),
    ):
        entry = unreal.ToolMenuEntry(name="DWM.LinkedDocuments." + suffix,
                                     owner=unreal.ToolMenuOwner(_OWNER), type=unreal.MultiBlockType.MENU_ENTRY)
        entry.set_label(title)
        entry.set_string_command(unreal.ToolMenuStringCommandType.PYTHON, "",
                                 "import pdquick_document_links; pdquick_document_links.run({!r}, {!r})".format(action, project))
        menu.add_menu_entry("DWM.LinkedDocuments", entry)
    menus.refresh_all_widgets()
