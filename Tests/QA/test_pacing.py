import unittest
from pacing import breakdown, costs, COSTS, read


class PacingTest(unittest.TestCase):
    def work(self,n):
        return [{k:i for k in COSTS} for i in range(n)]

    def test_neighbor_does_not_wrap(self):
        stats=breakdown([25,1000/60,1000/120,25],self.work(4),120)
        three=stats['bins']['3']
        self.assertEqual(three['n'],2)
        self.assertEqual(three['adjacent_one_tick'],1)
        self.assertEqual(three['current_ms']['gpu']['p50'],1.5)
        self.assertEqual(three['following_ms']['gpu']['p50'],1)
        self.assertEqual(stats['percentile_budget']['95']['reduce_by_at_fixed_count'],2)

    def test_no_rounding_no_assumed_refresh(self):
        stats=breakdown([18.5]*18+[18.500001,25],self.work(20),60)
        self.assertEqual(stats['bins']['other']['n'],20)
        self.assertEqual(stats['percentile_budget']['95']['allowed'],1)
        self.assertEqual(stats['percentile_budget']['95']['above'],2)
        self.assertEqual(stats['percentile_budget']['95']['reduce_by_at_fixed_count'],1)

    def test_reject_incomplete_or_corrupt(self):
        message='\n'.join(k+' = 0.123ms' for k in COSTS.values())
        self.assertEqual(costs(message)['gpu'],.123)
        for invalid in (message+'\n'+message,message[:-1],message.replace('0.123','-1')):
            with self.assertRaises(ValueError):
                costs(invalid)
        for args in [([],[],120),([10],[],120),([10],self.work(1),0)]:
            with self.assertRaises(ValueError):
                breakdown(*args)

    def test_reject_unsafe_names(self):
        for path in ['../build','.','..','unsafe/name','/foo']:
            with self.assertRaises(ValueError):
                read(path)
