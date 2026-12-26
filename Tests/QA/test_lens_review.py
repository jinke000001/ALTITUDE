"""Deliberately tiny, synthetic single-run camera traces. No game or hardware."""
import csv
from pathlib import Path
import tempfile
import unittest
import lens_review as lens


class LensReviewTests(unittest.TestCase):
    def setUp(self):
        parent=lens.ROOT/'QA'
        if parent.resolve()!=parent:
            raise RuntimeError('Unsafe temporary directory')
        parent.mkdir(parents=True,exist_ok=True)
        temp=tempfile.TemporaryDirectory(dir=parent)
        self.addCleanup(temp.cleanup)
        self.path=Path(temp.name)/'0.1.30'/'synthetic'
        self.path.mkdir(parents=True)
        (self.path/'player.log').write_text('Artificial camera fixture\n')
        self.events=[
            ['build','0.1.30 / synthetic'],['begin','sport=0 source=replay kind=auto profile=test'],
            ['pose-clock','legacy=False simulated_stall=False'],
            ['replay-check','same=True steps=5/5 first=-1'],
            ['finish','sport=0 time=0.042 written=False']]
        self.frames=[]
        self.views=[]
        self.axes=[]
        for frame,(phase,tick) in enumerate([('countdown',0),('play',1),('play',3),('result',5),('result',5)],100):
            self.frames.append([frame,1,0,phase])
            self.views.append([frame,0,tick,phase,.008333,.016666,.016666,.5,.35,7,.4,.6,.15,.55,0,0,1,-7,0])
            while len(self.axes)<tick:
                self.axes.append([1,len(self.axes),0,frame,'replay'])

    def run_review(self):
        def save(name,header,rows):
            with (self.path/name).open('w') as f:
                w=csv.writer(f,delimiter='\t' if name.endswith('.tsv') else ',')
                w.writerow(header)
                w.writerows(rows)
        save('view.csv',lens.FIELDS,self.views)
        save('axes.csv',['run','tick','sport','frame','source','s_m'],self.axes)
        extra=['output_w','output_h','distance_m'] if self.frames and len(self.frames[0])>4 else []
        save('frames.csv',['frame','run','sport','phase']+extra,self.frames)
        save('events.tsv',['type','value'],self.events)
        return lens.review(self.path)

    def test_clean_requires_result_tick(self):
        d=self.run_review()
        self.assertEqual((d['steps'],d['play_frames'],d['transition_frame']),(5,2,103))
        self.assertEqual(d['status'],'review')
        self.frames=self.frames[:3]
        self.views=self.views[:3]
        with self.assertRaises(ValueError):self.run_review()

    def test_replay_mismatch_and_single_good_frame(self):
        self.events[3][1]='same=False steps=5/5 first=3'
        with self.assertRaises(ValueError):self.run_review()
        self.events[3][1]='same=True steps=5/5 first=-1'
        self.views=[self.views[1]]
        with self.assertRaises(ValueError):self.run_review()

    def test_missing_unpaired_or_reordered_frame(self):
        self.views[2][0]=101
        with self.assertRaises(ValueError):self.run_review()
        self.views[2][0]=102
        self.axes[2][3]=103
        with self.assertRaises(ValueError):self.run_review()

    def test_legacy_stall_and_new_clock(self):
        self.events[2][1]='legacy=True simulated_stall=True'
        for v in self.views:v[4]=v[6]=0
        self.assertEqual(self.run_review()['status'],'fail')
        self.events[2][1]='legacy=False simulated_stall=True'
        with self.assertRaises(ValueError):self.run_review()
        for v in self.views:v[6]=v[5]
        self.assertEqual(self.run_review()['status'],'review')

    def test_finish_frame_outside_alone_fails(self):
        self.views[3][10]=-1
        d=self.run_review()
        self.assertEqual(d['play_outside'],0)
        self.assertTrue(d['transition_outside'])
        self.assertEqual(d['status'],'fail')

    def test_partial_replay_marked_without_finish(self):
        self.events[-1]=['replay-end','partial']
        self.assertTrue(self.run_review()['partial'])
        self.views[1][7]=float('nan')
        with self.assertRaises(ValueError):self.run_review()

    def test_limited_pilot_counts_final_frame_without_result(self):
        self.events[1][1]='sport=0 source=pilot kind=auto profile=test full=True'
        self.events=self.events[:3]+[['partial','requested=1 elapsed=1.000 s=15.0']]
        self.views=self.views[:3]
        self.frames=self.frames[:3]
        self.views[-1][2]=120
        self.axes=[[1,i,0,(101 if i==0 else 102),'pilot',(i+1)/8] for i in range(120)]
        out=self.run_review()
        self.assertTrue(out['partial'])
        self.assertEqual(out['play_frames'],2)
        self.assertIsNone(out['transition_frame'])
        self.assertEqual(out['status'],'review')
        self.views[-1][10]=-1
        self.assertEqual(self.run_review()['play_outside'],1)
        self.views[-1][10]=.4
        self.events[1][1]='sport=1 source=pilot kind=auto profile=test full=True'
        for table,index in ((self.views,1),(self.frames,2),(self.axes,2)):
            for row in table:row[index]=1
        self.assertEqual(self.run_review()['subject'],'pivot_only')
        self.events[1][1]='sport=1 source=pilot kind=auto profile=test full=False'
        with self.assertRaises(ValueError):self.run_review()
        self.events[1][1]='sport=1 source=pilot kind=auto profile=test full=True'
        self.events[-1][1]='requested=1 elapsed=1.000 s=18.0'
        with self.assertRaises(ValueError):self.run_review()
        self.events[-1][1]='requested=1 elapsed=1.033 s=15.0'
        with self.assertRaises(ValueError):self.run_review()
        self.events[-1][1]='requested=1 elapsed=1.000 s=15.0'
        self.events.append(['finish','sport=1 time=1.000 written=False'])
        with self.assertRaises(ValueError):self.run_review()

    def test_refuses_malformed_names(self):
        for path in ('../secret','0.1.30/../another','0.1.30/a/b','0.1.30/.'):
            with self.assertRaises(ValueError):lens.evidence(path)

    def flight(self,version):
        self.path=self.path.parents[1]/version/'aircraft'
        self.path.mkdir(parents=True)
        (self.path/'player.log').write_text('Synthetic projection fixture\n')
        self.events[0][1]=version+' / synthetic'
        self.events[1][1]='sport=3 source=replay kind=auto profile=test'
        self.events[-1][1]='sport=3 time=0.042 written=False'
        for table,index in ((self.views,1),(self.frames,2),(self.axes,2)):
            for row in table:row[index]=3
        for n,r in enumerate(self.frames):
            r.extend([1920,1080,n*10])

    def test_aircraft_extremities_require_render_bounds(self):
        self.flight('0.1.43')
        self.views[2][11]=.996
        report=self.run_review()
        self.assertEqual(report['subject'],'aircraft_extremities')
        witness=report['nearest_border']
        self.assertEqual((witness['edge'],witness['frame'],witness['position_m']),('right',102,20))
        self.assertAlmostEqual(witness['min_px']['right'],7.68)
        self.views[2][11]=1.01
        self.assertEqual(self.run_review()['play_outside'],1)
        self.views[2][10]=self.views[2][11]=self.views[2][7]
        with self.assertRaises(ValueError):self.run_review()

    def test_aircraft_legacy_report_cannot_claim_tip_coverage(self):
        self.flight('0.1.42')
        for v in self.views:v[10:14]=[v[7],v[7],v[8],v[8]]
        self.assertEqual(self.run_review()['subject'],'pivot_only')

    def test_aircraft_requires_rear_camera_and_valid_screen(self):
        self.flight('0.1.43')
        self.views[3][17]=1
        self.assertTrue(self.run_review()['transition_outside'])
        self.frames[1][5]=0
        with self.assertRaises(ValueError):self.run_review()


if __name__=='__main__':
    unittest.main()
