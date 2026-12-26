"""Synthetic analyst fixtures. These numbers never count as a gameplay test."""
import sys
sys.dont_write_bytecode = True
import csv
from datetime import datetime, timezone
import gzip
from io import StringIO
import json
import tempfile
from pathlib import Path
import unittest
from unittest.mock import patch

from qa_report import Frame, timing, continuity, evaluate_span, repeat_candidates, read_gameplay, analyze, long_session, launch_timing
from crosscheck import aggregate_check
from metal import target, resource_usage, gated_process, LaunchedProcess
import os
import subprocess as sp
from types import SimpleNamespace

QA_TEMP = Path(__file__).resolve().parents[2]/'.work/QA'
QA_TEMP.mkdir(exist_ok=True, parents=True)


def game_frame(i, width=1920, height=1080):
    return {'frame':i, 'unix_ms':i*16.667, 'realtime_s':i/60, 'dt_ms':16.667,
            'sport':'rally', 'distance_m':i*0.5, 'speed_mps':30, 'input':'script',
            'run':1, 'phase':'play', 'output_w':str(width), 'output_h':str(height),
            'internal_w':str(width), 'internal_h':str(height)}


def metal_frames(timings):
    frames=[]
    start,tick = 0,0
    for n,dt in enumerate(timings):
        duration = round(dt*1000)
        frames.append(Frame(start,start+dt,dt,tick,tick+duration-1,1,n,3.1,0))
        tick += duration
        start+=dt
    return frames


def evaluate(frames,rows=None,extra_layer=False, quality='native', width=1920):
    rows = rows if rows is not None else [game_frame(i) for i in range(10,355)]
    samples = [dict(start_ms=0,end_ms=100000,size=[width,1080])]
    layers = {1:frames}
    if extra_layer:
        layers[2]=frames
    return evaluate_span(rows,1,dict(quality=quality,fullscreen=False),layers,
                         {1:samples},samples,[(1000,4096),(2500,8192)],csv.writer(StringIO()))


class AnalyzerTests(unittest.TestCase):
    @unittest.skipUnless(sys.platform=='darwin', 'macOS kqueue')
    def test_nonblocking_pid_watch_preserves_exit_status(self):
        with sp.Popen(['/bin/sh','-c','read go; exit 13'],stdin=sp.PIPE) as child:
            observed = LaunchedProcess(child.pid)
            self.assertIsNone(observed.poll())
            child.stdin.close()
            self.assertEqual(observed.wait(1),13)
            self.assertEqual(observed.poll(),13)
            self.assertEqual(child.wait(1),13)

    def test_launchservices_does_not_claim_first_frame(self):
        m={'launch_method':'launchservices','start_unix_ms':0,
           'monitor':{'filter_before_exec':True}}
        startup=launch_timing(m,[],{1:metal_frames([16.666])})
        self.assertFalse(startup['filter_before_exec'])
        self.assertIn('missing',startup['scope'])

    def test_uniform(self):
        result = evaluate(metal_frames([16.66667]*380))
        self.assertEqual(result['status'],'pass')
        self.assertAlmostEqual(result['on_glass']['fps'],60,places=4)
        self.assertIn('worst_5s',result)

    def test_zero_duration_not_counted_in_fps(self):
        ticks=metal_frames([16.66667]*200+[0]+[16.66667]*180)
        result=evaluate([f._replace(detached=1) for f in ticks])
        self.assertEqual(len(result['zero_width_events']),1)
        self.assertEqual(result['detached_flag_count'],result['on_glass']['count'])
        self.assertAlmostEqual(result['on_glass']['fps'],60,places=4)
        self.assertEqual(result['status'],'pass')

    def test_zero_width_in_system_aggregate_and_missing_stall(self):
        with tempfile.TemporaryDirectory(dir=QA_TEMP) as tmp:
            root=Path(tmp)
            included=metal_frames([16,0,16,84])
            count={'Count':3,'Min (ms)':0,'Max (ms)':16,'Total (ms)':32}
            stat={'Frame-On-Glass Interval Stats':count,
                  'Start Date':'synthetic-start','End Date':'synthetic-end',
                  'Start Mach Continuous Time':0,'End Mach Continuous Time':32000,
                  'Presented Frame Stats':{'On-GPU Walltime Stats':{'Count':3}},
                  'Skipped Frame Stats':{'On-GPU Walltime Stats':{'Count':0}}}
            row={'PID':42,'Layers':[{'Performance Stats':stat}]}
            path=root/'metal.jsonstream'
            path.write_text(json.dumps(row))
            result=aggregate_check(root,{'pid':42},included)
            self.assertEqual((result['matched'],result['verified_zero_width']),(1,1))
            stat['End Mach Continuous Time']=120000
            path.write_text(json.dumps(row))
            result=aggregate_check(root,{'pid':42},included)
            self.assertEqual(result['matched'],0)
            event=result['mismatches'][0]['possible_omission_retained_in_raw'][0]
            self.assertEqual(event['ms'],84)
            with self.assertRaises(ValueError):
                aggregate_check(root,{'pid':43},included)

    def test_missing_frame_not_treated_as_good(self):
        incomplete = metal_frames([16.667]*380)
        incomplete.pop(105)
        self.assertEqual(len(continuity(incomplete)),1)
        result = evaluate(incomplete)
        self.assertEqual(result['status'],'incomplete')
        self.assertIn('missing_or_discontinuous_ticks',result['issues'])
        self.assertTrue(result['on_glass']['thresholds_met'])

    def test_empty_or_ambiguous_is_unknown(self):
        for f, multi in (([],False),(metal_frames([16.6667]*380),True)):
            result = evaluate(f,extra_layer=multi)
            self.assertEqual(result['status'],'incomplete')
            self.assertIsNone(result['on_glass'])
            self.assertIsNotNone(result['engine_only'])

    def test_low_fps_and_percentile_edges(self):
        self.assertFalse(timing([17.25]*500)['thresholds_met'])
        self.assertTrue(timing([16]*94+[18.5]+[25]*4+[50])['thresholds_met'])
        self.assertFalse(timing([16]*94+[18.5001]*6)['thresholds_met'])
        self.assertEqual(timing([16]*99+[50])['ge50ms'],1)
        self.assertEqual(timing([16]*99+[49.999])['ge50ms'],0)
        self.assertTrue(timing([16]*98+[33.5,34])['thresholds_met'])
        self.assertFalse(timing([16]*98+[33.50001,34])['thresholds_met'])
        self.assertIsNone(timing([]))

    def test_crossing_stall_at_start_included(self):
        f=metal_frames([16.66667]*8+[51.0]+[16.66667]*380)
        result=evaluate(f)
        self.assertEqual(result['status'],'review')
        self.assertEqual(result['on_glass']['ge50ms'],1)
        self.assertTrue(result['stalls'][0]['crossing_segment_edge'])

    def test_repeated_stalls_are_flagged(self):
        a = evaluate(metal_frames([16.67]*50+[55]+[16.67]*360))
        b = evaluate(metal_frames([16.67]*57+[55]+[16.67]*360))
        c = evaluate(metal_frames([16.67]*150+[55]+[16.67]*250))
        b['index']=2
        c['index']=3
        self.assertEqual([s['indices'] for s in repeat_candidates([a,b,c])],[[1,2]])

    def test_game_size_mismatch(self):
        f=metal_frames([16.66667]*380)
        self.assertEqual(evaluate(f,width=3840)['status'],'incomplete')
        self.assertIn('reported_and_actual_resolution_differ',
                      evaluate(f,[game_frame(i,1880) for i in range(10,350)])['issues'])
        self.assertIn('scaled_not_lower_than_output',evaluate(f,quality='scaled')['issues'])
        rows=[dict(game_frame(i),internal_w='1280',internal_h='720') for i in range(10,350)]
        self.assertEqual(evaluate(f,rows,quality='scaled')['status'],'pass')
        self.assertIn('unexpected_internal_resolution',evaluate(f,rows)['issues'])

    def test_no_trimming_when_stream_stops(self):
        self.assertIn('partial_metal_coverage', evaluate(metal_frames([16.67]*300))['issues'])
        self.assertIn('partial_metal_coverage', evaluate(metal_frames([16.67]*380)[15:])['issues'])

    def test_csv_segments(self):
        with tempfile.TemporaryDirectory(dir=QA_TEMP) as tmp:
            dst=Path(tmp)/'frames.csv'
            with dst.open('w') as f:
                w = csv.DictWriter(f,fieldnames=game_frame(1).keys())
                w.writeheader()
                for n in range(100):
                    r=game_frame(n)
                    r['run']=n//25
                    if n%25 in [0,1,24]:
                        r['phase']='results'
                    w.writerow(r)
            spans,total=read_gameplay(dst)
            self.assertEqual(total,100)
            self.assertEqual([len(x['rows']) for x in spans],[22,22,22,22])

    def test_mismatched_lab_is_not_rally(self):
        rows=[dict(game_frame(i),sport='6') for i in range(10,3720)]
        samples=[{'size':[1920,1080],'start_ms':0,'end_ms':100000}]
        result=evaluate_span(rows,1,dict(path='rally',quality='native',fullscreen=False),
                            {1:metal_frames([16.667]*5000)},{1:samples},samples,
                            [(2000,8192),(32000,16384)],csv.writer(StringIO()))
        self.assertEqual(result['status'],'incomplete')
        self.assertIn('actual_sport_does_not_match_requested_path',result['issues'])

    def test_stop_boundary_and_out_of_order(self):
        samples=[dict(start_ms=0,end_ms=10000,size=[1920,1080])]
        rows=[dict(game_frame(i),sport='6') for i in range(2,100)]
        frames=metal_frames([16.667]*100+[95]+[16.667]*5)
        meta=dict(path='lab',quality='native',fullscreen=False)
        result=evaluate_span(rows,1,meta,{1:frames},{1:samples},samples,
               [(1000,8192)],csv.writer(StringIO()),{'exit_phase':'result','exit_ms':1760})
        self.assertEqual(result['on_glass']['ge50ms'],1)
        self.assertEqual(result['stalls'][0]['duration_ms'],95)
        result=evaluate_span(rows,2,meta,{1:frames},{1:samples},samples,
               [(1000,8192)],csv.writer(StringIO()),{'exit_phase':'lost'})
        self.assertIn('no_result_transition_after_controlled_run',result['issues'])
        self.assertIn('run_index_not_1_based_in_order',result['issues'])

    def test_launch_not_assumed(self):
        info=launch_timing({'start_unix_ms':1000},[],{})
        self.assertFalse(info['filter_before_exec'])
        self.assertIsNone(info['to_first_observed_metal_ms'])
        self.assertIsNone(info['to_first_play_ms'])

    @unittest.skipUnless(sys.platform=='darwin','requires macOS')
    def test_gate_preserves_pid_and_arguments_without_starting_game(self):
        with tempfile.TemporaryDirectory(dir=QA_TEMP) as tmp:
            path=Path(tmp)/'spaces test.txt'
            code='from pathlib import Path;import sys,os;Path(sys.argv[1]).write_text(str(os.getpid()))'
            with gated_process([sys.executable,'-B','-c',code,str(path)],dict(os.environ)) as proc:
                self.assertFalse(path.exists())
                proc.communicate(b'go\n',timeout=5)
                self.assertEqual(int(path.read_text()),proc.pid)

    def test_cli_arguments(self):
        with tempfile.TemporaryDirectory(dir=QA_TEMP) as tmp, patch('metal.verify_app') as verify:
            tmp=Path(tmp)
            app=tmp/'ALTITUDE.app'
            verify.side_effect=lambda path: (path, {'app_sha256':'0'*64})
            args=SimpleNamespace(action='run',app=app,path='rally',loops=4,quality='native',fullscreen=False)
            _,cmd,_=target(args,tmp)
            self.assertEqual(cmd[1:], ['-altRun','rally','-altOut',str(tmp),'-altLoops','4',
                '-altQuality','native','-screen-width','1920','-screen-height','1080',
                '-screen-fullscreen','0','-logFile',str(tmp/'player.log')])
            args.path='manual'
            args.fullscreen=True
            _,cmd,meta=target(args,tmp)
            self.assertNotIn('-altRun',cmd)
            self.assertNotIn('-altLoops',cmd)
            self.assertNotIn('-screen-width',cmd)
            self.assertIsNone(meta['loops'])
            args.pace='swap2'
            _,cmd,meta=target(args,tmp)
            self.assertEqual(cmd[cmd.index('-altPace')+1],meta['pace'])

    def test_suit_arguments_match_player_course_name(self):
        from qa_report import SPORTS
        with patch('metal.verify_app') as verify:
            verify.side_effect=lambda path: (path,{'app_sha256':'0'*64})
            for name in ('wings','wing'):
                args=SimpleNamespace(action='run',app=QA_TEMP/'ALTITUDE.app',path=name,loops=1,
                                     quality='native',fullscreen=False)
                _,cmd,meta=target(args,QA_TEMP/'capture')
                self.assertEqual(cmd[cmd.index('-altRun')+1],'wing')
                self.assertIn('4',SPORTS[meta['path']])

    def test_phone_session_explicit_manual_and_guest_only(self):
        with patch('metal.verify_app') as verify:
            verify.side_effect=lambda path: (path, {'app_sha256':'0'*64,'product_version':path.parent.name})
            dest=QA_TEMP/'no capture'
            app=QA_TEMP/'0.1.21'/'ALTITUDE.app'
            args=SimpleNamespace(action='run',app=app,path='manual',loops=4,quality='native',fullscreen=False)
            _,cmd,meta=target(args,dest)
            self.assertFalse(meta.get('phone_session',False))
            self.assertNotIn('-altGuest',cmd)
            self.assertNotIn('-altRecord',cmd)
            args.phone_session=True
            _,cmd,meta=target(args,dest)
            self.assertTrue(meta.get('phone_session',False))
            for opt in ('-altGuest','-altRecord'):
                self.assertEqual(cmd.count(opt),1)
                self.assertEqual(cmd[cmd.index(opt)+1],'1')
            for opt in ('-altRun','-altLoops','-altGrid','-altFilm','-altShots','-altUI'):
                self.assertNotIn(opt,cmd)
            args.path='rally'
            with self.assertRaises(ValueError):
                target(args,dest)
            args.path='manual'
            args.app=QA_TEMP/'0.1.13'/'ALTITUDE.app'
            with self.assertRaises(ValueError):
                target(args,dest)

    def test_long_session_with_menu(self):
        def segment(lo,hi):
            return dict(from_unix_ms=lo,until_unix_ms=hi,gameplay_s=(hi-lo)/1000,
                        sport='rally',issues=[])
        frames=metal_frames([16.7]*100)
        tail=[r._replace(start_ms=r.start_ms+1700000,end_ms=r.end_ms+1700000) for r in frames]
        intervals={1:frames+tail}
        mem=[(n*60000,(n+20)*1024**2) for n in range(31)]
        self.assertIsNone(long_session([segment(0,1799999)],intervals,mem))
        result=long_session([segment(0,200000),segment(400000,1800000)],intervals,mem)
        self.assertEqual(result['first_5m']['controlled_s'],200)
        self.assertEqual(result['last_5m']['controlled_s'],300)
        self.assertEqual(result['first_5m']['memory_median_mib'],22)
        self.assertEqual(len(result['each_minute_median_mib']),30)
        self.assertEqual(result['last_5m']['timing']['count'],100)

    def test_complete_fixture_and_missing_log(self):
        with tempfile.TemporaryDirectory(dir=QA_TEMP) as tmp:
            root=Path(tmp)
            info={'power':'AC Power','displays':[{'builtin':1,'mode_px':[3024,1964]}]}
            meta={'kind':'player','exit':0,'pid':88,'before':info,'after':info,
                  'monitor':{'finished':True,'filter_before_exec':True},'timebase':[1000,1],'quality':'native',
                  'path':'rally','loops':4,'fullscreen':False}
            t0=1700000000
            meta['start_unix_ms']=t0*1000-1100
            (root/'capture.json').write_text(json.dumps(meta))
            def stamp(delta):
                return datetime.fromtimestamp(t0+delta,timezone.utc)
            with gzip.open(root/'events.ndjson.gz','wt') as gz:
                for f in metal_frames([16.667]*500):
                    tick=f.end_tick+1
                    data={'processID':88, 'signpostID':1,'signpostName':'OnGlassDrawableInterval',
                          'timestamp':stamp(tick/1e6).strftime('%Y-%m-%d %H:%M:%S.%f%z'),
                          'machTimestamp':tick,'eventMessage':f'Drawable ID = {f.drawable}\nbegin_time#{f.begin_tick}\nend_time#{f.end_tick}'}
                    gz.write(json.dumps(data)+'\n')
            stream={'PID':88,'Layers':[{'Configuration':{'Width (pixels)':1920,'Height (pixels)':1080},
                    'Performance Stats':{'Start Date':stamp(0).isoformat(),'End Date':stamp(9).isoformat()}}]}
            (root/'metal.jsonstream').write_text(json.dumps(stream,indent=2))
            with (root/'memory.csv').open('w') as f:
                w=csv.writer(f)
                w.writerow(['unix_ms','phys_footprint_bytes'])
                for i in range(10):
                    w.writerow([(t0+i)*1000,8192])
            with (root/'frames.csv').open('w') as f:
                w=csv.DictWriter(f,fieldnames=game_frame(1).keys())
                w.writeheader()
                for n in range(440):
                    r=game_frame(n)
                    r['unix_ms']+=t0*1000+5
                    r['run']=1+n//110
                    if n%110==0:r['phase']='countdown'
                    if n%110==109:r['phase']='result'
                    w.writerow(r)
            data=analyze(root)
            self.assertEqual(data['status'],'review')
            self.assertIn('rally_outside_60_to_90_seconds',data['runs'][0]['warnings'])
            self.assertTrue(all(r['on_glass']['thresholds_met'] for r in data['runs']))
            self.assertEqual([r['attempt'] for r in data['runs']],['first']+['repeat']*3)
            self.assertTrue(data['one_plus_three_complete'])
            self.assertAlmostEqual(data['startup']['to_first_observed_metal_ms'],1100,places=2)
            self.assertAlmostEqual(data['startup']['to_first_logged_frame_ms'],1105,places=2)
            self.assertAlmostEqual(data['startup']['to_first_play_ms'],1121.667,places=2)
            self.assertAlmostEqual(data['runs'][1]['previous_exit_to_control_ms'],33.334,places=2)
            self.assertTrue((root/'presented.csv').exists())
            meta['pid']=999
            (root/'capture.json').write_text(json.dumps(meta))
            self.assertEqual(analyze(root)['status'],'incomplete')
            self.assertTrue((root/'summary-review-1.json').exists())
            self.assertEqual(json.loads((root/'summary.json').read_text())['status'],'review')

    @unittest.skipUnless(sys.platform=='darwin','requires macOS')
    def test_valid_memory_self(self):
        usage = resource_usage(os.getpid())
        self.assertGreater(min(usage),0)

if __name__=='__main__':
    unittest.main(verbosity=2)
