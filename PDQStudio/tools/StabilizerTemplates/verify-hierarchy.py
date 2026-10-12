import json, sqlite3, sys, pathlib
db = sqlite3.connect('file:' + str(pathlib.Path(sys.argv[1]).resolve()) + '?mode=ro', uri=True)
def array(value):
    return value.get('$values', []) if isinstance(value, dict) else value
assert not db.execute('PRAGMA foreign_key_check').fetchall()
for sid, name in db.execute("SELECT ID,Name FROM SE_System WHERE Name IN ('Left Horizontal Stabilizer','Right Horizontal Stabilizer')"):
    subs = db.execute('SELECT t.SystemId FROM StabilizerSubsystemTemplate t JOIN StabilizerTemplateItem i ON i.ItemId=t.ItemId WHERE i.StabilizerId=?', (sid,)).fetchall()
    assert len(subs) == 9
    total = 0
    for child, in subs:
        assert db.execute('SELECT count(*) FROM SystemSubsystem WHERE ParentSystemId=? AND ChildSystemId=?',(sid, child)).fetchone()[0] == 1
        assert db.execute('SELECT SystemType FROM SE_System WHERE ID=?',(child,)).fetchone()[0] == 2
        components = db.execute('SELECT ComponentId,ObjectTable,JsonPath FROM StabilizerSubsystemComponent WHERE SubsystemId=?',(child,)).fetchall()
        assert len(components) in (12,18)
        total += len(components)
        groups = {}
        for cid, table, path in components:
            assert db.execute('SELECT count(*) FROM SystemSubsystem WHERE ParentSystemId=? AND ChildSystemId=?',(child,cid)).fetchone()[0] == 1
            assert db.execute('SELECT SystemType FROM SE_System WHERE ID=?',(cid,)).fetchone()[0] == 3
            assert db.execute(f'SELECT count(*) FROM [{table}] WHERE TemplateItemId=?',(cid,)).fetchone()[0] == 1
            data=json.load(open(path))
            part=data['MyCAD_Model']['Name']
            groups.setdefault(part[:-1],set()).add(part[-1])
        assert all(indices == {'1','2','3'} for indices in groups.values())
    assert total == 126
    # This test database uses its own JSON exports, not the source database paths.
    path=pathlib.Path(sys.argv[1]).resolve().parent/'AircraftTemplates'/'HorizontalStabilizer'/f'{sid}.json'
    model=json.load(open(path))
    for key in ('ElevatorSubsystems','TrimSubsystems','BalanceWeightSubsystems'):
        assert len(array(model[key])) == 3
    assert len(array(model['Spars'])) == 3
    print(name, ': nine subsystem links, 126 typed components, three-per-category and JSON lists verified')
