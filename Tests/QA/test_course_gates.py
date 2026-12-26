"""Synthetic test of the independent oracle. Does not launch or call game code."""
import unittest
from course_gates import Gate,OrderedGates


def gate(name='gate',z=0,y=0,direction=1):
    return Gate(name,(0,y,z),(0,0,direction),(1,0,0),5,4)


class TestOracle(unittest.TestCase):
    def test_high_speed_intersection_inside_even_with_endpoints_outside(self):
        self.assertEqual(gate().fraction((-40,-5,-20),(40,5,20)),.5)
        self.assertIsNone(gate().fraction((8,0,-20),(8,0,20)))
        self.assertIsNone(gate(y=20).fraction((0,0,-20),(0,0,20)))
        self.assertIsNone(gate().fraction((0,0,20),(0,0,-20)))

    def test_endpoint_and_zero_motion(self):
        self.assertEqual(gate().fraction((0,0,-1),(0,0,0)),1)
        self.assertIsNone(gate().fraction((0,0,0),(0,0,1)))
        self.assertIsNone(gate().fraction((0,0,0),(0,0,0)))

    def test_reverse_recovery_and_skip(self):
        g=OrderedGates([(gate('A'),),(gate('B',10),)])
        g.advance((0,0,-1),(0,0,11),0,.01,reset=True)
        g.advance((0,0,11),(0,0,-1),.01,.02)
        g.advance((0,0,8),(0,0,10),.02,.03)
        self.assertEqual(g.hits,[])
        g.advance((0,0,-1),(0,0,1),.03,.04)
        g.advance((0,0,1),(0,0,-1),.04,.05,reset=True)
        g.advance((0,0,-1),(0,0,1),.05,.06)
        self.assertEqual(len(g.hits),1)
        self.assertAlmostEqual(g.hits[0][1],.035)
        self.assertFalse(g.finished)

    def test_same_segment_order(self):
        g=OrderedGates([(gate('A'),),(gate('B',10),)])
        g.advance((0,0,-10),(0,0,20),0,3)
        self.assertEqual(g.hits,[('A',1),('B',2)])
        self.assertTrue(g.finished)
        swap=OrderedGates([(gate('B',10),),(gate('A'),)])
        swap.advance((0,0,-10),(0,0,20),0,3)
        self.assertFalse(swap.finished)

    def test_redbow_both_directions_and_altitude_options(self):
        for y in (20,80):
            g=OrderedGates([(gate('under',y=20),gate('over',y=80)),(gate('back',y=28,direction=-1),)])
            g.advance((0,y,-1),(0,y,1),0,1)
            self.assertEqual(g.hits[0][0],'under' if y==20 else 'over')
            g.advance((0,28,-1),(0,28,1),1,2)
            self.assertFalse(g.finished)
            g.advance((0,28,1),(0,28,-1),2,3)
            self.assertTrue(g.finished)
        self.assertIsNone(gate(y=20).fraction((0,60,-1),(0,60,1)))

    def test_inclined_plane_and_invalid_geometry(self):
        angled=Gate('ridge',(0,0,0),(0,-2,2),(1,0,0),4,5)
        self.assertEqual(angled.fraction((0,20,-20),(0,-20,20)),.5)
        self.assertIsNone(angled.fraction((0,10,-1),(0,10,1)))
        with self.assertRaises(ValueError):gate(direction=0)
        with self.assertRaises(ValueError):OrderedGates([()])
        with self.assertRaises(ValueError):OrderedGates([(gate(),)]).advance((0,0,-1),(0,0,float('nan')),0,1)
