"""Synthetic labels and GPU-cost summaries. No hardware, game or captures."""
import unittest
from unittest.mock import patch
import coat_review


def record(n,cost):
    return {'Frame Count':n,'On-GPU Walltime Stats':{'Count':n,'Total (ms)':cost*n,'Average (ms)':cost}}


def window(cost,a=100,b=1100):
    return dict(start_ms=a,end_ms=b,distance=123,cost_ms=cost,frames=60,class_samples_per_s=60)


class CoatTests(unittest.TestCase):
    def test_presentation_classes_must_be_separate(self):
        summary={'Presented Frame Stats':record(60,6),'Skipped Frame Stats':record(0,0)}
        self.assertEqual(('presented',60,360),coat_review.classify(summary))
        summary['Skipped Frame Stats']=record(9,2)
        self.assertIsNone(coat_review.classify(summary))
        summary['Presented Frame Stats']=record(0,0)
        self.assertEqual(('skipped',9,18),coat_review.classify(summary))
        summary['Skipped Frame Stats']['On-GPU Walltime Stats']['Count']=8
        with self.assertRaises(ValueError):coat_review.classify(summary)

    def test_matched_time_not_unmatched_averages(self):
        g=[{1:window(v)} for v in [8,7,5,6,9]]
        g[2][3]=window(1000)
        r=coat_review.paired(g)
        self.assertEqual(r['matched_windows'],1)
        self.assertEqual(r['medians']['rear_minus_sky_ms'],2)
        self.assertEqual(r['medians']['wet_minus_off_ms'],1.5)
        self.assertEqual(r['medians']['total_delta_ms'],3.5)
        g[1][1].update(frames=27,class_samples_per_s=27)
        r=coat_review.paired(g)
        self.assertEqual(r['matched_windows'],1)
        self.assertIsNone(r['within_5_percent_sample_rate']['medians'])
        g[4][1]=window(30,1200,1600)
        self.assertEqual(coat_review.paired(g)['matched_windows'],0)

    def test_order_and_identity(self):
        order='ABCBA'
        records=[({'build':'fixed'},dict(mode=m,start=i*2,end=i*2+1),{'presented':{},'skipped':{}}) for i,m in enumerate(order)]
        with patch('coat_review.read',side_effect=lambda i:records[i]):
            self.assertEqual(coat_review.compare(range(5))['matched']['skipped']['matched_windows'],0)
            with self.assertRaises(ValueError):coat_review.compare([0,1,2,4,3])
            records[-1][0]['build']='other'
            with self.assertRaises(ValueError):coat_review.compare(range(5))


if __name__=='__main__':
    unittest.main()
