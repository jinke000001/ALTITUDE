"""Offline boundary fixtures and optional recorded 20 Hz numerical comparisons."""
from copy import deepcopy
import csv
from pathlib import Path
import unittest
import snow_gates as qa

ROOT=Path(__file__).resolve().parents[2]


def fixture():
    # Deliberately short, impossible step lengths to isolate plane crossings.
    data=[]
    log={'ski-gate':[],'split':[]}
    def sample(s,x,hit=0,delta=0):
        data.append(dict(tick=len(data),sport=1,s_m=s,offset_m=x,impact=hit,speed_mps=0 if delta else 16,
                         resets=int(len(data)>=11),clear=delta,sector=min(2,len(log['ski-gate'])//5)))
    for n,(s,x) in enumerate(qa.COURSE,1):
        dev={1:5.63,2:-5.5,3:-6.5}.get(n,0)
        post=n<=2
        sample(s-.25,x+dev-.1)
        log['ski-gate'].append(dict(n=n,s=s,t=(len(data)+1)/120,offset=dev,tight=str(n>3),post=str(post),v=16))
        sample(s+.25,x+dev+.1,.16 if post else 0)
        if n in (5,10):
            log['split'].append(dict(n=n//5,tick=len(data)))
        if n==5:
            sample(s+2,x)
            sample(s+.03,x,delta=1)
    sample(1150,0)
    log['ski-finish']=[dict(broad='13/15',tight='12/15',peakGate=15,t=len(data)/120)]
    log['finish']=[dict(exit=12,hits=2)]
    return data,log


class SkiGateTests(unittest.TestCase):
    def test_83_gate_two_fork_north_course(self):
        data=[]
        log={'ski-gate':[],'split':[]}
        def sample(s,x,sector,hit=0):
            data.append(dict(tick=len(data),sport=1,s_m=s,offset_m=x,impact=hit,speed_mps=18,
                             resets=0,clear=0,sector=sector))
        sector=0
        for i,(s,x) in enumerate(qa.NORTH,1):
            shelf=i in range(17,23) or i in range(43,49)
            if shelf:x=qa.BLUE[i-1]
            dev={4:5.6,12:5.5,61:7.5}.get(i,0)
            sample(s-.25,x+dev-.12,sector)
            if i in (22,48):
                sector+=1
                log['split'].append(dict(n=sector,tick=len(data)+1,misses=1,posts=2))
            post=i in (4,12)
            sample(s+.25,x+dev+.12,sector,.22 if post else 0)
            log['ski-gate'].append(dict(n=i,s=s,t=len(data)/120,v=18,offset=dev,post=str(post),
                tight=str(dev==0),inside=str(abs(dev)<=5.5),shelf=str(shelf)))
        sample(6410,0,2)
        log['ski-finish']=[dict(broad='81/83',tight='80/83',peakGate=83,t=len(data)/120,posts=2,misses=2)]
        log['finish']=[dict(exit=80,hits=2,posts=2,misses=2)]
        out=qa.verify(data,log,True)
        self.assertEqual(out['issues'],[])
        self.assertEqual(out['blue_gates'],12)
        self.assertEqual(out['splits'],[44,96])
        self.assertEqual(out['gates'][68]['s'],5347)
        log['ski-gate'][17]['shelf']='False'
        log['split'][1]['misses']=0
        issues=qa.verify(data,log,True)['issues']
        self.assertIn('ski_choice',issues)
        self.assertIn('ski_gate_counts_from_geometry',issues)

    def test_halfway_between_forks_defaults_to_inner_track(self):
        # Gate 17 offers +7 or -13. A tie defaults to +7 and misses both.
        t=qa.crossing((1264.9,-3),(1265.1,-3),16,True)
        self.assertEqual((t['shelf'],t['inside'],t['deviation_m']),(False,False,-10))

    def test_two_posts_and_locked_split_on_reset(self):
        samples,events=fixture()
        check=qa.verify(samples,events)
        self.assertEqual(check['issues'],[])
        self.assertEqual((check['inner'],check['broad'],check['post_contacts']),(12,13,2))
        self.assertEqual(check['splits'],[10,22])
        self.assertTrue(check['finished'])
        self.assertAlmostEqual(check['gates'][0]['crossing_s'],1.5/120)

    def test_miss_or_repeated_gate(self):
        samples,events=fixture()
        events['ski-gate'].pop(5)
        self.assertIn('ski_gate_count',qa.verify(samples,events)['issues'])
        events['ski-gate'].insert(5,deepcopy(events['ski-gate'][4]))
        self.assertIn('ski_gate_geometry_or_clock',qa.verify(samples,events)['issues'])

    def test_errors_are_not_erased_by_finishing(self):
        for name,alter in [
            ('ski_finish_metric',lambda s,e:e['finish'][0].update(exit=15)),
            ('ski_post_contact',lambda s,e:s[3].update(impact=0)),
            ('ski_split_ticks',lambda s,e:e['split'][0].update(tick=12)),
            ('ski_sector',lambda s,e:s[8].update(sector=1)),
            ('ski_reset_unexpected_advance_or_speed',lambda s,e:s[11].update(s_m=411)),
            ('ski_progress_regression',lambda s,e:s[10].update(s_m=366))]:
            samples,events=fixture()
            alter(samples,events)
            self.assertIn(name,qa.verify(samples,events)['issues'])

    def test_partial_without_finish(self):
        samples,events=fixture()
        check=qa.verify(samples[:8],{'ski-gate':events['ski-gate'][:4]})
        self.assertFalse(check['finished'])
        self.assertEqual(check['issues'],[])

    def test_gate_miss_and_post_count_are_independent(self):
        samples,events=fixture()
        for g in events['ski-gate']:
            g['inside']=str(abs(g['offset'])<=5.5)
        for r in events['split']+events['finish']+events['ski-finish']:
            r.update(misses=2,posts=2)
        result=qa.verify(samples,events)
        self.assertEqual(result['issues'],[])
        self.assertEqual((result['posts_inside'],result['posts_outside'],result['misses']),(1,1,2))
        events['ski-gate'][1]['inside']='False'
        events['split'][0].update(misses=3)
        problems=qa.verify(samples,events)['issues']
        self.assertIn('ski_inside_marker',problems)
        self.assertIn('ski_gate_counts_from_geometry',problems)

    def test_closed_keyboard_capture_where_available(self):
        if not (ROOT/'Evidence/0.1.15/real-controls/axes.csv').is_file():
            self.skipTest('No archived keyboard capture')
        result=qa.inspect('0.1.15/real-controls')
        self.assertEqual(result['status'],'partial')
        self.assertEqual(result['session_issues'],[])
        run,=result['runs']
        self.assertEqual((len(run['gates']),run['steps'],run['resets']),(3,2640,1))
        self.assertEqual(run['impact_ticks'],[2079])
        self.assertAlmostEqual(run['gates'][2]['deviation_m'],-5.6315,places=5)

    def test_archived_inside_post_contact_and_full_groove(self):
        for folder in ('0.1.16/coast-b','0.1.18/drift-c2'):
            if not (ROOT/'Evidence'/folder/'axes.csv').is_file():
                self.skipTest('No archived gate capture')
            report=qa.inspect(folder)
            self.assertEqual(report['session_issues'],[])
            run,=report['runs']
            self.assertEqual(run['issues'],[])
            if folder.endswith('coast-b'):
                self.assertEqual([run[k] for k in ('steps','broad','misses','post_contacts')],[6506,4,11,1])
                edge=run['gates'][1]
                self.assertEqual(edge['deviation_m'],5.5)
                self.assertTrue(edge['inside'] and edge['post'] and edge['impact'])
                self.assertEqual(run['splits'],[2597,4499])
            else:
                self.assertEqual([run[k] for k in ('steps','inner','misses','post_contacts')],[6009,15,0,0])
                self.assertEqual(run['splits'],[2463,4186])

    def test_existing_numerical_20hz_captures(self):
        base=ROOT/'Evidence/Piste/15-src'
        if not (base/'pilot-0.csv').is_file():
            self.skipTest('No numerical fixture')
        # 20 Hz samples bracket the crossing. These are not full physics steps,
        # so only compare the interpolated geometry, not timing or impacts.
        for name in ('coast-0','keys-0','pilot-0','wide-0','rescue-0'):
            with (base/(name+'.csv')).open() as f:
                dots=[(float(r['s']),float(r['x'])) for r in csv.DictReader(f)]
            markers=[qa.fields(v) for v in (base/(name+'.log')).read_text().splitlines() if v.startswith('ski-gate ')]
            self.assertEqual(len(markers),15)
            for n,(s,_) in enumerate(qa.COURSE):
                a,b=next((a,b) for a,b in zip(dots,dots[1:]) if a[0]<s<=b[0])
                result=qa.crossing(a,b,n)
                self.assertLess(abs(result['deviation_m']-float(markers[n]['offset'])),.02)
                self.assertEqual(str(result['post']),markers[n]['post'])
                self.assertEqual(str(result['inner']),markers[n]['tight'])


if __name__=='__main__':
    unittest.main()
