"""Fixed MCP operations for creating a new UE 5.8 content-only project.

Downloaded content packs are folders containing Content, or Content folders.
Copying the complete Content tree preserves /Game references and dependencies.
No existing project or asset is overwritten.
"""
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import tempfile


def linked(path):
    # UE's bundled Python may predate Path.is_junction (Python 3.12).
    return path.is_symlink() or bool(getattr(path.lstat(), 'st_file_attributes', 0) & 0x400)


def digest(path):
    value = hashlib.sha256()
    with path.open('rb') as handle:
        for chunk in iter(lambda: handle.read(1024 * 1024), b''):
            value.update(chunk)
    return value.digest()


def walk_error(error):
    raise error


def content_root(source):
    source = Path(source).resolve(strict=True)
    if source.is_file() and source.suffix.lower() == '.uproject':
        source = source.parent
    if (source / 'Content').is_dir():
        return source / 'Content'
    if source.is_dir() and source.name.lower() == 'content':
        return source
    raise ValueError('Choose a downloaded pack/project containing Content: ' + str(source))


def discover(roots):
    packs = {}
    warnings = []
    for root in roots:
        root = Path(root)
        if not root.is_dir():
            continue
        try:
            # Bounded search: do not traverse the contents of every asset pack.
            for current, dirs, files in os.walk(root, followlinks=False, onerror=walk_error):
                current = Path(current)
                depth = len(current.relative_to(root).parts)
                dirs[:] = [d for d in dirs if d not in ('Saved', 'Intermediate', 'DerivedDataCache', '.git')
                           and not linked(current / d)]
                if current.name.lower() == 'content' or 'Content' in dirs:
                    content = content_root(current)
                    key = os.path.normcase(str(content))
                    packs[key] = dict(Name=content.parent.name, Path=str(content), Kind='Downloaded content')
                    dirs[:] = []
                elif depth >= 3:
                    dirs[:] = []
        except OSError as error:
            warnings.append(str(error))
    return dict(Ok=True, AssetPacks=sorted(packs.values(), key=lambda p: (p['Name'].lower(), p['Path'])), Warnings=warnings)


def create(request, bridge_source):
    name = request['ProjectName']
    if not re.fullmatch(r'[A-Za-z][A-Za-z0-9_]{0,63}', name):
        raise ValueError('UE project name must start with a letter and contain only letters, numbers and underscores (64 maximum).')
    if name.upper() in {'CON', 'PRN', 'AUX', 'NUL', *('COM%d' % i for i in range(1, 10)), *('LPT%d' % i for i in range(1, 10))}:
        raise ValueError('Choose a project name that is not a Windows device name.')
    raw = Path(request['Destination'])
    if not raw.is_absolute():
        raise ValueError('Choose an absolute destination folder.')
    destination = raw.resolve()
    if destination.exists():
        raise ValueError('Destination already exists. Choose a new project folder; existing projects are never overwritten.')
    sources = [content_root(p) for p in request.get('AssetPackPaths', [])]
    if len({os.path.normcase(str(p)) for p in sources}) != len(sources):
        raise ValueError('An asset pack was selected twice.')
    for source in sources:
        if source == destination or destination in source.parents or source in destination.parents:
            raise ValueError('The new project must be outside the asset-pack source folders.')
    # Plugins need their own configuration/binaries; never claim a content-only copy supports them.
    for source in sources:
        if (source.parent / 'Plugins').is_dir():
            raise ValueError('This source has project plugins. Use a content-only pack or migrate it in Unreal: ' + str(source.parent))
    destination.parent.mkdir(parents=True, exist_ok=True)
    staging = Path(tempfile.mkdtemp(prefix='.pdquick-project-', dir=str(destination.parent)))
    try:
        content = staging / 'Content'
        content.mkdir()
        selected = []
        for source in sources:
            for current, dirs, files in os.walk(source, followlinks=False, onerror=walk_error):
                current = Path(current)
                if any(linked(current / d) for d in dirs):
                    raise ValueError('Asset packs cannot contain directory links: ' + str(current))
                for filename in files:
                    src = current / filename
                    if linked(src):
                        raise ValueError('Asset packs cannot contain file links: ' + str(src))
                    target = content / src.relative_to(source)
                    if target.exists():
                        # Identical dependencies may be shared by multiple packs.
                        if src.stat().st_size != target.stat().st_size or digest(src) != digest(target):
                            raise ValueError('Asset packs contain conflicting files: ' + str(src.relative_to(source)))
                    else:
                        target.parent.mkdir(parents=True, exist_ok=True)
                        shutil.copy2(src, target)
            selected.append(dict(Name=source.parent.name, Path=str(source)))
        descriptor = dict(FileVersion=3, EngineAssociation='5.8', Category='Simulation',
                          Description=request.get('Description', ''),
                          Plugins=[dict(Name='PDQuickFacility', Enabled=True)])
        (staging / (name + '.uproject')).write_text(json.dumps(descriptor, indent=2), encoding='utf-8')
        config = staging / 'Config'
        config.mkdir()
        (config / 'DefaultEngine.ini').write_text('[/Script/EngineSettings.GameMapsSettings]\nEditorStartupMap=/Engine/Maps/Templates/Template_Default\n', encoding='utf-8')
        shutil.copytree(bridge_source, staging / 'Plugins' / 'PDQuickFacility',
                        ignore=shutil.ignore_patterns('__pycache__', '*.pyc'))
        (staging / 'PDQuickSimulation.json').write_text(json.dumps(dict(
            ProjectId=request['ProjectId'], SimulationId=request['SimulationId'],
            EngineVersion='5.8', AssetPacks=selected), indent=2), encoding='utf-8')
        # On Windows rename fails if another caller created the destination in the meantime.
        staging.rename(destination)
        return dict(Ok=True, UnrealProjectPath=str(destination / (name + '.uproject')),
                    EngineVersion='5.8', AssetPacks=selected)
    finally:
        if staging.exists():
            shutil.rmtree(staging)


def execute(request):
    import unreal
    version = unreal.SystemLibrary.get_engine_version()
    if not version.startswith('5.8.'):
        raise ValueError('Connect to Unreal Engine 5.8. Current engine: ' + version)
    if request['Operation'] == 'project_asset_packs':
        roots = list(request.get('SearchRoots', []))
        roots += [str(Path.home() / 'Documents' / 'Unreal Projects'),
                  r'C:\ProgramData\Epic\EpicGamesLauncher\VaultCache',
                  r'C:\Program Files\Epic Games\Launcher\VaultCache']
        return discover(roots)
    if request['Operation'] == 'project_create':
        return create(request, Path(__file__).resolve().parents[2])
    raise ValueError('Unsupported project operation.')
