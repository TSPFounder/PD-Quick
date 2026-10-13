import sqlite3,pathlib,json,sys
path=pathlib.Path(sys.argv[1]).resolve()
db=sqlite3.connect('file:'+str(path)+'?mode=ro',uri=True)
assert not db.execute('PRAGMA foreign_key_check').fetchall()
records=db.execute('SELECT ID,Name,OwnerSystemId,ObjectTable,ObjectKey,JsonPath,DataJson FROM SE_Component').fetchall()
def objects(data):
    if isinstance(data,dict):
        yield data
        for value in data.values():yield from objects(value)
    elif isinstance(data,list):
        for value in data:yield from objects(value)
def validate_refs(data):
    nodes=list(objects(data)); ids={str(n['$id']) for n in nodes if '$id' in n}
    assert all(str(n['$ref']) in ids for n in nodes if '$ref' in n),'Dangling JSON reference'
for cid,name,owner,table,key,filename,snapshot in records:
    assert cid==key and name
    saved=db.execute('SELECT ID,Name FROM ['+table+'] WHERE TemplateItemId=?',(key,)).fetchone()
    assert saved==(cid,name)
    assert owner and db.execute('SELECT count(*) FROM SE_System WHERE ID=?',(owner,)).fetchone()[0]==1
    data=json.load(open(filename)); validate_refs(data)
    assert data['ID']==cid and data['Name']==name
    refs={str(n['$id']):n for n in objects(data) if '$id' in n}
    own=data['MySystem']
    if '$ref' in own:own=refs[str(own['$ref'])]
    assert own['ID']==owner
    for field in ['Requirements','Interfaces','Parameters','Tests']:assert field in data
    validate_refs(json.loads(snapshot))
for folder in ['AircraftTemplates','Systems','FusionObjects']:
    for filename in (path.parent/folder).rglob('*.json'):
        data=json.load(open(filename));validate_refs(data)
        for node in objects(data):
            if all(k in node for k in ['MyMaterial','Holes','MyLoads','MyCAD_Model']):
                assert all(k in node for k in ['ID','Name','Version','Description','MySystem','Requirements','Interfaces','Parameters','Tests'])
print('Verified',len(records),'component identities, owners, typed rows, JSON fields and reference integrity:',path)
