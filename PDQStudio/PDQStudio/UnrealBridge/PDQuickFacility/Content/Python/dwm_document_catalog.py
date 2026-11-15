"""Read the desktop project catalogs and format links for the active editor target."""

import html
import json
import os
from pathlib import Path
import sqlite3
import tempfile
import webbrowser


def export_target(target):
    folder = Path(os.environ["LOCALAPPDATA"]) / "DWM" / "DocumentTargets"
    folder.mkdir(parents=True, exist_ok=True)
    with tempfile.NamedTemporaryFile(mode="w", encoding="utf-8", dir=folder,
                                     suffix=".dwm-target.json", delete=False) as stream:
        json.dump(target, stream, ensure_ascii=False)
        return stream.name


def databases():
    custom = os.environ.get("DWM_DOCUMENT_DATABASES")
    if custom:
        return [Path(path) for path in custom.split(os.pathsep) if path]
    root = Path(os.environ["APPDATA"])
    return [root / "RocketSim" / "RocketSim.db", root / "PD Quick" / "PDQuick.db"]


def linked_documents(target):
    for path in databases():
        if not path.is_file():
            continue
        connection = sqlite3.connect(path.resolve().as_uri() + "?mode=ro", uri=True)
        try:
            if not connection.execute("SELECT 1 FROM sqlite_master WHERE name = 'ProjectNativeDocumentLinks'").fetchone():
                continue
            yield from connection.execute("""
                SELECT d.FilePath, a.SectionAnchor, a.RequirementId, a.Revision, d.ProjectId
                FROM ProjectNativeDocumentTargets t
                JOIN ProjectNativeDocumentLinks l ON l.TargetId = t.Id
                JOIN ProjectDocumentIdentities d ON d.Id = l.DocumentId AND d.ProjectId = t.ProjectId
                JOIN ProjectDocumentArtifacts a ON a.Id = l.ArtifactId AND a.ProjectId = d.ProjectId
                WHERE t.Kind = ? AND t.ExternalScope = ? AND t.NativeId = ?
                    AND (? = '' OR a.Revision = '' OR a.Revision = ?)
                    AND EXISTS (SELECT 1 FROM ProjectDocuments p
                                WHERE p.ProjectId = d.ProjectId AND p.FilePath = d.FilePath)
                ORDER BY d.FilePath, a.SectionAnchor
                """, (target["kind"], target["scope"], target["nativeId"],
                      target.get("filterRevision", ""), target.get("filterRevision", "")))
        finally:
            connection.close()


def show_documents(target):
    items = []
    for path, section, requirement, revision, project in dict.fromkeys(linked_documents(target)):
        file = Path(path)
        label = html.escape(file.name)
        if file.is_absolute() and file.is_file():
            label = '<a href="{}">{}</a>'.format(html.escape(file.as_uri(), quote=True), label)
        else:
            label += " (missing)"
        detail = " · ".join(value for value in (section, requirement, revision) if value)
        items.append("<li>{} <small>{}</small></li>".format(label, html.escape(detail)))
    with tempfile.NamedTemporaryFile(mode="w", encoding="utf-8", suffix=".html", delete=False) as page:
        page.write('<!doctype html><meta charset="utf-8"><title>Linked Documents</title>'
                   '<h1>Linked Documents</h1><p>{}</p>{}'.format(
                       html.escape(target["name"]),
                       "<ul>" + "".join(items) + "</ul>" if items else "<p>No linked documents for this target.</p>"))
    webbrowser.open(Path(page.name).as_uri())
