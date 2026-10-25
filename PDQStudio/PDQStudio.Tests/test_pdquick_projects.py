import json
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch
import sys
sys.path.insert(0, str(Path(__file__).parent))
sys.path.insert(0, str(Path(__file__).parent.parent / 'PDQStudio' / 'UnrealBridge' / 'PDQuickFacility' / 'Content' / 'Python'))
import pdquick_projects as projects


class ProjectTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)
        self.bridge = self.root / 'Bridge'
        self.bridge.mkdir()
        (self.bridge / 'PDQuickFacility.uplugin').write_text('{}')
        self.pack_a = self.pack('Aircraft', 'Wing/SM_Wing.uasset', b'wing')
        self.pack_b = self.pack('Factory', 'Machines/SM_Laser.uasset', b'laser')

    def tearDown(self):
        self.temp.cleanup()

    def pack(self, name, asset, data):
        content = self.root / 'Packs' / name / 'Content'
        path = content / asset
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)
        return content

    def request(self, packs=None):
        return dict(ProjectName='UAV', ProjectId='project', SimulationId='simulation',
                    Destination=str(self.root / 'NewUAV'),
                    AssetPackPaths=[str(p) for p in (packs if packs is not None else [self.pack_a,self.pack_b])])

    def test_discover_and_create_preserves_game_paths_and_records_selection(self):
        available=projects.discover([self.root/'Packs'])['AssetPacks']
        self.assertEqual(['Aircraft','Factory'],[p['Name'] for p in available])
        result=projects.create(self.request(),self.bridge)
        target=Path(result['UnrealProjectPath'])
        self.assertEqual('5.8',json.loads(target.read_text())['EngineAssociation'])
        self.assertEqual(b'wing',(target.parent/'Content/Wing/SM_Wing.uasset').read_bytes())
        self.assertEqual(b'laser',(target.parent/'Content/Machines/SM_Laser.uasset').read_bytes())
        self.assertTrue((target.parent/'Plugins/PDQuickFacility/PDQuickFacility.uplugin').is_file())
        self.assertEqual(2,len(json.loads((target.parent/'PDQuickSimulation.json').read_text())['AssetPacks']))
        self.assertEqual(b'wing',(self.pack_a/'Wing/SM_Wing.uasset').read_bytes())

    def test_conflicting_assets_leave_no_partial_project(self):
        self.pack('Factory','Wing/SM_Wing.uasset',b'different wing')
        with self.assertRaisesRegex(ValueError,'conflicting'):
            projects.create(self.request(),self.bridge)
        self.assertFalse((self.root/'NewUAV').exists())
        self.assertFalse(list(self.root.glob('.pdquick-project-*')))

    def test_identical_dependencies_merge(self):
        self.pack('Factory','Wing/SM_Wing.uasset',b'wing')
        self.assertTrue(projects.create(self.request(),self.bridge)['Ok'])

    def test_existing_destination_never_changes(self):
        target=self.root/'NewUAV';target.mkdir();(target/'keep.txt').write_text('keep')
        with self.assertRaisesRegex(ValueError,'already exists'):
            projects.create(self.request(),self.bridge)
        self.assertEqual('keep',(target/'keep.txt').read_text())

    def test_copy_failure_cleans_staging(self):
        with patch.object(projects.shutil,'copy2',side_effect=OSError('disk full')):
            with self.assertRaisesRegex(OSError,'disk full'):
                projects.create(self.request(),self.bridge)
        self.assertFalse((self.root/'NewUAV').exists())
        self.assertFalse(list(self.root.glob('.pdquick-project-*')))

    def test_invalid_name_missing_pack_plugins_and_overlapping_destination(self):
        req=self.request();req['ProjectName']='../bad'
        with self.assertRaises(ValueError):projects.create(req,self.bridge)
        req=self.request();req['Destination']=str(self.pack_a/'NewUAV')
        with self.assertRaisesRegex(ValueError,'outside'):projects.create(req,self.bridge)
        (self.pack_a.parent/'Plugins').mkdir()
        with self.assertRaisesRegex(ValueError,'plugins'):projects.create(self.request(),self.bridge)

    def test_wrong_engine_and_unknown_operation(self):
        class FakeSystem:
            @staticmethod
            def get_engine_version():return '5.7.0'
        with patch.dict(sys.modules,{'unreal':type('UE',(),{'SystemLibrary':FakeSystem})}):
            with self.assertRaisesRegex(ValueError,'5.8'):projects.execute(dict(Operation='project_create'))


if __name__=='__main__':unittest.main()
