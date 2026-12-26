"""Ridge negative controls. Mutate in-memory copies only, never evidence."""
import unittest

import air_tracks as flight
import ridge_gates as ridge
from sports import STORE


class FiveGates(unittest.TestCase):
    def test_wrong_direction_and_too_early(self):
        for i,gate in enumerate(ridge.MARKS):
            x,y,z=gate.center
            u,w=gate.normal
            a=(x-u,y,z-w)
            b=(x+u,y,z+w)
            with self.subTest(gate=i+1):
                self.assertEqual(ridge.passage(a,b,i,40,True)[0],i+1)
                self.assertEqual(ridge.passage(b,a,i,40,True)[0],i)
                self.assertEqual(ridge.passage(a,b,i,40,False)[0],i+int(i<2))
                self.assertEqual(ridge.passage(gate.center,b,i,40,True)[0],i)

    def test_bank_choice_and_precision(self):
        def cross(x,y=254):
            return ridge.passage((x,y,172),(x,y,170),2,6,True)[1][0]
        for x,gate in ((-105,'west'),(115,'east')):
            self.assertEqual(cross(x)['gate'],gate)
            self.assertTrue(cross(x+32,222)['core'])
            self.assertTrue(cross(x-32,286)['core'])
            self.assertFalse(cross(x+32.001)['core'])
            self.assertTrue(cross(x+75,188)['credit'])
            self.assertTrue(cross(x-75,335)['credit'])
            self.assertFalse(cross(x+75.001)['credit'])
            self.assertFalse(cross(x,187.999)['credit'])
            self.assertFalse(cross(x,335.001)['credit'])
            self.assertEqual(ridge.rescue(3,[{}, {},cross(x)],None),(x,254,171))
        self.assertFalse(cross(5)['credit'])


class RidgeTrace(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        root=STORE/'0.1.103/east-ledge'
        if not (root/'fly.csv').exists():
            raise unittest.SkipTest('Optional closed 0.1.103 trace')
        cls.e=[(r['type'],r['value']) for r in flight.rows(root/'events.tsv','type value')]
        cls.f=list(flight.rows(root/'fly.csv',flight.FLIGHT))
        cls.axes=list(flight.rows(root/'axes.csv',flight.AXES))
        assert len(cls.f)==len(cls.axes)==11999

    def inspect(self,changes=(),events=None):
        f,a=self.f[:],self.axes[:]
        for channel,k,key,v in changes:
            table=f if channel=='flight' else a
            table[k]={**table[k],key:str(v)}
        return flight.inspect_run(1,zip(f,a),events or self.e,recovery_fee=2)

    def test_frozen_east(self):
        r=self.inspect()
        self.assertEqual(r['issues'],[])
        self.assertEqual((r['bank_route'],r['missed_core'],r['credited']),('east',0,5))
        self.assertEqual((r['canopy_steps'],r['full_canopy_steps']),([3706],[3938]))
        self.assertEqual(r['canopy_velocity_checks'],8060)
        self.assertLess(r['max_canopy_velocity_residual_mps'],.001)
        self.assertTrue(r['touchdowns'][0]['expected_success'])

    def test_physical_faults(self):
        # One error per copy. A failed release can prevent the very canopy
        # state whose corrupted speed we want to challenge independently.
        cases=[
            ('flight',2401,'next',0,'gate_order_direction_or_credit'),
            ('axes',3681,'sector',0,'wing_sector_disagrees'),
            ('axes',3706,'throttle',0,'canopy_release_or_hold_timing'),
            ('flight',4500,'vx',17,'canopy_velocity_mismatch'),
            ('flight',6204,'x',4,'unmarked_teleport_or_velocity_mismatch'),
            ('axes',9000,'applied',.55,'ridge_steering_disagrees'),
            ('flight',11998,'vx',8.7,'nonzero_after_ridge_contact'),
            ('flight',11998,'y',65.6,'ridge_contact_projection')]
        for *change,key in cases:
            with self.subTest(key=key):
                self.assertIn(key,self.inspect([change])['issues'])

    def test_false_summary(self):
        def corrupt(k,v):
            if k=='finish':
                return v.replace('bank=east','bank=west').replace('penalty=0.00','penalty=1.50')
            if k=='split':return v.replace('tick=8764','tick=8763')
            if k=='wing-open':return v.replace('tick=3939','tick=3938')
            if k=='wing-gate' and v.startswith('n=5 '):return v.replace('inside=True','inside=False')
            if k=='wing-touch':return ' '.join('speed=7' if j.startswith('speed=') else j for j in v.split())
            return v
        r=self.inspect(events=[(k,corrupt(k,v)) for k,v in self.e])
        for key in ('bank_route_mismatch','precision_penalty','split_wrong_gate_or_tick',
                    'wing-open_timing','gate_event_geometry_or_timing','approach_data_mismatch'):
            self.assertIn(key,r['issues'])


class ShoreCollision(unittest.TestCase):
    def test_water_proxy_is_not_the_mesh(self):
        root=STORE/'0.1.103/arch'
        if not (root/'shore.bin').exists():
            self.skipTest('Optional frozen shore mesh')
        grid=flight.Grid(root/'surface.bin')
        grid.obstacles=flight.Grid(root/'obstacles.bin',True)
        row=next(r for r in flight.rows(root/'fly.csv',flight.FLIGHT) if r['tick']=='2217')
        p=tuple(float(row[k]) for k in 'xyz')
        v=tuple(float(row['v'+k]) for k in 'xyz')
        mesh=flight.RiverMesh(root/'shore.bin',flight.corridor([p]),grid,shore=True)
        def error(surface):
            return abs(flight.plane_probe(p,v,float(row['bank']),surface)-float(row['clearance']))
        self.assertGreater(error(grid),.14)
        self.assertLess(error(mesh),.001)
        self.assertGreater(mesh.sources[3],0)
        with self.assertRaises(ValueError):
            flight.RiverMesh(root/'shore.bin',flight.corridor([p]),grid)


if __name__=='__main__':
    unittest.main()
