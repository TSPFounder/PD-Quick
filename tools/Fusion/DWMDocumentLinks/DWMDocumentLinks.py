"""Linked Documents commands for Autodesk Fusion."""

import hashlib
import json
from pathlib import Path

import adsk.core
import adsk.drawing
from .dwm_document_catalog import export_target, show_documents

_panel = None
_commands = []
_handlers = []
_drawing_panel = None


def target(project_only):
    app = adsk.core.Application.get()
    file = app.activeDocument.dataFile if app.activeDocument else None
    project = file.parentProject if file else app.data.activeProject
    if not project:
        raise ValueError("Open a Fusion project first.")
    scope = project.parentHub.id + "/" + project.id
    if project_only:
        return dict(kind="Fusion Project", scope=scope, nativeId=project.id,
                    name=project.name, locator=project.id)
    if not file:
        raise ValueError("Save the active Fusion design or drawing first.")
    shared = file.sharedLink
    return dict(kind="Fusion Design or Drawing", scope=scope, nativeId=file.id, name=file.name,
                locator=(shared.linkURL if shared and shared.isShared else file.id), revision=file.versionId,
                filterRevision=file.versionId)


def export_sheet(identity):
    app = adsk.core.Application.get()
    doc = adsk.drawing.DrawingDocument.cast(app.activeDocument)
    if not doc or doc.isModified:
        raise ValueError("Open and save the drawing before exporting a sheet.")
    drawing = doc.drawing
    sheet, cancelled = app.userInterface.inputBox("Enter the active sheet name or number.",
                                                   "Export Fusion Drawing Sheet", "Sheet 1")
    if cancelled or not sheet.strip():
        return None
    picker = app.userInterface.createFileDialog()
    picker.title = "Export Fusion Drawing Sheet"
    picker.filter = "PDF files (*.pdf)"
    if picker.showSave() != adsk.core.DialogResults.DialogOK:
        return None
    pdf = Path(picker.filename)
    if pdf.suffix.lower() != ".pdf":
        pdf = pdf.with_suffix(".pdf")
    manager = drawing.exportManager
    options = manager.createPDFExportOptions(str(pdf))
    options.sheetsToExport = adsk.drawing.PDFSheetsExport.CurrentPDFSheetExport
    options.useLineWeights = True
    options.openPDF = False
    if not manager.execute(options):
        raise ValueError("Fusion could not export the active sheet.")
    manifest = pdf.with_suffix(".dwm-sheet.json")
    manifest.write_text(json.dumps(dict(scope=identity["scope"], nativeId=identity["nativeId"],
        revision=identity["revision"], sheet=sheet.strip(), pdfFile=pdf.name,
        sha256=hashlib.sha256(pdf.read_bytes()).hexdigest()), ensure_ascii=False), encoding="utf-8")
    pdf.with_suffix(".dwm-target.json").write_text(json.dumps(identity, ensure_ascii=False), encoding="utf-8")
    return str(manifest)


class Execute(adsk.core.CommandEventHandler):
    def __init__(self, action, project_only):
        super().__init__()
        self.action = action
        self.project_only = project_only

    def notify(self, args):
        ui = adsk.core.Application.get().userInterface
        try:
            result = self.action(target(self.project_only))
            if result:
                ui.messageBox("Target exported to\n" + result)
        except Exception as exc:
            ui.messageBox(str(exc), "Linked Documents")


class Created(adsk.core.CommandCreatedEventHandler):
    def __init__(self, action, project_only):
        super().__init__()
        self.execute = Execute(action, project_only)

    def notify(self, args):
        args.command.execute.add(self.execute)


def run(context):
    global _panel, _drawing_panel
    ui = adsk.core.Application.get().userInterface
    _panel = ui.allToolbarPanels.itemById("SolidScriptsAddinsPanel")
    drawing_workspace = next((workspace for workspace in ui.workspaces
                              if "drawing" in workspace.id.lower()), None)
    if drawing_workspace:
        _drawing_panel = drawing_workspace.toolbarPanels.add("dwmDrawingDocuments", "Linked Documents")
    for suffix, label, action, project in (
        ("designOpen", "Design Linked Documents", show_documents, False),
        ("projectOpen", "Project Linked Documents", show_documents, True),
        ("designExport", "Export Design Document Target", export_target, False),
        ("projectExport", "Export Project Document Target", export_target, True),
        ("sheetExport", "Export Drawing Sheet for Documents", export_sheet, False),
    ):
        command_id = "dwm_document_links_" + suffix
        definition = ui.commandDefinitions.addButtonDefinition(command_id, label, label)
        handler = Created(action, project)
        definition.commandCreated.add(handler)
        _handlers.append(handler)
        _commands.append(definition)
        if suffix == "sheetExport" and _drawing_panel:
            _drawing_panel.controls.addCommand(definition).isPromoted = True
        else:
            _panel.controls.addCommand(definition)


def stop(context):
    for definition in _commands:
        control = _panel.controls.itemById(definition.id)
        if control:
            control.deleteMe()
        definition.deleteMe()
    if _drawing_panel and _drawing_panel.isValid:
        _drawing_panel.deleteMe()
    _commands.clear()
    _handlers.clear()
