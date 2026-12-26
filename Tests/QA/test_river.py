"""Measured terrain and fork cases. Synthetic data only, no game launches."""
import math
from pathlib import Path
import struct
import tempfile
import unittest

import air_tracks as tracks
from air_events import check_events
from river_gates import RIDGE,VALLEY
from river_mesh import RiverMesh,corridor
from sports import STORE


def section(kind,vertices,indices=(0,1,2)):
    return (struct.pack('<3i',kind,len(vertices),len(indices))
            +b''.join(struct.pack('<3f',*v) for v in vertices)
            +struct.pack('<'+'i'*len(indices),*indices))


class RiverTests(unittest.TestCase):
    def setUp(self):
        top=STORE/'QA'
        if top.resolve()!=top:
            raise RuntimeError('Unsafe scratch path')
        top.mkdir(exist_ok=True,parents=True)
        tmp=tempfile.TemporaryDirectory(dir=top)
        self.addCleanup(tmp.cleanup)
        self.path=Path(tmp.name)/'test.bin'
        self.cells=corridor([(-1,3,0),(25,5,25)])
        self.land=section(1,((-10,-10,-10),(-10,30,30),(30,70,-10)))
        self.mid=section(2,((0,20,0),(0,20,30),(30,20,0)))
        self.far=section(3,((-10,28,-10),(-10,28,0),(0,28,-10)))

    def load(self,data):
        self.path.write_bytes(data)
        return RiverMesh(self.path,self.cells)

    def test_capped_terrain_and_missing_support(self):
        # Terrain is y = 20 + 2x + z. Water must not silently fill gaps in the terrain.
        g=self.load(b'ZHY1'+self.land+self.mid+self.far)
        self.assertAlmostEqual(g.floor((4,8,2)),30)
        self.assertAlmostEqual(g.floor((-9,8,-9)),28)
        self.assertAlmostEqual(g.floor((-8,8,1)),5)
        self.assertAlmostEqual(g.floor((10,8,10)),50)
        self.assertIsNone(g.floor((10,8,10.1)))
        self.assertEqual(g.holes,1)
        self.assertEqual(g.queries,5)

    def test_repeated_water_and_reverse_winding(self):
        surface=section(2,((0,42,0),(0,42,30),(30,42,0)),(2,1,0))
        g=self.load(b'ZHY1'+self.land+self.mid+self.far+surface)
        self.assertAlmostEqual(g.floor((2,5,2)),42)
        self.assertEqual(g.sources[2],1)
        self.assertEqual(g.kinds[2],2)

    def test_rock_caps_and_upstream_trees(self):
        cap=section(4,((0,42,0),(0,42,30),(30,42,0)))
        underside=section(4,((0,80,0),(0,80,30),(30,80,0)),(0,2,1))
        g=self.load(b'ZHY1'+self.land+self.mid+self.far+cap+underside)
        self.assertAlmostEqual(g.floor((3,50,3)),42)
        self.assertEqual(g.sources[4],1)
        class TreeMap:
            def top(self,x,z):return 47
        g.obstacles=TreeMap()
        self.assertAlmostEqual(g.floor((3,50,3)),47)
        self.assertEqual(g.sources[5],1)

    def test_rejects_untrusted_or_truncated_index_sets(self):
        test=((-1,0,0),(0,0,-1),(1,0,0))
        good=b'ZHY1'+self.land+self.mid+self.far
        for payload in (b'zzzz'+good[4:],good[:-3],good+b'junk',good+section(2,test,(0,1,3)),
                        good+section(2,test,(-1,1,2)),good+section(2,test,(0,1)),
                        good+section(2,((1,math.nan,0),*test[1:])),b'ZHY1'+self.land+self.mid):
            with self.assertRaises(ValueError):self.load(payload)

    def test_all_forty_four_targets_both_choices(self):
        for route,high in ((VALLEY,False),(RIDGE,True)):
            self.assertEqual(len(route),44)
            for i,g in enumerate(route):
                x,y,z=g.center
                nx,nz=g.normal
                a=(x-.2*nx,y,z-.2*nz)
                b=(x+.2*nx,y,z+.2*nz)
                new,events=tracks.passages(a,b,3,i,0,True,high and i>=20)
                self.assertEqual(new,i+1)
                self.assertTrue(events[0]['credit'] and events[0]['core'])
                self.assertEqual(events[0]['gate'],g.name)
                self.assertEqual(tracks.passages(b,a,3,i,0,True,high and i>=20)[0],i)

    def test_no_lane_switch_mid_fork_or_skip_on_rescue(self):
        for selected in (True,False):
            for i in (20,21):
                x,y,z=(VALLEY if selected else RIDGE)[i].center
                new,events=tracks.passages((x+.2,y,z),(x-.2,y,z),3,i,45,True,selected)
                self.assertEqual(new,i)
                self.assertFalse(events[0]['inside'])
                x0,y0,z0=(RIDGE if selected else VALLEY)[i-1].center
                self.assertEqual(tracks.rescue_origin(3,i,[],True,selected),(x0,y0+9,z0))
        self.assertEqual(tracks.rescue_origin(3,8,[],True,False),(-18,268,1620))
        self.assertEqual(tracks.rescue_origin(3,8,[]),(-18,270,1620))
        self.assertEqual(tracks.rescue_origin(3,3,[]),(19,60,207))
        self.assertEqual(tracks.rescue_origin(3,3,[],falls=True),(19,52,207))

    def test_branch_event_charge_and_split_validation(self):
        # One gate per second. The first river mouth is deliberately outside
        # the 18 m core while still safely inside the wide ridge aperture.
        events=[]
        crossings=[]
        for k,g in enumerate(RIDGE):
            x,y,z=g.center
            if k==19:z+=20
            nx,nz=g.normal
            n=k+1
            new,hits=tracks.passages((x-.1*nx,y,z-.1*nz),(x+.1*nx,y,z+.1*nz),
                                     3,k,n*120-1,True,k>=20)
            self.assertEqual(new,n)
            crossings+=hits
            core=n!=20
            events.append(('air-gate',f'n={n} tick={n*120} x={x} y={y} z={z} inside=True core={core}'))
            if n==2:events.append(('bridge','line=under altitude=23 clearance=20'))
            if n==20:events.append(('tributary','ridge'))
            missed=int(n>=20)
            fields=f'time={n} score={n+missed*1.5} gates={n} core={n-missed} misses={missed} bridge=under'
            if n in (8,23):events.append(('split',f'n={1 if n==8 else 2} tick={n*120} '+fields))
        events.append(('finish',fields+' reset=0 hits=0 exit=97.192'))
        def audit(rows):
            issues={}
            check_events(rows,3,crossings,[],{239:(20,0)},[],[],[],'timed',2,[0]*(44*120),50,
                         {'m':20,'tick':239},issues,set(),True)
            return set(issues)
        self.assertEqual(audit(events),set())
        for mark,a,b,issue in (('tributary','ridge','river','branch_choice_mismatch'),
                               ('split','tick=2760','tick=2759','split_wrong_gate_or_tick'),
                               ('finish','score=45.5','score=44','flight_clock_or_fee'),
                               ('air-gate','tick=2400','tick=2401','gate_event_geometry_or_timing')):
            with self.subTest(change=mark):
                self.assertIn(issue,audit([(k,v.replace(a,b) if k==mark else v) for k,v in events]))


if __name__=='__main__':
    unittest.main()
