"""Crossings, safety and controls. Synthetic cases deliberately use impossible short routes."""
from pathlib import Path
import math
import unittest

import air_tracks as audit
from air_geometry import basis, bridge_at, bridge_envelope, Grid, Portal
from course_gates import dot
from sports import STORE,study
from wing_reference import reference
from tour_review import inspect as inspect_tour


class AirCases(unittest.TestCase):
    def test_basis_not_parallel_when_climbing(self):
        for v in ((0,2,2),(1,0,0),(1,-.33,-4)):
            for bank in (-63,0,43):
                axes=basis(v,bank)
                for i,a in enumerate(axes):
                    for j,b in enumerate(axes):
                        self.assertAlmostEqual(dot(a,b),float(i==j),places=12)
        self.assertIsNone(basis((0,1,0),0))

    def test_forward_boundary_counts_once(self):
        p=audit.GATES[3][0]
        for x in (-133,169):
            for y in (2,185):
                a=(x,y,-357);b=(x,y,-356);c=(x,y,-355)
                self.assertTrue(p.cross(a,b)['inside'])
                self.assertIsNone(p.cross(b,c))
                self.assertFalse(p.cross(c,b)['forward'])
        self.assertFalse(p.cross((169.0001,70,-357),(169.0001,70,-355))['inside'])
        self.assertIsNone(p.cross((1,2,-356),(300,191,-356)))

    def test_high_or_low_precision_limits(self):
        for index,x,z,ys in [(1,0,0,(23,94)),(2,19,207,(49,103))]:
            gate=audit.GATES[3][index]
            for aim in ys:
                for dx in (-18,18):
                    for dy in (-21,21):
                        def hit(dist):
                            return audit.classify(gate,gate.cross((x+dist,aim+dy,z-1),(x+dist,aim+dy,z+1)),3,index)
                        self.assertTrue(hit(dx)['core'])
                        self.assertFalse(hit(dx*1.0001)['core'])
                        self.assertEqual(hit(dx)['aim_y_m'],aim)
        self.assertEqual(bridge_at((0,74,0)),'over')
        self.assertEqual(bridge_at((0,23,0)),'under')
        for point in ((0,66,0),(115,45,0),(0,-1,0)):
            self.assertEqual(bridge_at(point),'conflict')
        self.assertEqual(bridge_at((180,12,0)),'outside')

    def test_stone_outer_allowed_with_reverse_blocked(self):
        gate=audit.GATES[4][0]
        x,y,z=gate.center
        finish=(x,y+49,z-.5)
        n,h=audit.passages((x,y+49,z+.4),finish,4,0,0)
        self.assertEqual(n,1)
        self.assertTrue(h[0]['credit'])
        self.assertFalse(h[0]['core'])
        n,h=audit.passages(finish,(x,y+49,z+.4),4,0,1)
        self.assertEqual(n,0)
        self.assertFalse(h[0]['credit'])

    def test_reverse_repeat_or_wrong_order_not_rewarded(self):
        for a,b,start in [((0,23,1),(0,23,-1),1),((0,23,-1),(0,23,1),2),((0,23,-1),(0,23,1),0)]:
            n,h=audit.passages(a,b,3,start,256)
            self.assertEqual(start,n)
            self.assertFalse(h[0]['credit'])
        n,h=audit.passages((18,35,-357),(18,35,1),3,0,7)
        self.assertEqual(n,2)
        self.assertLess(h[0]['time_s'],h[1]['time_s'])

    def test_small_wing_tip_margin_vs_safe_centre(self):
        for y,bank in [(53,56),(4,59)]:
            self.assertEqual(bridge_at((0,y,0)),'under')
            box=bridge_envelope((0,y,0),(0,0,44),bank,3)
            self.assertLess(box['safe_box_m'],0)
        self.assertGreater(bridge_envelope((0,95,0),(0,0,55),-40,3)['safe_box_m'],0)

    def test_canopy_three_up_twenty_two_down_and_latch(self):
        arm=audit.Grip()
        for t in range(70):
            arm.step(t,t>10,1)
        self.assertIsNone(arm.opened)
        for t in range(70,97):
            arm.step(t,True,0 if t<73 else 1,t==82)
        self.assertIsNone(arm.opened)
        for t in range(97,122):
            arm.step(t,True,0 if t<100 else .68 if t==100 else .45)
        self.assertEqual(arm.opened,121)
        arm.step(122,False,0,True)
        self.assertEqual(arm.opened,121)

    def test_inverted_and_warp_gate_rejected(self):
        f=dict(sport=3,run=1,tick=0,x=0,y=100,z=45,vx=0,vy=0,vz=35,bank=95,clearance=10,next=2,flags=1)
        a=dict(sport=3,run=1,tick=0,source='keys',pitch=0,steer=0,brake=0,throttle=1,
               speed_mps=35,impact=0,resets=1,clear=1)
        check=audit.inspect_run(1,[(f,a)])
        for issue in ('inverted_attitude','teleport_or_collision_awarded_gate','manual_input_retained_on_reset'):
            self.assertIn(issue,check['issues'])
        self.assertEqual(check['credited'],0)
        self.assertEqual(check['inverted_steps'],1)

    def test_old_wing_reference_if_present(self):
        if not (STORE/'Wing/accepted/field.csv').exists():
            self.skipTest('Optional pinned reference')
        r=reference()
        self.assertEqual(r['issues'],[])
        self.assertEqual((r['counts']['total'],r['counts']['landed'],r['counts']['crash']),(372,358,14))
        self.assertEqual(len(r['traces']),6)

    def test_offline_fixture_if_available(self):
        base=STORE/'QA/air-model-b'
        if not (base/'trace.csv').is_file():
            self.skipTest('Optional isolated flight fixture')
        s=audit.analyze_files(base,True)
        self.assertEqual(s['issues'],[])
        self.assertEqual([r['steps'] for r in s['runs']],[4696,4623,4686,4574,7511,7618])
        for r in s['runs'][4:]:
            self.assertEqual(len(r['canopy_steps']),1)
            self.assertLess(r['landing']['radius_m'],5)

    def test_captured_four_routes_if_available(self):
        cases=['0.1.20/'+n for n in ('spine-a','high','strike','coast')]
        if not all((STORE/s/'fly.csv').is_file() for s in cases):
            self.skipTest('No closed reference app captures')
        checked=[audit.inspect(case) for case in cases]
        for result in checked:
            self.assertEqual(result['issues'],[])
            r,=result['runs']
            self.assertTrue(r['completed'])
            self.assertEqual(r['credited'],8)
            self.assertEqual(r['first_sample']['flags'],0)
            self.assertEqual(r['first_sample']['clear'],1)
            self.assertLess(r['worst_probe']['error_m'],.001)
        low,high,hit,idle=[s['runs'][0] for s in checked]
        self.assertEqual([r['steps'] for r in (low,high,hit,idle)],[4696,4574,5172,6250])
        self.assertEqual(low['crossings'][1]['channel'],'under')
        self.assertEqual(high['crossings'][1]['channel'],'over')
        self.assertEqual((hit['contacts'],hit['teleports']),(1,1))
        self.assertEqual([i['tick'] for i in hit['same_second_events'][0]],[1107,1108])
        self.assertEqual([h['n'] for h in idle['crossings'] if not h['core']],[4,6,7,8])
        report=study(cases)
        self.assertEqual(report['issues'],[])
        self.assertEqual(report['sports']['plane']['other_completions'],4)
        self.assertFalse(report['physical_iphone_verified'])

    def test_stone_launch_and_canopy_if_available(self):
        cases=['0.1.21/'+n for n in ('stone-a','stone-b')]
        if not all((STORE/s/'fly.csv').is_file() for s in cases):
            self.skipTest('No closed wing captures')
        for name,count,pull,full in zip(cases,(7372,7431),(4820,4859),(5052,5091)):
            s=audit.inspect(name)
            self.assertEqual(s['issues'],[])
            r,=s['runs']
            self.assertEqual((r['credited'],r['missed_core'],r['steps']),(3,0,count))
            self.assertEqual(r['canopy_steps'],[pull-1])
            self.assertEqual(r['full_canopy_steps'],[full-1])
            self.assertLess(r['landing']['radius_m'],5)
            self.assertTrue(r['touchdowns'][0]['expected_success'])
            self.assertEqual(r['independently_checked_clearances'],count)
            self.assertLess(r['worst_probe']['error_m'],.002)
            self.assertEqual(r['review'],[])
        self.assertEqual(study(cases)['issues'],[])

    def trace(self,name):
        source=STORE/name
        if not (source/'fly.csv').is_file():
            self.skipTest('Missing fixed flight traces')
        events=[(r['type'],r['value']) for r in audit.rows(source/'events.tsv','type value')]
        data=list(zip(audit.rows(source/'fly.csv',audit.FLIGHT),audit.rows(source/'axes.csv',audit.AXES)))
        return data,events

    def test_bad_wing_logs_flagged_independently(self):
        data,events=self.trace('0.1.21/stone-a')
        def inject(tag,prefix,field,expected):
            changed=[(k,' '.join(field if s.startswith(prefix) else s for s in v.split()) if k==tag else v)
                    for k,v in events]
            with self.subTest(tag=tag):
                self.assertIn(expected,audit.inspect_run(1,data,changed,recovery_fee=2)['issues'])
        inject('wing-gate','inside=','inside=False','gate_event_geometry_or_timing')
        inject('wing-touch','r=','r=0','approach_data_mismatch')
        inject('wing-open','tick=','tick=5051','wing-open_timing')
        inject('wing-pull','range=','range=0','canopy_range_mismatch')
        data[4819][1]['throttle']='0'
        data[7371][0]['flags']='10'
        bad=audit.inspect_run(1,data,events,recovery_fee=2)
        for key in ('landing_condition_mismatch','canopy_release_or_hold_timing','result_without_flight_completion'):
            self.assertIn(key,bad['issues'])

    def test_fault_order_and_fees(self):
        data,events=self.trace('0.1.20/strike')
        result=audit.inspect_run(1,data,events,recovery_fee=2)
        self.assertIn('flight_clock_or_fee',result['issues'])
        self.assertIn('precision_penalty',result['issues'])
        corrupt=[(k,'tick=1108 clearance=3.5' if k=='air-fault' else v) for k,v in events]
        self.assertIn('fault_clearance_mismatch',audit.inspect_run(1,data,corrupt)['issues'])
        duplicate=events+[next(e for e in events if e[0]=='air-fault')]
        self.assertIn('duplicate_or_invalid_fault',audit.inspect_run(1,data,duplicate)['issues'])

    def test_double_tour_intersection_and_fixed_replacement(self):
        cases=('0.1.21/loop-b','0.1.22/turn-c','0.1.23/loop-d')
        if not all((STORE/case/'obstacles.bin').is_file() for case in cases):
            self.skipTest('No closed tour captures')
        old,repaired,recorded=[inspect_tour(case) for case in cases]
        self.assertEqual(old['status'],'fail')
        r,=old['runs']
        self.assertGreater(r['logged_minimum_m'],15)
        for name in ('center','body','camera','line_of_sight','wingtips'):
            early,late=r['negative_windows'][name]
            self.assertLess(early['start_s'],31.5)
            self.assertGreater(early['end_s'],31.5)
            self.assertLess(late['start_s'],40)
            self.assertGreater(late['end_s'],40)
        for result,measured in ((repaired,0),(recorded,7200)):
            self.assertEqual(result['status'],'review')
            r,=result['runs']
            self.assertEqual(r['steps'],7200)
            self.assertEqual(r['measured_ticks'],measured)
            self.assertEqual(r['mismatch'],{})
            self.assertEqual(r['negative_windows'],{})
            self.assertGreater(min(x['m'] for x in r['minimum'].values()),15)
            self.assertEqual([x['north'] for x in r['crossings']],[True,False])
        self.assertLess(r['max_error']['measured_xyz']['error'],.01)

    def test_fault_reset_and_recovery_score_from_022(self):
        cases=['0.1.22/'+c for c in ('strike-c','plunge-c','catch-c','coast-c')]
        if not all((STORE/case/'fly.csv').is_file() for case in cases):
            self.skipTest('No fault captures')
        for case,step in zip(cases,(1151,2935,5697,1256)):
            trial,=audit.inspect(case)['runs']
            self.assertEqual(trial['issues'],[])
            self.assertEqual([i['tick'] for i in trial['incidents'] if i['type'] in ('contact','reset')],[step-1,step])
            self.assertEqual((trial['teleports'],trial['contacts']),(1,1))
            self.assertTrue(trial['completed'])
            if case.endswith('catch-c'):
                self.assertEqual(trial['canopy_steps'],[step+24])
                self.assertLess(trial['touchdowns'][0]['radius_m'],1)
                self.assertFalse(trial['touchdowns'][0]['expected_success'])
        report=study(cases)
        self.assertEqual(report['issues'],[])
        for session in report['sessions']:
            self.assertEqual(session['runs'][0]['timing']['flight']['recovery_fee_s'],2)

    def test_right_detour(self):
        if not (STORE/'0.1.23/broad/fly.csv').exists():
            self.skipTest('Closed bypass trace unavailable')
        r,=audit.inspect('0.1.23/broad')['runs']
        self.assertEqual(r['issues'],[])
        self.assertEqual(r['missed_core'],2)
        self.assertEqual([g['inside'] for g in r['crossings'] if g['credit']],[False,False,True])
        self.assertEqual(r['teleports'],0)

    def test_quiet_approach_before_and_after_thermal(self):
        for folder,expected in [('0.1.22/coast-c',1256),('0.1.24/thermal',2154)]:
            data,events=self.trace(folder)
            onset=next(i for i,(p,r) in enumerate(data) if any(audit.controlled(r)))
            self.assertEqual(onset,expected)
            if expected==1256:
                self.assertEqual(int(data[onset-1][0]['flags']),audit.HIT)
                self.assertEqual(int(data[onset][0]['flags']),audit.JUMP)
                self.assertLess(float(data[onset-1][0]['clearance']),0)
            else:
                self.assertEqual(int(data[onset-1][0]['next']),1)
                r,=audit.inspect(folder)['runs']
                self.assertEqual((r['issues'],r['missed_core'],r['contacts']),([],0,0))
                self.assertAlmostEqual(r['crossings'][0]['point'][1],451.09162,places=3)
                self.assertAlmostEqual(min(float(f['clearance']) for f,a in data[240:onset]),49.5839,places=3)


if __name__=='__main__':
    unittest.main()
