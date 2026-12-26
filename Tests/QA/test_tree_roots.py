"""Synthetic terrain and projected test points. No Unity, scene or player."""
import struct
import tempfile
import unittest
from pathlib import Path

import tree_roots as roots


class TestRoots(unittest.TestCase):
    @staticmethod
    def survey():
        raw=bytearray(struct.pack('<5i',-1125,-900,451,569,5)+bytes(451*569*4))
        struct.pack_into('<f',raw,20+452*4,12)
        return raw

    def test_triangle_instead_of_bilinear_and_last_edge(self):
        sample=roots.terrain(self.survey())
        self.assertEqual(sample(-1122.5,-897.5),(False,6))
        self.assertEqual(sample(1124.99,1939.99),(False,0))
        for x,z in ((1125,-890),(1125.12,0),(0,1940),(-1125.01,0),(100,-901)):
            self.assertEqual(sample(x,z),(True,0))

    def test_bad_survey(self):
        for bad in (self.survey()[:-1],self.survey()+b'x'):
            with self.assertRaises(ValueError):roots.terrain(bad)
        bad=self.survey()
        struct.pack_into('<f',bad,20,float('nan'))
        with self.assertRaises(ValueError):roots.terrain(bad)

    def test_dedup_projection_and_report_overrun(self):
        parent=roots.ROOT/'QA'
        if parent.resolve()!=parent:raise ValueError('Unsafe QA directory')
        parent.mkdir(parents=True,exist_ok=True)
        with tempfile.TemporaryDirectory(dir=parent) as tmp:
            path=Path(tmp)/'0.1.35'/'synthetic'
            path.mkdir(parents=True)
            (path/'surface.bin').write_bytes(self.survey())
            events='type\tvalue\nbuild\t0.1.35 / synthetic\nheightfield\t451x569 pitch=5 x=-1125 z=-900\n'
            for i in range(2):
                name=f'r01-00{i}-000003.png'
                events+=f'shot\t{name} 5.0\n'
                (path/name).write_bytes(b'no image data used')
                (path/(name+'.trees.csv')).write_text(','.join(roots.HEADER)+'\n'
                    f'Glade 390 0,1126,500,-780,21,20,{42-i},60,25,10\n'
                    'Glade 390 0,20,-0.5,30,21,20,30,60,25,10\n'
                    'Foothill groves,1223,220,30,21,20,18,60,25,10\n')
            (path/'events.tsv').write_text(events)
            result=roots.audit(path)
            self.assertEqual(result['affected'],{'beyond_grid':1})
            self.assertEqual(result['unique_sampled'],2)
            self.assertEqual(result['largest'][0]['screen_px'],[20,41])
            self.assertEqual(result['status'],'fail')
            (path/'events.tsv').write_text(events.split('shot\t')[0])
            with self.assertRaises(ValueError):roots.audit(path)
