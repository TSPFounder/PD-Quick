from contextlib import closing
import json
from pathlib import Path
import sqlite3
import tempfile
import unittest
from import_oosem import run

CATALOG = Path(__file__).with_name('catalog.json')


class ImportTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)
        self.db = self.root / 'test.db'
        with closing(sqlite3.connect(self.db)) as db, db:
            db.execute('CREATE TABLE Existing(Value TEXT)')
            db.execute("INSERT INTO Existing VALUES ('preserve')")

    def tearDown(self):
        self.temp.cleanup()

    def test_round_trip_and_repeat_preserve_values(self):
        result = run(self.db, CATALOG)
        self.assertEqual((47,53,147), (result['Templates'],result['Diagrams'],result['JsonFiles']))
        with closing(sqlite3.connect(self.db)) as db, db:
            db.execute("UPDATE OOSEMPlaceholderValues SET SoI='Test system' WHERE Step='Set-up Model' AND Name='Set-up Model'")
        run(self.db, CATALOG)
        self.assertTrue(run(self.db, CATALOG, True)['Verified'])
        with closing(sqlite3.connect(self.db)) as db, db:
            self.assertEqual(53,db.execute('SELECT count(*) FROM OOSEMDiagrams').fetchone()[0])
            self.assertEqual(4,db.execute("SELECT count(*) FROM OOSEMDiagrams WHERE Step='' AND Name=''").fetchone()[0])
            self.assertEqual('Test system',db.execute("SELECT SoI FROM OOSEMPlaceholderValues WHERE Step='Set-up Model' AND Name='Set-up Model'").fetchone()[0])
            self.assertEqual('preserve',db.execute('SELECT Value FROM Existing').fetchone()[0])

    def test_conflicting_catalog_is_not_overwritten(self):
        run(self.db, CATALOG)
        changed = json.loads(CATALOG.read_text())
        changed['Diagrams'][0]['Notes']='Changed source'
        path=self.root/'changed.json'
        path.write_text(json.dumps(changed))
        with self.assertRaises(ValueError):
            run(self.db,path)
        run(self.db,CATALOG,True)

    def test_file_failure_rolls_back_new_tables_and_files(self):
        root=self.root/'OOSEM'
        root.mkdir()
        (root/'Templates').write_text('blocked directory')
        with self.assertRaises(OSError):
            run(self.db,CATALOG)
        with closing(sqlite3.connect(self.db)) as db, db:
            self.assertEqual([],db.execute("SELECT name FROM sqlite_master WHERE name LIKE 'OOSEM%'").fetchall())
        self.assertEqual([],list(root.rglob('*.json')))
        self.assertEqual('blocked directory',(root/'Templates').read_text())


if __name__ == '__main__':
    unittest.main()
