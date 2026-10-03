"""Import the reviewed MIL-STD-881C catalog into an existing app database.

Uses only the Python standard library. Existing records are never overwritten.
Each run is idempotent; --verify performs read-only validation.
"""
import argparse
import datetime
import json
import pathlib
import sqlite3
import uuid

OWNER = 'standard:MIL-STD-881C'
NS = uuid.UUID('c7596672-ac7b-414b-8606-37c4a633c9cf')
EXPECTED = [78,47,116,109,46,406,60,90,97,83,59,82]

def identity(key):
    return str(uuid.uuid5(NS, key))

def encode(obj):
    return json.dumps(obj, ensure_ascii=False, indent=2) + '\n'

def records(database, catalog):
    assert [a['Appendix'] for a in catalog['Appendices']] == list('ABCDEFGHIJKL')
    assert [len(a['Elements']) for a in catalog['Appendices']] == EXPECTED
    structures, elements, files = [], [], {}
    for appendix in catalog['Appendices']:
        letter = appendix['Appendix']
        wid = identity(letter)
        name = 'MIL-STD-881C Appendix ' + letter + ' — ' + appendix['Name'].title()
        path = database.parent / 'WBS' / (wid + '.json')
        codes = {e['Code'] for e in appendix['Elements']}
        assert len(codes) == len(appendix['Elements'])
        snapshot = []
        for position, element in enumerate(appendix['Elements']):
            code, parent = element['Code'], element['ParentCode']
            assert not parent or parent in codes
            eid = identity(letter + ':' + code)
            epath = database.parent / 'WBS' / 'Elements' / (eid + '.json')
            row = dict(Id=eid, WbsId=wid, Name=element['Name'], Description=element['Description'],
                       Code=code, ElementType=11, JsonPath=str(epath),
                       ParentId=identity(letter + ':' + parent) if parent else None,
                       ParentCode=parent, SourceStandard=catalog['Standard'], SourceAppendix=letter,
                       SourceCode=code, SourcePage=element['SourcePage'],
                       SourcePrintedPage=element['SourcePrintedPage'], SourceOrder=position)
            elements.append(row)
            snapshot.append(row)
            files[epath] = encode(row)
        data = dict(Name=name, Version='881C', Path=str(path), ControlAccountLevel=0,
                    Elements=[], WbsElements=snapshot, SourceStandard=catalog['Standard'],
                    SourceAppendix=letter, SourceFile=catalog['Source'], SourceSHA256=catalog['SHA256'],
                    IsReference=True)
        text = encode(data)
        structures.append(dict(Id=wid, ProjectId=OWNER, Name=name, Version='881C', JsonPath=str(path),
                               DataJson=text, SourceStandard=catalog['Standard'], SourceAppendix=letter,
                               SourceSHA256=catalog['SHA256']))
        files[path] = text
    return structures, elements, files

def schema(db):
    db.execute('''CREATE TABLE IF NOT EXISTS WBS (
        Id TEXT PRIMARY KEY, ProjectId TEXT NOT NULL, Name TEXT NOT NULL,
        Version TEXT NOT NULL, JsonPath TEXT NOT NULL UNIQUE,
        DataJson TEXT NOT NULL, CreatedUtc TEXT NOT NULL)''')
    db.execute('CREATE INDEX IF NOT EXISTS IX_WBS_ProjectId ON WBS(ProjectId)')
    db.execute('''CREATE TABLE IF NOT EXISTS WBS_Element (
        Id TEXT PRIMARY KEY, WbsId TEXT NOT NULL REFERENCES WBS(Id),
        Name TEXT NOT NULL, Description TEXT NOT NULL, Code TEXT NOT NULL,
        ElementType INTEGER NOT NULL, JsonPath TEXT NOT NULL UNIQUE, UNIQUE(WbsId,Code))''')
    extras = {
        'WBS': dict(SourceStandard='TEXT', SourceAppendix='TEXT', SourceSHA256='TEXT'),
        'WBS_Element': dict(ParentId='TEXT', ParentCode='TEXT', SourceStandard='TEXT',
                            SourceAppendix='TEXT', SourceCode='TEXT', SourcePage='INTEGER',
                            SourcePrintedPage='INTEGER', SourceOrder='INTEGER')}
    for table, columns in extras.items():
        existing = {r[1] for r in db.execute('PRAGMA table_info('+table+')')}
        for name, kind in columns.items():
            if name not in existing:
                db.execute(f'ALTER TABLE {table} ADD COLUMN {name} {kind}')
    db.execute('CREATE INDEX IF NOT EXISTS IX_WBS_Element_ParentId ON WBS_Element(ParentId)')

def check_row(db, table, row):
    existing = db.execute('SELECT * FROM '+table+' WHERE Id=?', (row['Id'],)).fetchone()
    if existing is None:
        return False
    for key, value in row.items():
        if key not in existing.keys() or existing[key] != value:
            raise ValueError(f'Existing {table} record differs: {row["Id"]}, {key}; nothing overwritten.')
    return True

def verify(db, structures, elements, files):
    for table, rows in [('WBS',structures),('WBS_Element',elements)]:
        for row in rows:
            assert check_row(db, table, row), (table, row['Id'])
    for path, text in files.items():
        assert path.read_text(encoding='utf-8') == text, path
    assert db.execute('SELECT count(*) FROM WBS WHERE ProjectId=?',(OWNER,)).fetchone()[0] == 12
    assert db.execute('''SELECT count(*) FROM WBS_Element e JOIN WBS w ON w.Id=e.WbsId
                        WHERE w.ProjectId=?''',(OWNER,)).fetchone()[0] == 1273
    assert db.execute('PRAGMA integrity_check').fetchone()[0] == 'ok'
    assert not db.execute('''SELECT e.Id FROM WBS_Element e LEFT JOIN WBS_Element p ON p.Id=e.ParentId
                            WHERE e.SourceStandard='MIL-STD-881C' AND e.ParentId IS NOT NULL
                            AND (p.Id IS NULL OR p.WbsId<>e.WbsId)''').fetchall()

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('database', type=pathlib.Path)
    parser.add_argument('--catalog', type=pathlib.Path, default=pathlib.Path(__file__).with_name('mil881c-wbs-catalog.json'))
    parser.add_argument('--verify', action='store_true')
    args = parser.parse_args()
    database = args.database.resolve(strict=True)
    catalog = json.loads(args.catalog.read_text(encoding='utf-8'))
    structures, elements, files = records(database, catalog)
    with sqlite3.connect(database.as_uri() + ('?mode=ro' if args.verify else '?mode=rw'), uri=True, timeout=30) as db:
        db.row_factory = sqlite3.Row
        if args.verify:
            verify(db, structures, elements, files)
            print(f'Verified {database}: 12 WBS, 1273 elements/groups, 1285 JSON files.')
            return
        db.execute('PRAGMA foreign_keys=ON')
        stamp = datetime.datetime.now(datetime.timezone.utc).strftime('%Y%m%dT%H%M%S%fZ')
        backup = database.with_name(database.name + '.before-mil881c-' + stamp + '.bak')
        with sqlite3.connect(backup) as target:
            db.backup(target)
        created = []
        try:
            db.execute('BEGIN IMMEDIATE')
            schema(db)
            inserted = 0
            for table, rows in [('WBS',structures),('WBS_Element',elements)]:
                for row in rows:
                    if check_row(db, table, row):
                        continue
                    values = dict(row)
                    if table == 'WBS':
                        values['CreatedUtc'] = datetime.datetime.now(datetime.timezone.utc).isoformat()
                    db.execute(f'INSERT INTO {table} ({",".join(values)}) VALUES ({",".join("?" for _ in values)})',tuple(values.values()))
                    inserted += 1
            for path, text in files.items():
                if path.exists():
                    assert path.read_text(encoding='utf-8') == text, f'Existing JSON differs: {path}'
                    continue
                path.parent.mkdir(parents=True, exist_ok=True)
                with path.open('x', encoding='utf-8', newline='\n') as output:
                    created.append(path)
                    output.write(text)
            verify(db, structures, elements, files)
            db.commit()
        except BaseException:
            db.rollback()
            for path in reversed(created):
                path.unlink(missing_ok=True)
            raise
        print(f'Imported {database}: {inserted} new rows; verified 12 WBS and 1273 elements/groups. Backup: {backup}')

if __name__ == '__main__':
    main()
