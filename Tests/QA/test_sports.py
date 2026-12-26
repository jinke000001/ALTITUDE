"""Read-only game-log analyzer, isolated fabricated fixtures under Evidence/QA."""
import csv
import json
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

import sports as qa

TEMP=qa.STORE/'QA'
LIVE=qa.STORE


def artificial(root,ids=(0,1,2,3,4),laps=3,source='keys',length=24,long_runs=()):
    """Impossible shortened courses deliberately exercise boundaries, not gameplay."""
    root.mkdir(parents=True)
    manifest=root.parent/'app.sha256'
    if not manifest.exists():
        manifest.write_text(''.join(('f'*64)+'  /test/Builds/'+root.parent.name+
            '/ALTITUDE.app/Contents/'+name+'\n' for name in ('Info.plist','MacOS/ALTITUDE')))
    frames=['frame,realtime_s,run,sport,input,phase,distance_m,speed_mps']
    events=['frame\trun\ttype\tvalue',f'0\t1\tbuild\t{root.parent.name} / test / test / test / Metal / native / 1920x1080 / screen / Windowed']
    axes=['run,tick,source,steer,throttle,brake,pitch,applied,s_m,offset_m,speed_mps,impact,digital,resets,clear,sport,frame,sector']
    n=frame=0
    def ev(kind,description):
        events.append(f'{frame}\t{n}\t{kind}\t{description}')
    for sport in ids:
        for lap in range(laps):
            n+=1
            full=n in long_runs
            kind='auto' if source in qa.GENERATED else 'retry' if lap and full==((n-1) in long_runs) else 'start'
            ev('begin',f'sport={sport} mode=timed source={source} kind={kind}')
            ev('phase',f'play {sport}')
            sector=0
            marks=[]
            for i in range(length):
                frame+=1
                d=(14560 if full else 1790)*(i+1)/length
                t=(i+1)/120
                if sector<2 and d>=([4400,8800] if full else [564,1162])[sector]:
                    sector+=1
                    marks.append(t)
                    ev('split',f'n={sector} tick={i+1} time={t:.4f} score={t:.4f}')
                axes.append(f'{n},{i},{source},0,1,0,0,0,{d:.6f},0,25,0,1,0,0,{sport},{frame},{sector}')
                phase='play' if i+1<length else 'result'
                frames.append(f'{frame},{frame/120:.3f},{n},{sport},{source},{phase},{d:.6f},25')
            ev('phase',f'result {sport}')
            ev('finish',f'sport={sport} hits=0 reset=0 time={t:.3f} penalty=0 score={t:.3f} splits={marks[0]:.2f}/{marks[1]:.2f} exit=90')
    for name,lines in [('axes.csv',axes),('frames.csv',frames),('events.tsv',events)]:
        (root/name).write_text('\n'.join(lines)+'\n')


class SportsCases(unittest.TestCase):
    def test_observed_length_choices(self):
        self.assertEqual(set(qa.route_choices((0,1,45))),{0,1,2,3,4})
        self.assertEqual(set(qa.route_choices((0,1,44))),{0,1,2,3})
        for patch in range(41,44):
            self.assertEqual(set(qa.route_choices((0,1,patch))),{0,1,3})
        for patch in range(33,41):
            with self.subTest(release=patch):
                self.assertEqual(set(qa.route_choices((0,1,patch))),{0} if patch<37 else {0,1})

    def test_west_revision_is_exclusive_to_bike_long(self):
        for sport in range(5):
            for full in (True,False):
                root=qa.STORE/'0.1.54'/f'trail-{sport}-{full}'
                artificial(root,ids=(sport,),laps=1,source='pilot')
                log=root/'events.tsv'
                body=log.read_text()
                expected=6 if sport==0 else 4 if sport==2 and full else 3
                for rules in (3,4,6):
                    log.write_text(body.replace('kind=auto',f'kind=auto profile=test rules={rules} full={full}'))
                    problems=qa.parse_session(root,'0.1.54')['menu_problems']
                    self.assertEqual('unexpected_score_rules' in problems,rules!=expected,(sport,full,rules))

    def setUp(self):
        TEMP.mkdir(parents=True,exist_ok=True)
        work=tempfile.TemporaryDirectory(dir=TEMP)
        self.addCleanup(work.cleanup)
        sub=patch.object(qa,'STORE',Path(work.name)/'Evidence')
        sub.start();self.addCleanup(sub.stop)
        self.root=qa.STORE/'0.1.13'/'example'

    def study(self):
        return qa.study(['0.1.13/example'])

    def test_full_coverage_is_still_only_review(self):
        artificial(self.root)
        result=self.study()
        self.assertEqual(result['status'],'review')
        self.assertFalse(result['physical_iphone_verified'])
        for sport in result['sports'].values():
            self.assertEqual(sport['live_label_completions'],3)
            self.assertEqual(sport['explicit_retries_completed'],2)
        self.assertIn('no_marked_drift_window',result['review'])

    def test_generated_input_does_not_count_as_player(self):
        artificial(self.root,source='pilot')
        s=self.study()
        self.assertEqual(s['status'],'incomplete')
        self.assertIn('generated_input',s['review'])
        self.assertEqual(s['sports']['plane']['other_completions'],3)

    def test_challenge_counts_separate_free_and_mixed_sources(self):
        artificial(self.root)
        log=self.root/'events.tsv'
        log.write_text(log.read_text().replace('sport=4 mode=timed','sport=4 mode=free'))
        result=self.study()
        self.assertFalse(result['challenge']['all_five_timed_in_one_session'])
        self.assertEqual(result['sports']['wings']['free_label_completions'],3)
        self.assertEqual(result['sports']['rally']['timed_label_completions'],3)
        self.assertFalse(result['challenge']['all_five_timed_with_both_turns'])
        self.assertFalse(result['challenge']['all_five_with_record_decision'])
        log.write_text(log.read_text().replace('sport=4 mode=free','sport=4 mode=timed'))
        self.assertTrue(self.study()['challenge']['all_five_timed_in_one_session'])

    def test_phone_to_keys_requires_neutral_barrier(self):
        artificial(self.root,ids=(3,),laps=1)
        events=self.root/'events.tsv'
        body=events.read_text().replace('source=keys','source=motion')
        events.write_text(body.replace('0\t1\tphase\tplay','0\t1\tcontroller\tconnected=True center=True lost=False qr=False motion=True\n0\t1\tphase\tplay'))
        phone=self.root/'phone.csv'
        phone.write_text('index,motion,flags,screen,sport,steer,pitch,throttle,brake\n1,1,3,2,3,0,0,1,0\n')
        for file in ('axes.csv','frames.csv'):
            p=self.root/file
            p.write_text(p.read_text().replace(',keys,',',motion,',5))
        s=self.study()
        self.assertIn('handoff_input_not_cleared',s['issues'])
        p=self.root/'axes.csv'
        entries=p.read_text().splitlines()
        row=entries[6].split(',');row[4]='0';row[14]='1';entries[6]=','.join(row)
        p.write_text('\n'.join(entries)+'\n')
        s=self.study()
        self.assertEqual(s['issues'],[])
        self.assertEqual(s['sports']['plane']['mixed_input_completions'],1)
        self.assertNotIn('phone_only_completions',s['sports']['plane'])
        check,=s['sessions'][0]['runs'][0]['handoff_checks']
        self.assertEqual((check['at_tick'],check['from'],check['to'],check['neutral']),(5,'motion','keys',True))

    def test_record_distinguishes_one_tick_from_milliseconds(self):
        begin=dict(profile='real',rules='3',kind='start',mode='timed',source='keys')
        finish=dict(previous='73.250',score='73.242',written='True',eligible='True')
        issues=[]
        report=qa.score_record(begin,finish,['keys'],issues,[])
        self.assertEqual(issues,[])
        self.assertEqual((report['previous_ticks'],report['score_ticks']),(8790,8789))
        finish.update(score='73.249')
        qa.score_record(begin,finish,['keys'],issues,[])
        self.assertIn('record_decision_mismatch',issues)
        self.assertIn('record_not_on_timing_grid',issues)

    def test_historical_v3_results_are_not_personal_records(self):
        groups=[('0.1.16',['drift-b','coast-b'],[6009,8486]),('0.1.17',['drift-c1','slope-c1'],[6009,7087])]
        with patch.object(qa,'STORE',LIVE):
            for version,folders,ticks in groups:
                cases=[version+'/'+s for s in folders]
                if not all((LIVE/s/'axes.csv').exists() for s in cases):
                    self.skipTest('No archived monitors')
                result=qa.study(cases)
                self.assertEqual(result['issues'],[])
                for s,t in zip(result['sessions'],ticks):
                    run,=s['runs']
                    self.assertEqual(run['record']['score_ticks'],t)
                    self.assertFalse(run['record']['written'])
                    self.assertFalse(run['record']['eligible'])
                    self.assertFalse(run['has_live_input_labels'])

    def test_no_axes_keeps_visible_result_checks_but_no_credit(self):
        cases=['0.1.18/firn-b','0.1.18/canopy']
        if not all((LIVE/s/'events.tsv').exists() for s in cases):
            self.skipTest('No archived plane tour')
        with patch.object(qa,'STORE',LIVE):
            result=qa.study(cases)
        plane,ride=[s['runs'][0] for s in result['sessions']]
        self.assertFalse(plane['valid_finish'])
        self.assertFalse(plane['record']['eligible'])
        self.assertFalse(plane['record']['written'])
        self.assertFalse(plane['has_live_input_labels'])
        self.assertEqual(plane['player_frames'],3567)
        self.assertAlmostEqual(plane['peak_frame_speed_mps'],48.291,places=3)
        self.assertIn('zero_plane_metric_despite_motion',plane['review'])
        self.assertEqual(ride['bike']['clean_landings'],6)
        self.assertAlmostEqual(ride['bike']['longest_landing_m'],23.48)
        self.assertEqual(ride['record']['score_ticks'],6770)

    def test_bad_split_and_logical_retry(self):
        artificial(self.root,ids=(2,),laps=1)
        p=self.root/'events.tsv'
        p.write_text(p.read_text().replace('kind=start','kind=retry').replace('n=2 tick=','n=2 tick=1'))
        result=self.study()
        self.assertEqual(result['status'],'fail')
        self.assertIn('retry_without_same_previous_sport',result['issues'])
        self.assertIn('split_event_mismatch',result['issues'])
        self.assertIn('sector_tick_mismatch',result['issues'])

    def test_reset_and_input_clear_are_separate(self):
        artificial(self.root,ids=(1,),laps=1)
        p=self.root/'axes.csv'
        rows=p.read_text().splitlines()
        for i in range(7,len(rows)):
            f=rows[i].split(',')
            f[13]='1'
            if i==7:f[14]='1'
            rows[i]=','.join(f)
        p.write_text('\n'.join(rows)+'\n')
        out=self.study()
        self.assertIn('nonzero_input_on_reset',out['issues'])
        self.assertIn('hit_or_reset_counter',out['issues'])

    def test_failing_clock_and_nonforward_end(self):
        artificial(self.root,ids=(4,),laps=1)
        p=self.root/'events.tsv';p.write_text(p.read_text().replace('score=0.200','score=7.200'))
        q=self.root/'axes.csv';q.write_text(q.read_text().replace(',1790.000000,',',0,'))
        s=self.study()
        self.assertIn('finish_or_score_clock',s['issues'])
        self.assertIn('no_net_progress',s['issues'])

    def test_mismatched_axis_frame_and_sport(self):
        artificial(self.root,ids=(2,),laps=1)
        p=self.root/'axes.csv';items=p.read_text().splitlines()
        f=items[1].split(',');f[-2]='99999';f[-3]='3';items[1]=','.join(f)
        p.write_text('\n'.join(items)+'\n')
        s=self.study()
        self.assertIn('axis_sport_mismatch',s['issues'])
        self.assertIn('axis_frame_not_play_or_result',s['issues'])

    def test_paused_posture_is_telemetry_not_a_race_command(self):
        artificial(self.root,ids=(3,),laps=1)
        phone=self.root/'phone.csv'
        header='index,motion,flags,screen,sport,steer,pitch,throttle,brake\n'
        phone.write_text(header+'1,1,3,3,3,.643,-.579,0,0\n')
        report=self.study()
        self.assertNotIn('phone_input_while_inactive',report['issues'])
        self.assertEqual(report['sessions'][0]['phone']['inactive_pose_reports'],1)
        for sample in ('1,1,3,3,3,.643,-.579,1,0','1,1,5,5,3,.643,-.579,0,0'):
            phone.write_text(header+sample+'\n')
            self.assertIn('phone_input_while_inactive',self.study()['issues'])

    def test_lost_phone_and_channel_restart(self):
        artificial(self.root,ids=(3,),laps=1,source='motion')
        p=self.root/'phone.csv'
        p.write_text('index,motion,flags,screen,sport,steer,pitch,throttle,brake\n'
                     '1,1,3,2,3,0,0,1,0\n2,1,5,5,3,0,0,1,0\n1,0,3,2,2,0,0,0,0\n')
        s=self.study()
        self.assertIn('phone_input_while_inactive',s['issues'])
        self.assertEqual(s['highest_observed_phone_switches_in_one_session'],1)
        self.assertEqual(s['sessions'][0]['phone']['sequence_gaps'],0)
        self.assertEqual(s['sessions'][0]['phone']['channel_restarts'],1)

    def test_capture_restart_on_same_transport_is_not_packet_loss(self):
        artificial(self.root,ids=(2,),laps=1,source='touch')
        p=self.root/'phone.csv'
        p.write_text('index,motion,flags,screen,sport,steer,pitch,throttle,brake\n'
                     '1,0,3,2,2,0,0,1,0\n2,0,3,2,2,0,0,1,0\n1,0,3,2,2,0,0,1,0\n')
        s=self.study()
        self.assertNotIn('phone_sample_index_gap',s['issues'])
        self.assertEqual(s['sessions'][0]['phone']['channel_restarts'],1)
        self.assertIn('phone_capture_restarted',s['review'])
        p.write_text(p.read_text()+'4,0,3,2,2,0,0,1,0\n')
        self.assertIn('phone_sample_index_gap',self.study()['issues'])

    def test_same_connection_controls_are_distinct_from_sports_and_restarts(self):
        artificial(self.root,ids=(3,),laps=1)
        p=self.root/'phone.csv'
        header='index,connection,receive_ms,seq,motion,flags,screen,sport,steer,pitch,throttle,brake\n'
        trace=('1,1,2,1,1,3,2,3,0,0,1,0\n2,1,19,2,1,3,3,3,0,0,0,0\n'
               '3,1,719,4,0,1,3,3,0,0,0,0\n4,1,735,5,0,3,2,3,0,0,1,0\n'
               '5,2,876,1,1,1,3,3,0,0,0,0\n6,2,888,2,1,3,2,3,0,0,0,0\n'
               '1,1,1,1,0,1,3,3,0,0,0,0\n2,1,17,2,1,1,3,3,0,0,0,0\n')
        p.write_text(header+trace)
        s=self.study()
        phone=s['sessions'][0]['phone']
        self.assertEqual(phone['channel_restarts'],1)
        self.assertEqual(phone['changes'],0)
        self.assertEqual(phone['connection_changes'],1)
        self.assertEqual(phone['continuous_input_switches'],1)
        self.assertEqual(len(phone['mode_edges']),2)
        edge=phone['mode_edges'][0]
        self.assertEqual((edge['index'],edge['gap_ms'],edge['absent_seq'],edge['neutral']),(3,700,1,True))
        self.assertIn('phone_mode_boundary_over_100ms',s['review'])
        self.assertIn('phone_mode_boundary_sequence_gap',s['review'])
        p.write_text(header+trace.replace('719,4,0,1,3','719,4,0,3,2'))
        self.assertIn('phone_mode_change_not_disarmed',self.study()['issues'])

    def test_phone_transport_is_not_inferred_from_touch(self):
        artificial(self.root,ids=(3,),laps=1,source='touch')
        p=self.root/'events.tsv'
        original=p.read_text()
        (self.root/'phone.csv').write_text('index,motion,flags,screen,sport,steer,pitch,throttle,brake\n1,0,3,2,3,0,0,1,0\n')
        for transport in ('native','web',None):
            event='0\t1\tcontroller\tconnected=True center=True lost=False qr=False motion=False'
            suffix=' transport='+transport if transport else ''
            p.write_text(original.replace('0\t1\tphase\tplay',event+suffix+'\n0\t1\tphase\tplay'))
            run=self.study()['sessions'][0]['runs'][0]
            self.assertEqual(run['phone_transport_steps'],{transport or 'unknown':24})

    def test_keyboard_inspection_does_not_claim_finishes(self):
        case='0.1.24/real-switch'
        if not (LIVE/case/'axes.csv').is_file():
            self.skipTest('No original standalone keyboard capture')
        with patch.object(qa,'STORE',LIVE):
            s=qa.study([case])
        self.assertEqual(s['status'],'incomplete')
        self.assertEqual(s['issues'],[])
        runs=s['sessions'][0]['runs']
        self.assertEqual([r['sport'] for r in runs],[4,3,2,1,0])
        self.assertEqual([r['steps'] for r in runs],[244,294,231,294,502])
        self.assertTrue(all(r['pause_count']==1 and not r['valid_finish'] and
                            r['source_counts']=={'keys':r['steps']} for r in runs))
        self.assertEqual(runs[0]['resume_checks'],[dict(frame=2362,tick=222,clear=True,neutral=True)])
        self.assertEqual(runs[2]['command_ticks'],dict(throttle=48,brake=24))
        self.assertEqual(runs[3]['mode'],'free')

    def test_personal_record_isolation_by_sport_profile_and_rule(self):
        artificial(self.root,ids=(0,2),laps=3)
        p=self.root/'events.tsv'
        updated=[]
        for line in p.read_text().splitlines():
            if '\tbegin\t' in line:
                line+=' profile=real rules='+('3' if 'sport=0' in line else '2')
            elif '\tfinish\t' in line:
                if line.split('\t')[1] in ('1','4'):
                    line+=' eligible=True previous=0.000 written=True'
                else:
                    line+=' eligible=True previous=0.200 written=False'
            updated.append(line)
        p.write_text('\n'.join(updated)+'\n')
        study=self.study()
        self.assertEqual(study['issues'],[])
        self.assertEqual([r['record']['written'] for r in study['sessions'][0]['runs']],
                         [True,False,False,True,False,False])
        p.write_text(p.read_text().replace('previous=0.200 written=False','previous=0.201 written=True',1))
        self.assertIn('previous_record_mismatch',self.study()['issues'])

    def lengths(self):
        folder=qa.STORE/'0.1.33'/'rally'
        artificial(folder,ids=(0,),laps=4,length=120,long_runs=(2,3))
        log=folder/'events.tsv'
        result=[]
        for line in log.read_text().splitlines():
            frame,n,kind,value=line.split('\t')
            full=n in ('2','3')
            if kind=='begin':
                if n in ('2','4'):
                    for tag,msg in [('phase','menu 0'),('select','0 timed'),
                                    ('distance-choice','sport=0 full='+str(full))]:
                        result.append('\t'.join((frame,str(int(n)-1),tag,msg)))
                line+=' profile=real rules=3 full='+str(full)
            elif kind=='finish':
                line+=' eligible=True '+('previous=0.000 written=True' if n in ('1','2') else 'previous=1.000 written=False')
            result.append(line)
        log.write_text('\n'.join(result)+'\n')
        return log

    def test_short_and_full_have_independent_timing_and_pbs(self):
        log=self.lengths()
        report=qa.study(['0.1.33/rally'])
        self.assertEqual(report['issues'],[])
        races=report['sessions'][0]['runs']
        self.assertEqual([r['full'] for r in races],[False,True,True,False])
        self.assertEqual([r['record']['written'] for r in races],[True,True,False,False])
        self.assertEqual([r['end_distance_m'] for r in races],[1790,14560,14560,1790])
        log.write_text(log.read_text().replace('previous=1.000 written=False','previous=0.000 written=True',1))
        self.assertIn('previous_record_mismatch',qa.study(['0.1.33/rally'])['issues'])

    def test_length_selection_and_explicit_retry_are_binding(self):
        log=self.lengths()
        text=log.read_text()
        for original,wrong,code in [
            ('distance-choice\tsport=0 full=True','distance-choice\tsport=0 full=False','selected_length_changed'),
            ('kind=retry profile=real rules=3 full=True','kind=retry profile=real rules=3 full=False','retry_changed_length'),
            ('rules=3 full=True','rules=3','invalid_length_marker'),
            ('rules=3 full=True','rules=3 full=0','invalid_length_marker'),
            ('rules=3 full=True','rules=2 full=True','unexpected_score_rules')]:
            log.write_text(text.replace(original,wrong,1))
            self.assertIn(code,qa.study(['0.1.33/rally'])['issues'])

    def test_length_commands_are_neutral_and_menu_only(self):
        log=self.lengths()
        phone=log.with_name('phone.csv')
        header='index,motion,flags,screen,sport,steer,pitch,throttle,brake,action\n'
        phone.write_text(header+'1,1,1,0,0,0,0,0,0,11\n')
        self.assertEqual(qa.study(['0.1.33/rally'])['issues'],[])
        for row in ('1,1,3,0,0,0,0,0,0,11','1,1,1,1,0,0,0,0,0,11',
                    '1,1,1,0,0,.05,0,0,0,11','1,0,1,0,4,0,0,0,0,11'):
            phone.write_text(header+row+'\n')
            self.assertIn('invalid_length_command',qa.study(['0.1.33/rally'])['issues'])

    def test_explicit_window_block_cannot_start_or_resume(self):
        artificial(self.root,ids=(0,),laps=1)
        log=self.root/'events.tsv'
        text=log.read_text()
        for available in (True,False):
            block='0\t1\tplay-window\tblocked\n0\t1\tsuppressed\tok\n'
            if available:
                block+='0\t1\tplay-window\tavailable\n'
            log.write_text(text.replace('0\t1\tbegin\t',block+'0\t1\tbegin\t'))
            result=self.study()
            self.assertEqual('active_while_window_blocked' in result['issues'],not available)
            self.assertEqual(result['sessions'][0]['window']['suppressed'],1)

    def test_diagnostic_seek_cannot_count_as_completed(self):
        artificial(self.root,ids=(0,),laps=1,source='pilot',long_runs=(1,))
        log=self.root/'events.tsv'
        text=log.read_text().replace('kind=auto','kind=auto profile=test rules=3 full=True')
        text=text.replace(' exit=90',' exit=90 eligible=False previous=0 written=False')
        log.write_text(text.replace('0\t1\tbegin\t','0\t1\tseek-metres\t123\n0\t1\tbegin\t'))
        result=self.study()
        self.assertEqual(result['issues'],[])
        self.assertIn('diagnostic_segment_only',result['review'])
        self.assertFalse(result['sessions'][0]['runs'][0]['valid_finish'])

    def test_forbidden_record_writes(self):
        for source,mode,profile in [('pilot','timed','real'),('keys','free','real'),('keys','timed','test')]:
            folder=self.root.parent/(source+'-'+mode+'-'+profile)
            artificial(folder,ids=(2,),laps=1,source=source)
            p=folder/'events.tsv'
            lines=[]
            for line in p.read_text().splitlines():
                if '\tbegin\t' in line:
                    line=line.replace('mode=timed','mode='+mode)+' profile='+profile+' rules=2'
                if '\tfinish\t' in line:
                    line+=' eligible=True previous=0.000 written=True'
                lines.append(line)
            p.write_text('\n'.join(lines)+'\n')
            study=qa.study(['0.1.13/'+folder.name])
            self.assertIn('ineligible_record_write',study['issues'])

    def test_north_gate_fee_after_either_fork(self):
        begin=[dict(sport='1',profile='test',rules='3',mode='timed',full='True')]
        gates=[('ski-gate',f'n={i} inside={i not in (22,47)} post={i==48}') for i in range(1,84)]
        split=[('split','n=1 tick=8400 time=70.0000 score=71.5000 misses=1 posts=0'),
               ('split','n=2 tick=16800 time=140.0000 score=143.0000 misses=2 posts=1')]
        finish=[dict(sport='1',penalty='3.00',score='253.000',time='250.000',
                     splits='71.50/143.00',hits='1',reset='0',misses='2',posts='1')]
        def check():
            issues=[]
            qa.check_finish(finish,begin,gates+split,1,30000,[(16799,3646)],0,{},issues,[])
            return issues
        self.assertEqual(check(),[])
        begin[0]['full']='False'
        self.assertIn('ski_gate_fields',check())
        begin[0]['full']='True'
        split[0]=('split','n=1 tick=8400 time=70.0000 score=70.0000 misses=0 posts=0')
        self.assertIn('ski_cumulative_counts',check())

    def test_fifth_miss_and_post_at_tenth(self):
        # Explicitly fabricated gate events. The dedicated snow test checks geometry separately.
        begin=[dict(sport='1',profile='test',rules='3',mode='timed')]
        gates=[]
        for n in range(1,16):
            d=5.63 if n==5 else -5.35 if n==10 else 0
            gates.append(('ski-gate',f'n={n} offset={d} inside={abs(d)<=5.5} post={n in (5,10)}'))
        splits=[('split','n=1 tick=600 time=5.0000 score=6.5000 misses=1 posts=1'),
                ('split','n=2 tick=1200 time=10.0000 score=11.5000 misses=1 posts=2')]
        finish=[dict(sport='1',penalty='1.50',score='16.500',time='15.000',
                     splits='6.50/11.50',hits='2',reset='1',misses='1',posts='2')]
        def check():
            issues=[]
            qa.check_finish(finish,begin,gates+splits,1,1800,[(599,369),(1199,742)],1,{},issues,[])
            return issues
        self.assertEqual(check(),[])
        splits[0]=('split','n=1 tick=600 time=5.0000 score=5.0000 misses=0 posts=0')
        self.assertIn('ski_cumulative_counts',check())
        self.assertIn('split_event_mismatch',check())
        begin[0]['mode']='free'
        self.assertIn('wrong_penalty',check())
        finish[0].update(splits='5.00/10.00',penalty='0.00',score='15.000')
        splits[:]=[('split','n=1 tick=600 time=5.0000 score=5.0000 misses=1 posts=1'),
                   ('split','n=2 tick=1200 time=10.0000 score=10.0000 misses=1 posts=2')]
        self.assertEqual(check(),[])

    def test_wrong_sport_in_menu_and_residual_after_pause(self):
        artificial(self.root,ids=(2,),laps=1)
        p=self.root/'events.tsv'
        p.write_text(p.read_text().replace('0\t1\tbegin','0\t1\tselect\t1 timed\n0\t1\tbegin')
                     .replace('0\t1\tphase\tplay 2','0\t1\tphase\tplay 2\n'
                              '2\t1\tphase\tpause 2\n3\t1\tphase\tplay 2'))
        result=self.study()
        self.assertIn('selected_sport_or_mode_changed',result['issues'])
        self.assertIn('resume_input_not_cleared',result['issues'])

    def test_markers_without_60_second_motion_window_are_inconclusive(self):
        artificial(self.root,ids=(2,),laps=1,source='motion')
        p=self.root/'events.tsv'
        p.write_text(p.read_text()+'4\t1\tneutral-start\ttick=4\n9\t1\tneutral-end\ttick=9\n')
        self.assertIn('no_eligible_drift_window',self.study()['review'])

    def test_historical_ride_digital_and_analogue(self):
        if not (LIVE/'0.1.13/slope-b/axes.csv').exists() or not (LIVE/'0.1.13/carve-a/axes.csv').exists():
            self.skipTest('No original captures')
        with patch.object(qa,'STORE',LIVE):
            s=qa.study(['0.1.13/carve-a','0.1.13/slope-b'])
        self.assertEqual(s['status'],'incomplete')
        self.assertEqual(s['issues'],[])
        self.assertEqual(s['sports']['bike']['other_completions'],2)
        for i,session in enumerate(s['sessions']):
            run=session['runs'][0]
            self.assertEqual(run['steps'],[6943,7087][i])
            self.assertEqual(run['digital_steps'],run['steps']*i)
            self.assertEqual(run['fractional_input_steps']>0,i==0)
            self.assertEqual(run['steered_both_ways'],True)
            self.assertEqual(run['bike']['forks'],[['deck'],['earth']][i])
            self.assertEqual(run['bike']['clean_landings'],6)
            self.assertEqual(run['bike']['longest_landing_m'],[20.64,20.02][i])
            self.assertEqual(run['timing']['score_s'],[57.858,59.058][i])

    def test_drift_needs_explicit_coverage(self):
        d=dict(source='motion',clear=0,resets=0,steer=.03)
        points=[d]*7200
        marks=[('neutral-start','tick=0'),('neutral-end','tick=7200')]
        self.assertTrue(qa.marked_drift(marks,points)[0]['motion_threshold_met'])
        points[-1]=dict(d,steer=.030001)
        self.assertFalse(qa.marked_drift(marks,points)[0]['motion_threshold_met'])
        self.assertEqual(qa.marked_drift([],points),[])
        points[-1]=dict(d,source='touch')
        self.assertIsNone(qa.marked_drift(marks,points)[0]['motion_threshold_met'])

    def test_duplicate_version_and_alias_protection(self):
        artificial(self.root,ids=(4,),laps=1)
        artificial(qa.STORE/'0.1.14'/'example',ids=(4,),laps=1)
        with self.assertRaises(ValueError):qa.study(['0.1.13/example','0.1.14/example'])
        with self.assertRaises(ValueError):qa.study(['0.1.13/example']*2)
        with self.assertRaises(ValueError):qa.locate('../0.1.13/example')
        alias=self.root.parent/'alias';alias.symlink_to(self.root,target_is_directory=True)
        with self.assertRaises(ValueError):qa.locate('0.1.13/alias')
        fake=self.root/'phone.csv';fake.symlink_to(self.root/'frames.csv')
        with self.assertRaises(ValueError):self.study()

    def test_manual_capture_is_opt_in_guest_only_and_hash_bound(self):
        source=qa.STORE/'0.1.22'/'fixture'
        artificial(source,ids=(0,),laps=1)
        app=qa.identity('0.1.22')
        case='QA/phone-new-0.1.22'
        dest=qa.STORE/case
        dest.parent.mkdir()
        source.rename(dest)
        events=dest/'events.tsv'
        events.write_text(events.read_text().replace('kind=start','kind=start profile=test rules=3')
                          .replace('exit=90','exit=90 eligible=False written=False previous=0.000'))
        capture=dest/'capture.json'
        metadata=dict(product_version='0.1.22',kind='player',path='manual',phone_session=True,
                      bundle_identifier='local.zheyun.altitude',command=['ALTITUDE','-altGuest','1','-altRecord','1'],
                      exit=0,executable_changed=False,manifest_sha256=app['manifest_sha256'],
                      app_sha256=app['declared_app_sha256'],preflight_sha256=app['declared_app_sha256'])
        capture.write_text(json.dumps(metadata))
        self.assertEqual(qa.locate(case),('0.1.22',dest))
        self.assertFalse(qa.study([case])['physical_iphone_verified'])
        for field,value in [('quality','scaled'),('fullscreen',True)]:
            capture.write_text(json.dumps({**metadata,field:value}))
            self.assertIn('manual_quality_or_mode_mismatch',qa.study([case])['issues'])
        for key,val in (('phone_session',False),('path','rally'),('preflight_sha256','a'*64),
                        ('command',['ALTITUDE','-altGuest','1']),('command',['ALTITUDE','-altRecord','1']),
                        ('exit',1),('product_version','../0.1.22'),('executable_changed',True)):
            capture.write_text(json.dumps({**metadata,key:val}))
            with self.subTest(key=key,val=val),self.assertRaises(ValueError):
                qa.locate(case)
        capture.write_text(json.dumps(metadata))
        events.write_text(events.read_text().replace('profile=test','profile=real'))
        self.assertIn('manual_capture_outside_test_profile',qa.study([case])['issues'])

    def test_historical_native_repeat_separates_reference(self):
        if not (LIVE/'0.1.11/wall-4-repeat/axes.csv').exists():
            self.skipTest('No original captures')
        with patch.object(qa,'STORE',LIVE):
            a=qa.repeat('0.1.11/wall-4','0.1.11/wall-4-repeat')
            self.assertTrue(a['byte_identical_axes'])
            self.assertTrue(a['matching_game_samples_and_finish'])
            self.assertTrue(a['replay_selection_differs'])
            self.assertFalse(a['trials'][0]['reference_match'])
            self.assertTrue(a['trials'][1]['reference_match'])
            with self.assertRaises(ValueError):qa.repeat('0.1.11/wall-3','0.1.11/wall-4')
            self.assertEqual(a['trials'][0]['steps'],9569)


if __name__=='__main__':
    unittest.main()
