"""Memory-only event and step samples for the local reference checker."""
import csv
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

import pace_trace as qa


class TestPaceTrace(unittest.TestCase):
    def setUp(self):
        root=qa.REPO/'Evidence/QA'
        if root.resolve()!=root:raise ValueError('Unsafe test area')
        root.mkdir(parents=True,exist_ok=True)
        td=tempfile.TemporaryDirectory(dir=root)
        self.addCleanup(td.cleanup)
        self.root=Path(td.name)
        self.tag='0.1.36/trial'
        self.folder=self.root/'Evidence'/self.tag
        self.folder.mkdir(parents=True)
        events=[[1,0,'build','0.1.36 / synthetic']]
        with (self.folder/'axes.csv').open('x') as file:
            w=csv.writer(file)
            w.writerow('run tick sport frame s_m resets source'.split())
            for n in (1,2):
                k=n*100
                events.extend([[n,k,'pace-marks',f'loaded={0 if n==1 else 3} demo=True'],
                    [n,k,'begin','sport=0 mode=timed source=pilot kind=auto profile=test rules=3 full=False'],
                    [n,k+5,'shot','example.png 25.0'],
                    [n,k+6,'local-rival','markers=3 finish=6 profile=volatile'],
                    [n,k+6,'finish','sport=0 time=0.050 score=0.050 penalty=0.00 reset=0 eligible=False previous=0 written=False']])
                for tick in range(6):w.writerow([n,tick,0,k+tick+1,(tick+1)*5,0,'pilot'])
        with (self.folder/'events.tsv').open('x') as f:
            w=csv.writer(f,delimiter='\t')
            w.writerow(['run','frame','type','value'])
            w.writerows(events)

    def score(self):
        traces=[];report=[]
        with patch.object(qa,'REPO',self.root):qa.prepare(self.tag,traces,report)
        return traces,report

    def test_correct_volatile_report(self):
        traces,report=self.score()
        self.assertEqual(len(traces),2)
        self.assertTrue(traces[0].startswith(self.tag+'#1 alone\n2 4 6\n'))
        self.assertTrue(traces[1].startswith(self.tag+'#2 compare\n2 4 6\n'))
        self.assertTrue(report[-1].endswith('expected_delta_ticks=0'))

    def test_rejects_stale_mixed_or_persistent_markers(self):
        path=self.folder/'events.tsv'
        original=path.read_text()
        for old,new in [('loaded=3','loaded=2'),('written=False','written=True'),
            ('markers=3','markers=2'),('profile=volatile','profile=real'),
            ('full=False','full=True'),('2\t200\tpace-marks','1\t200\tpace-marks')]:
            with self.subTest(old=old):
                path.write_text(original.replace(old,new,1))
                with self.assertRaises(ValueError):self.score()
