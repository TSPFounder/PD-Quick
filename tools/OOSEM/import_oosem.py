"""Import the OOSEM reference catalog into an existing PD Quick/RocketSim DB.

Standard library only. Templates are keyed by (Step, Name); diagram source
rows remain distinct. Existing definitions are checked, never overwritten.
"""
from contextlib import closing
import argparse
import datetime
import hashlib
import json
from pathlib import Path
import sqlite3
import uuid


FIELDS = ['Component', 'Enterprise Use Case', 'Functional Requirement',
          'Mission Requirement', 'MoE Name', 'Node Logical Architecture SubSystem', 'SoI']
SCHEMA = '''
CREATE TABLE IF NOT EXISTS OOSEMTemplates (
 Step TEXT NOT NULL, Name TEXT NOT NULL,
 PRIMARY KEY(Step, Name)
);
CREATE TABLE IF NOT EXISTS OOSEMDiagrams (
 Step TEXT NOT NULL, Name TEXT NOT NULL,
 SourceSheet TEXT NOT NULL, SourceRow INTEGER NOT NULL,
 OOSEMCategory TEXT, SourceStep TEXT, DiagramType TEXT NOT NULL,
 SourceName TEXT, DiagramName TEXT, Notes TEXT,
 SourceWorkbook TEXT NOT NULL, SourceSHA256 TEXT NOT NULL,
 PRIMARY KEY(Step, Name, SourceSheet, SourceRow),
 FOREIGN KEY(Step, Name) REFERENCES OOSEMTemplates(Step, Name)
);
CREATE TABLE IF NOT EXISTS OOSEMPlaceholderValues (
 Step TEXT NOT NULL, Name TEXT NOT NULL,
 "SoI" TEXT, "Enterprise Use Case" TEXT, "Functional Requirement" TEXT,
 "Mission Requirement" TEXT, "MoE Name" TEXT,
 "Node Logical Architecture SubSystem" TEXT, "Component" TEXT,
 PRIMARY KEY(Step, Name),
 FOREIGN KEY(Step, Name) REFERENCES OOSEMTemplates(Step, Name)
);
'''


def encode(value):
    return (json.dumps(value, indent=2, ensure_ascii=False) + '\n').encode('utf-8')


def groups(catalog):
    result = {}
    for row in catalog['Diagrams']:
        key = ((row['Step'] or '').strip(), (row['Name'] or '').strip())
        result.setdefault(key, []).append(row)
    return result


def diagram_values(catalog, key, row):
    return (*key, row['SourceSheet'], row['SourceRow'], row['OOSEMCategory'],
            row['Step'], row['DiagramType'], row['Name'], row['DiagramName'],
            row['Notes'], catalog['SourceWorkbook'], catalog['SourceSHA256'])


def exports(db, catalog, root):
    files = {}
    for key, rows in groups(catalog).items():
        token = hashlib.sha256(encode(list(key))).hexdigest()
        placeholder = db.execute('SELECT * FROM OOSEMPlaceholderValues WHERE Step=? AND Name=?', key).fetchone()
        if placeholder is None:
            raise ValueError(f'Missing placeholder record: {key}')
        diagrams = []
        for row in rows:
            actual = db.execute('SELECT * FROM OOSEMDiagrams WHERE Step=? AND Name=? AND SourceSheet=? AND SourceRow=?',
                                (*key, row['SourceSheet'], row['SourceRow'])).fetchone()
            if actual is None or tuple(actual) != diagram_values(catalog, key, row):
                raise ValueError(f'Existing diagram differs from source: {key}, row {row["SourceRow"]}')
            diagram = dict(actual)
            diagrams.append(diagram)
            files[root / 'Diagrams' / f'{token}-{row["SourceRow"]}.json'] = encode(diagram)
        template = {'Step': key[0], 'Name': key[1], 'PlaceholderValues':
                    {field: placeholder[field] for field in FIELDS}, 'Diagrams': diagrams}
        files[root / 'Templates' / f'{token}.json'] = encode(template)
        files[root / 'PlaceholderValues' / f'{token}.json'] = encode(dict(placeholder))
    return files


def run(database, catalog_path, verify=False):
    database = Path(database).resolve()
    if not database.is_file():
        raise ValueError(f'Existing application database not found: {database}')
    catalog = json.loads(Path(catalog_path).read_text(encoding='utf-8'))
    if sorted(catalog['PlaceholderFields']) != sorted(FIELDS):
        raise ValueError('Unexpected placeholder fields')
    # Read-only verification never creates a DB, table, or file.
    db = sqlite3.connect(database.as_uri() + ('?mode=ro' if verify else '?mode=rw'), uri=True)
    db.row_factory = sqlite3.Row
    db.execute('PRAGMA foreign_keys=ON')
    root = database.parent / 'OOSEM'
    changed = []
    temporary = []
    try:
        if not verify:
            backup = database.with_name(database.name + '.before-oosem-' +
                datetime.datetime.now().strftime('%Y%m%d-%H%M%S') + '-' + uuid.uuid4().hex[:8] + '.bak')
            with closing(sqlite3.connect(backup)) as target:
                db.backup(target)
            db.executescript('BEGIN IMMEDIATE;\n' + SCHEMA)
            for key, rows in groups(catalog).items():
                db.execute('INSERT OR IGNORE INTO OOSEMTemplates VALUES (?,?)', key)
                db.execute('INSERT OR IGNORE INTO OOSEMPlaceholderValues(Step,Name) VALUES (?,?)', key)
                for row in rows:
                    db.execute('INSERT OR IGNORE INTO OOSEMDiagrams VALUES (?,?,?,?,?,?,?,?,?,?,?,?)',
                               diagram_values(catalog, key, row))
        files = exports(db, catalog, root)
        for path, content in files.items():
            old = path.read_bytes() if path.exists() else None
            if old == content:
                continue
            if verify:
                raise ValueError(f'JSON is missing or differs from database: {path}')
            path.parent.mkdir(parents=True, exist_ok=True)
            temp = path.with_suffix('.' + uuid.uuid4().hex + '.tmp')
            temporary.append(temp)
            temp.write_bytes(content)
            temp.replace(path)
            changed.append((path, old))
        for table in ['OOSEMDiagrams', 'OOSEMPlaceholderValues']:
            if db.execute(f'PRAGMA foreign_key_check({table})').fetchall():
                raise ValueError(f'Invalid references in {table}')
        if not verify:
            db.commit()
        return {'Database': str(database), 'Templates': len(groups(catalog)),
                'Diagrams': len(catalog['Diagrams']), 'PlaceholderRecords': len(groups(catalog)),
                'JsonFiles': len(files), 'JsonDirectory': str(root), 'Verified': verify}
    except BaseException:
        db.rollback()
        for path, old in reversed(changed):
            if old is None:
                path.unlink()
            else:
                path.write_bytes(old)
        raise
    finally:
        db.close()
        for path in temporary:
            path.unlink(missing_ok=True)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--database', required=True)
    parser.add_argument('--catalog', default=str(Path(__file__).with_name('catalog.json')))
    parser.add_argument('--verify', action='store_true')
    args = parser.parse_args()
    print(json.dumps(run(args.database, args.catalog, args.verify), indent=2))
