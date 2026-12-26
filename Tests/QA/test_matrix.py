"""Offline protocol tests. Fixtures use non-runnable mock data, no Unity or launch calls."""
import sys
sys.dont_write_bytecode=True
import fcntl
import hashlib
import json
from pathlib import Path
import plistlib
import tempfile
import unittest
from unittest.mock import patch
from types import SimpleNamespace

import metal
import matrix
import qa_report
from session_review import assess, conditions, first_frame_label, player_events, review_run, timing_ok

TMP=metal.ROOT/'.work/QA'
TMP.mkdir(exist_ok=True,parents=True)
ROOT=metal.ROOT
FIRST='rally-native-window'


def fixture(identity,spec):
    state={'power':'AC Power','low_power_mode':False,'thermal_state':0,
           'displays':[{'builtin':1,'mode_px':[3024,1964]}]}
    cfg=dict(identity,**spec,kind='player',loops=4,launch_method='launchservices',
             preflight_sha256=identity['app_sha256'],executable_changed=False,exit=0,pid=42,
             before=state,after=state)
    screen=[3024,1964] if spec['fullscreen'] else [1920,1080]
    inner=screen if spec['quality']=='native' else [int(v*.75) for v in screen]
    summary=dict(run_config=cfg,issues=[],warnings=[],source=qa_report.SOURCE,
                 goals=qa_report.GOALS,one_plus_three_complete=True,status='review',runs=[])
    for idx in range(1,5):
        summary['runs'].append(dict(index=idx,attempt='first' if idx==1 else 'repeat',run=str(idx),
              input=['pilot' if spec['path']=='rally' else 'tour'],gameplay_rows=3600,exit_phase='result',
              sport=qa_report.SPORTS[spec['path']][0],from_unix_ms=idx*70000,until_unix_ms=idx*70000+60000,
              gameplay_s=60,footprint={'count':60},issues=[],warnings=[],stalls=[],player_output=[screen],
              internal_pixels=[inner],metal_output_pixels=[screen],on_glass=qa_report.timing([16.6667]*3600)))
    events=dict(build=dict(version=identity['product_version'],api='Metal',quality=spec['quality'],
                           mode='FullScreenWindow' if spec['fullscreen'] else 'Windowed'),recorded=False,
                finish=[1,2,3,4],pace='swap2 / sync=2 / target=-1',pipeline='Summit',
                upscaler='FSR 1' if spec['quality']=='scaled' else '',focus=[],
                window=[(0,dict(found=1,visible=1,minimized=0,exposed=1,focus=1,active=1,lowPower=0,thermal=0,maxHz=120))])
    if spec['path']=='plane-tour':
        events.update(survey=['plane 2900.0 m'],markers={i:dict(bridge=[(15,21),(48,26)],min_clearance=[15]) for i in range(1,5)})
    elif spec['path']=='bike-tour':
        events.update(survey=['bike 903.9 m deck'],markers={i:dict(deck=[217,241,271]) for i in range(1,5)})
    return summary,events


class MatrixTests(unittest.TestCase):
    def setUp(self):
        temp=tempfile.TemporaryDirectory(dir=TMP)
        self.addCleanup(temp.cleanup)
        self.root=Path(temp.name)
        use=patch.object(metal,'ROOT',self.root)
        use.start();self.addCleanup(use.stop)
        self.app=self.root/'Builds/8.1.2/ALTITUDE.app'
        self.exe=self.app/'Contents/MacOS/ALTITUDE'
        self.exe.parent.mkdir(parents=True)
        self.exe.write_bytes(b'fixture only')
        self.exe.chmod(0o700)
        self.info=self.app/'Contents/Info.plist'
        self.info.write_bytes(plistlib.dumps(dict(CFBundleExecutable='ALTITUDE',
            CFBundleShortVersionString='8.1.2',CFBundleIdentifier=metal.IDENTIFIER,CFBundleVersion='0')))
        self.manifest=self.root/'Evidence/8.1.2/app.sha256'
        self.manifest.parent.mkdir(parents=True)
        self.pin()
        self.out=self.root/'Evidence/QA/test plan'
        self.plan=matrix.initialize(self.app,self.out,matrix.ROUTES,'default')
        self.identity=self.plan['identity']
        self.spec=dict(matrix.CASES[FIRST],pace='default')
        # A regression must never turn these tests into a real run.
        for name in ('build_probe','launch_services','gated_process'):
            block=patch.object(metal,name,side_effect=AssertionError('Unexpected launch'))
            block.start();self.addCleanup(block.stop)

    def pin(self):
        self.manifest.write_text(''.join(hashlib.sha256(f.read_bytes()).hexdigest()+'  '+str(f)+'\n'
            for f in [self.info,self.exe]))

    def test_mirror_comparison_is_never_a_release_lap(self):
        args=SimpleNamespace(action='run',app=self.app,path='rally',loops=4,quality='native',fullscreen=False)
        _,cmd,meta=metal.target(args,self.out)
        self.assertEqual(meta['mirror'],'default')
        self.assertNotIn('-altMirror',cmd)
        args.mirror='off'
        _,cmd,meta=metal.target(args,self.out)
        self.assertEqual(cmd[cmd.index('-altMirror')+1],'off')
        summary,events=fixture(self.identity,self.spec)
        summary['run_config']['mirror']=meta['mirror']
        report=assess(summary,events,self.spec,self.identity)
        self.assertIn('experimental_mirror_setting',report['issues'])
        self.assertEqual('incomplete',report['status'])
        identity=dict(self.identity,product_version='0.1.31')
        for modes in ([],['off'],['active'],['active','off'],['unavailable'],['inspect']):
            summary,events=fixture(identity,self.spec)
            events['mirror']=modes
            events['coat']=['rear']
            report=assess(summary,events,self.spec,identity)
            self.assertEqual(report['status'],'review' if modes==['active'] else 'incomplete')
        args.path='plane-tour'
        with self.assertRaises(ValueError):metal.target(args,self.out)
        args.path='rally'
        with patch.object(metal,'verify_app',return_value=(self.app,dict(self.identity,product_version='0.1.28'))):
            with self.assertRaises(ValueError):metal.target(args,self.out)

    def test_coat_is_rally_only_and_never_part_of_the_release_matrix(self):
        args=SimpleNamespace(action='run',app=self.app,path='rally',loops=4,quality='native',fullscreen=False,coat='off')
        identity=dict(self.identity,product_version='0.1.31')
        with patch.object(metal,'verify_app',return_value=(self.app,dict(identity))):
            _,cmd,meta=metal.target(args,self.out)
            self.assertEqual(cmd[cmd.index('-altCoat')+1],'off')
            self.assertNotIn('-altMirror',cmd)
            self.assertEqual(meta['coat'],'off')
        with patch.object(metal,'verify_app',return_value=(self.app,dict(self.identity,product_version='0.1.30'))):
            with self.assertRaises(ValueError):metal.target(args,self.out)
        args.path='manual'
        with self.assertRaises(ValueError):metal.target(args,self.out)
        for values in ([],['sky'],['rear'],['rear','sky']):
            summary,events=fixture(identity,self.spec)
            events.update(mirror=['active'],coat=values)
            self.assertEqual(assess(summary,events,self.spec,identity)['status'],'review' if values==['rear'] else 'incomplete')
            summary['run_config']['coat']='off'
            self.assertIn('experimental_coat_setting',assess(summary,events,self.spec,identity)['issues'])

    def test_identity_and_unsafe_paths(self):
        self.assertEqual(metal.verify_app(self.app)[1]['app_sha256'],metal.app_hash(self.app))
        for p in [self.root/'Evidence/QA',self.root/'Evidence/QA/../escape',self.app,self.root/'Evidence/QAX/b']:
            with self.assertRaises(ValueError):metal.evidence_path(p)
        (self.out/'alias').symlink_to(self.root)
        with self.assertRaises(ValueError):metal.evidence_path(self.out/'alias/other')
        (self.app/'Contents/fake').symlink_to(self.info)
        with self.assertRaises(ValueError):metal.verify_app(self.app)

    def test_fixed_executable_and_manifest(self):
        self.exe.write_bytes(b'changed fixture')
        with self.assertRaises(ValueError):metal.verify_app(self.app)
        self.pin()
        with self.assertRaises(ValueError):matrix.execute(self.out,self.plan)
        self.assertIsNone(next(self.out.glob('runs/*'),None))
        self.manifest.write_text(self.manifest.read_text()+self.manifest.read_text())
        with self.assertRaises(ValueError):metal.verify_app(self.app)

    def test_bundle_name_rejected_even_if_manifest_matches(self):
        data=plistlib.loads(self.info.read_bytes())
        data['CFBundleExecutable']='Unity'
        self.info.write_bytes(plistlib.dumps(data))
        self.pin()
        with self.assertRaises(ValueError):metal.verify_app(self.app)

    def test_never_overwrites_evidence(self):
        with self.assertRaises(FileExistsError):matrix.initialize(self.app,self.out,matrix.ROUTES,'default')
        with self.assertRaises(FileExistsError):metal.write_json(self.out/'matrix.json',{})
        self.assertEqual(matrix.read_plan(self.out),self.plan)

    def test_version_capability_and_no_launch_when_done(self):
        self.assertEqual(len(matrix.CASES),12)
        for version,paths in [('0.1.6',['plane-tour']),('0.1.8',['bike-tour']),('0.1.9',['bike-tour'])]:
            identity=dict(self.identity,product_version=version)
            with self.assertRaises(ValueError):matrix.make_plan(identity,paths,'default')
        solo=matrix.make_plan(self.identity,['rally'],'default')
        with self.assertRaises(ValueError):matrix.choose(self.out,solo,'plane-tour-native-window')
        for i in range(4):
            key,folder=matrix.choose(self.out,solo)
            self.assertTrue(key.startswith('rally-'))
            folder.mkdir(parents=True)
        self.assertIsNone(matrix.choose(self.out,solo))
        data=matrix.report(self.out,solo)
        self.assertEqual(data['status'],'incomplete')
        self.assertEqual(sum(x['status']=='unavailable' for x in data['cases'].values()),8)

    def test_next_one_case_and_retry_preserves_interruption(self):
        seen=[]
        def stub(a):
            seen.append(a)
            a.out.mkdir(parents=True)
            (a.out/'partial').write_text('failed first')
            raise RuntimeError('synthetic interruption')
        with patch('metal.capture',side_effect=stub):
            with self.assertRaises(RuntimeError):matrix.execute(self.out,self.plan)
            self.assertEqual(len(seen),1)
            self.assertEqual(seen[0].loops,4)
            self.assertEqual(seen[0].expected_identity,self.identity)
            self.assertEqual(matrix.choose(self.out,self.plan)[0],'bike-tour-native-window')
            with self.assertRaises(ValueError):matrix.execute(self.out,self.plan,FIRST)
            with self.assertRaises(ValueError):matrix.execute(self.out,self.plan,retry=True)
            with self.assertRaises(RuntimeError):matrix.execute(self.out,self.plan,FIRST,True)
            self.assertEqual(len(seen),2)
            self.assertEqual(seen[-1].out.name,'attempt-0002')
            self.assertEqual((seen[0].out/'partial').read_text(),'failed first')
            self.assertIn('preserve_and_review_earlier_attempts',matrix.report(self.out,self.plan)['review'])

    def test_report_never_launches_and_recover_is_offline(self):
        key,folder=matrix.choose(self.out,self.plan)
        folder.mkdir(parents=True)
        metal.write_json(folder/'capture.json',{})
        with patch('metal.capture',side_effect=AssertionError()),patch('qa_report.analyze') as analyze:
            matrix.report(self.out,self.plan)
            analyze.assert_not_called()
            matrix.execute(self.out,self.plan,key,recover=True)
            analyze.assert_called_once_with(folder)

    def test_concurrency_guard(self):
        with (self.out/'matrix.json').open('rb') as lock:
            fcntl.flock(lock,fcntl.LOCK_EX|fcntl.LOCK_NB)
            with self.assertRaises(BlockingIOError):matrix.execute(self.out,self.plan)
            with self.assertRaises(BlockingIOError):matrix.batch(self.out,self.plan,'window')

    def test_serial_batches_record_each_case_once(self):
        seen=[]
        def fake(root,plan,key,retry=False,recover=False):
            self.assertFalse(retry or recover)
            with self.assertRaises(BlockingIOError):
                matrix.execute(root,plan)
            _,folder=matrix.choose(root,plan,key)
            folder.mkdir(parents=True)
            seen.append(key)
            return key,dict(status='fail' if len(seen)==2 else 'review',issues=[],review=[])
        with patch('matrix.run_locked',side_effect=fake),patch('metal.capture',side_effect=AssertionError()):
            self.assertEqual(len(matrix.pending(self.out,self.plan,'all')),12)
            window=matrix.batch(self.out,self.plan,'window')
            self.assertEqual(len(window),6)
            self.assertEqual(window[1][1]['status'],'fail')
            self.assertTrue(all(key.endswith('-window') for key in seen))
            self.assertFalse(matrix.batch(self.out,self.plan,'window'))
            self.assertEqual(len(matrix.batch(self.out,self.plan,'full')),6)
            self.assertEqual(seen,list(matrix.CASES))

    def test_partial_batch_stops_without_overwriting(self):
        def interrupted(root,plan,key):
            _,folder=matrix.choose(root,plan,key)
            folder.mkdir(parents=True)
            (folder/'partial').write_text('kept')
            return key,dict(status='incomplete',issues=['partial'])
        with patch('matrix.run_locked',side_effect=interrupted):
            done=matrix.batch(self.out,self.plan,'all')
        self.assertEqual(len(done),1)
        self.assertEqual(len(matrix.pending(self.out,self.plan,'window')),5)
        self.assertEqual((matrix.attempts(self.out,FIRST)[0]/'partial').read_text(),'kept')
        self.assertEqual(matrix.choose(self.out,self.plan,FIRST,True)[1].name,'attempt-0002')

    def test_long_capture_is_not_a_four_run_result(self):
        import endurance
        spec=dict(matrix.CASES['plane-tour-native-full'],pace='default')
        s,e=fixture(self.identity,spec)
        s['one_plus_three_complete']=False
        s['run_config']['loops']=61
        s['long_session']=dict(play_s=3660,wall_s=4260)
        for n in range(5,62):
            s['runs'].append(dict(s['runs'][-1],index=n,run=str(n),from_unix_ms=n*70000,
                                  until_unix_ms=n*70000+60000))
            e['finish'].append(n)
            e['markers'][n]=dict(bridge=[(15,21),(48,26)],min_clearance=[15])
        pair=dict(first=dict(footprint_mib=200),last=dict(footprint_mib=270))
        self.assertEqual(assess(s,e,spec,self.identity)['status'],'incomplete')
        data=endurance.grade(s,e,spec,self.identity,pair)
        self.assertEqual(data['status'],'review')
        self.assertTrue(data['all_lap_timing_gates_met'])
        self.assertIsNone(data['all_four_timing_gates_met'])
        self.assertEqual(data['controlled_s'],3660)
        self.assertEqual(endurance.grade(s,e,spec,self.identity,None)['status'],'incomplete')
        s['runs'][18]['on_glass']=qa_report.timing([20]*3000)
        self.assertEqual(endurance.grade(s,e,spec,self.identity,pair)['status'],'fail')
        e['markers'][61]['bridge'].pop()
        self.assertEqual(endurance.grade(s,e,spec,self.identity,pair)['status'],'incomplete')
        e['markers'][61]['bridge'].append((48,26))
        s['runs'][0]['gameplay_s']=10
        s['runs'][1]['gameplay_s']=10
        self.assertEqual(endurance.grade(s,e,spec,self.identity,pair)['status'],'incomplete')

    def test_long_windows_are_compared_at_matching_distances(self):
        import endurance
        memory=self.out/'memory.csv';samples=self.out/'presented.csv'
        memory.write_text('unix_ms,phys_footprint_bytes,proc_start_abstime\n120,1048576,1\n10120,2097152,1\n')
        rows=['run,start_unix_ms,end_unix_ms,estimated_distance_m,interval_ms']
        for lap,base in [(1,0),(61,10000)]:
            for m in range(0,501,10):
                rows.append(f'{lap},{base+m},{base+m+10},{m},10')
        samples.write_text('\n'.join(rows)+'\n')
        pair=endurance.segment_pair(samples,memory,61)
        self.assertEqual(pair['first']['timing']['count'],30)
        self.assertEqual(pair['last']['timing']['count'],30)
        self.assertEqual(pair['footprint_delta_mib'],1)
        self.assertIsNone(endurance.segment_pair(samples,memory,62))
        samples.write_text('\n'.join(rows[:-11])+'\n')
        self.assertIsNone(endurance.segment_pair(samples,memory,61))

    def test_endurance_preview_does_not_start_app(self):
        import endurance
        new=self.out.parent/'hour'
        options=endurance.options(self.plan,FIRST,new,62)
        with patch('metal.capture',side_effect=AssertionError()):
            _,command,metadata=metal.target(options,new)
        self.assertFalse(new.exists())
        self.assertEqual(metadata['loops'],62)
        self.assertEqual(metadata['quality'],'native')
        self.assertNotIn('-altRecord',command)
        self.assertEqual(options.expected_identity,self.plan['identity'])
        self.assertTrue(options.launchservices)
        self.assertGreater(options.timeout,3600)

    def test_review_does_not_average_or_hide_failed_repeat(self):
        s,e=fixture(self.identity,self.spec)
        self.assertTrue(assess(s,e,self.spec,self.identity)['all_four_timing_gates_met'])
        s['runs'][2]['on_glass']=qa_report.timing([19]*3200)
        out=assess(s,e,self.spec,self.identity)
        self.assertFalse(out['all_four_timing_gates_met'])
        self.assertEqual(out['status'],'fail')
        s['runs'].pop()
        self.assertEqual(assess(s,e,self.spec,self.identity)['status'],'incomplete')

    def test_mixed_or_missing_conditions(self):
        for mutation in ['output','hash','input','finish','recorded','render','mode','route','upscaler']:
            spec=dict(matrix.CASES['plane-tour-scaled-full'],pace='default')
            s,e=fixture(self.identity,spec)
            self.assertEqual(assess(s,e,spec,self.identity)['status'],'review')
            if mutation=='output': s['runs'][0]['internal_pixels']=[[3024,1964]]
            if mutation=='hash': s['run_config']['preflight_sha256']='fake'
            if mutation=='input': s['runs'][3]['input']=['keys','tour']
            if mutation=='finish': e['finish']=[1,2,4]
            if mutation=='recorded': e['recorded']=True
            if mutation=='render': del e['pipeline']
            if mutation=='mode': e['build']['mode']='Windowed'
            if mutation=='route': s['runs'][1]['sport']='2'
            if mutation=='upscaler': e['upscaler']=''
            self.assertEqual(assess(s,e,spec,self.identity)['status'],'incomplete',mutation)

    def test_each_repeat_reaches_the_expected_stressor(self):
        for name in ('bike-tour','plane-tour'):
            spec=dict(matrix.CASES[name+'-native-window'],pace='default')
            s,e=fixture(self.identity,spec)
            self.assertTrue(assess(s,e,spec,self.identity)['all_four_timing_gates_met'])
            e['markers'][4].clear()
            self.assertEqual(assess(s,e,spec,self.identity)['status'],'incomplete')
            s,e=fixture(self.identity,spec)
            if name=='bike-tour':
                e['survey']=['bike 903.9 m earth']
            else:
                e['markers'][3]['min_clearance']=[-1]
            self.assertEqual(assess(s,e,spec,self.identity)['status'],'incomplete')

    def test_new_bike_survey_requires_tour_and_wood_for_performance(self):
        spec=dict(matrix.CASES['bike-tour-native-window'],pace='default')
        s,e=fixture(self.identity,spec)
        for route in ('deck','deck tour=True','deck tour=False','earth tour=True','deck tour=True extra'):
            e['survey']=['bike 903.9 m '+route]
            out=assess(s,e,spec,self.identity)
            self.assertEqual('wrong_or_unverified_bike_branch' in out['issues'],
                             route not in ('deck','deck tour=True'))
            self.assertIn('initial_presentation_may_have_been_missed',out['review'])
        e['survey']=['bike 903.9 m deck tour=True']
        s['runs'][0]['input']=['pilot']
        self.assertIn('missing_or_wrong_segment_route_or_controls',assess(s,e,spec,self.identity)['issues'])

    def test_real_tour_markers_where_available(self):
        data=[('0.1.10/moss-a','deck'), ('0.1.10/berm-a','earth'), ('0.1.9/arch-c','plane')]
        for name,kind in data:
            p=ROOT/'Evidence'/name/'events.tsv'
            if not p.exists():
                self.skipTest('historical captures unavailable')
            e=player_events(p)
            m=e['markers'][1]
            if kind=='plane':
                self.assertEqual(m['bridge'],[(15.48,21.4),(48.64,26.4)])
                self.assertEqual(m['min_clearance'],[15.1])
            else:
                self.assertTrue(e['survey'][0].endswith(kind))
                self.assertEqual(bool(m['deck']),kind=='deck')

    def test_only_first_label_at_zero_is_reviewable(self):
        p=self.out/'frames.csv'
        row={'input':['keys','pilot'],'from_unix_ms':1,'gameplay_rows':2}
        for first,other,valid in [('0','pilot',True),('0.001','pilot',False),('0','keys',False)]:
            p.write_text(f'run,phase,unix_ms,distance_m,input\n1,play,1,{first},keys\n1,play,2,1,{other}\n')
            self.assertEqual(first_frame_label(p,self.spec,row),valid)

    def test_occlusion_not_equivalent_to_loss_of_focus(self):
        _,e=fixture(self.identity,self.spec)
        initial=e['window'][0][1]
        e['window']+=[(1000,dict(initial,active=0,focus=0)),(2000,dict(initial,exposed=0,thermal=2)),
                      (3000,dict(initial,found=0,lowPower=1))]
        c=conditions(e,0,4000)
        self.assertEqual([c[k] for k in ('observed_unfocused_s','observed_hidden_s','window_unknown_s',
                        'observed_low_power_s','thermal_max')],[1,1,1,1,2])

    def test_long_standstill_preserves_all_events_without_quadratic_report(self):
        stalls=[{'estimated_distance_m':42.0} for _ in range(1200)]
        previous=dict(sport='0',index=1,stalls=stalls)
        repeated=dict(sport='0',index=2,stalls=stalls)
        nearby=qa_report.repeat_candidates([previous,repeated])
        self.assertEqual(len(nearby),1200)
        self.assertTrue(all(a['nearby_prior_events']==1200 for a in nearby))

    def test_old_stalls_preserve_unknown_window(self):
        root=ROOT/'Evidence/QA/0.1.2-ls'
        file=root/'summary-review-1.json'
        if not file.is_file():self.skipTest('historical capture unavailable')
        row=json.loads(file.read_text())['runs'][0]
        out=review_run(row,player_events(root/'events.tsv'))
        self.assertEqual(len(out['stalls']),len(row['stalls']))
        self.assertGreater(len(out['stalls']),0)
        self.assertTrue(all(r['conditions']['window_unknown_s']>0 for r in out['stalls']))
        self.assertTrue(any(r['focus_nearby'] for r in out['stalls']))

    def test_adopt_preserves_reference_and_detects_drift(self):
        source=self.root/'Evidence/QA/source'
        source.mkdir()
        summary,events=fixture(self.identity,self.spec)
        metal.write_json(source/'capture.json',summary['run_config'])
        metal.write_json(source/'summary.json',summary)
        for name in (*matrix.RAW,'presented.csv'):
            (source/name).write_text('fixture')
        with patch('matrix.player_events',return_value=events):
            matrix.adopt(self.out,self.plan,FIRST,source)
            with self.assertRaises(ValueError):matrix.adopt(self.out,self.plan,FIRST,source)
            got=matrix.report(self.out,self.plan)
            self.assertEqual(got['timing_groups_meeting_1_plus_3'],1)
            (source/'frames.csv').write_text('changed fixture')
            self.assertEqual(matrix.report(self.out,self.plan)['timing_groups_meeting_1_plus_3'],0)

    def test_previous_single_runs_cannot_qualify_as_four(self):
        for name,passing in [('0.1.3-swap2',True),('0.1.3-software',False)]:
            path=ROOT/'Evidence/QA'/name
            if not (path/'summary.json').is_file():
                self.skipTest('historical capture unavailable')
            summary=json.loads((path/'summary.json').read_text())
            result=review_run(summary['runs'][0],player_events(path/'events.tsv'))
            self.assertEqual(timing_ok(result),passing)
            self.assertEqual(assess(summary,player_events(path/'events.tsv'),self.spec,self.identity)['status'],'incomplete')


if __name__=='__main__':
    unittest.main(verbosity=2)
