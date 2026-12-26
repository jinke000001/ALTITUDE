#!/usr/bin/env python3
"""Read only opt-in logs below this project's Evidence. Print a report to stdout."""
import sys
sys.dont_write_bytecode=True
from bisect import bisect_left,bisect_right
from collections import Counter, defaultdict
import argparse
import csv
import hashlib
import json
from pathlib import Path
import math
import re

STORE=Path(__file__).resolve().parents[2]/'Evidence'
FOLDER=re.compile(r'(?:Evidence/)?(\d+\.\d+\.\d+(?:[.-][A-Za-z0-9_-]+)*)/([A-Za-z0-9_-]+)')
PHONE_FOLDER=re.compile(r'(?:Evidence/)?QA/([A-Za-z0-9_-][A-Za-z0-9_.-]{0,100})')
REAL={'keys','motion','touch'}
GENERATED={'pilot','tour','replay'}
NAMES=('rally','ski','bike','plane','wings')
DT=1/120
# Split A / split B / speed trap / finish. EastRoute adds 12,770 m
# before the same final road. Keep historic short runs separate.
RALLY_MARKS={False:(564,1162,1479,1790),True:(4400,8800,14249,14560)}


def safe(path):
    if not path.is_relative_to(STORE) or '..' in path.parts or path.resolve()!=path:
        raise ValueError('Expected unaliased local evidence')
    if path.exists() and not path.is_file():
        raise ValueError('Expected a regular file')
    return path


def locate(case):
    manual=PHONE_FOLDER.fullmatch(case)
    if manual:
        root=STORE/'QA'/manual[1]
        if not root.is_dir() or root.resolve()!=root:
            raise ValueError('Unknown manual capture folder')
        meta=json.loads(safe(root/'capture.json').read_text())
        if not isinstance(meta,dict):
            raise ValueError('Invalid manual capture')
        version=meta.get('product_version')
        command=meta.get('command')
        if (not isinstance(version,str) or not re.fullmatch(r'\d+\.\d+\.\d+(?:[.-][A-Za-z0-9_-]+)*',version)
                or meta.get('kind')!='player' or meta.get('path')!='manual'
                or meta.get('bundle_identifier')!='local.zheyun.altitude'
                or meta.get('phone_session') is not True or meta.get('exit')!=0
                or meta.get('executable_changed') is not False or meta.get('timeout')
                or not isinstance(command,list) or '-altRun' in command
                or any(command.count(k)!=1 or command[command.index(k)+1:command.index(k)+2]!=['1']
                       for k in ('-altGuest','-altRecord'))):
            raise ValueError('Only closed, opt-in guest phone sessions are supported below Evidence/QA')
        fixed=identity(version)
        if (fixed['manifest_sha256']!=meta.get('manifest_sha256')
                or fixed['declared_app_sha256']!=meta.get('preflight_sha256')
                or fixed['declared_app_sha256']!=meta.get('app_sha256')):
            raise ValueError('The guest capture does not match the fixed build')
        return version,root
    match=FOLDER.fullmatch(case)
    if not match:
        raise ValueError('Choose an explicit version/session below Evidence')
    version,name=match.groups()
    parent=STORE/version
    root=parent/name
    if not root.is_dir() or root.resolve()!=root:
        raise ValueError('Unknown evidence folder')
    return version,root


def digest(path):
    h=hashlib.sha256()
    with safe(path).open('rb') as fp:
        for block in iter(lambda:fp.read(1024*1024),b''):
            h.update(block)
    return h.hexdigest()


def identity(version):
    # Hash the file list in exactly the same order as metal.app_hash. Never
    # follow any path in the manifest or read the executable during this audit.
    file=safe(STORE/version/'app.sha256')
    entries={}
    with file.open(encoding='utf-8-sig') as fp:
        for line in fp:
            h,sep,p=line.rstrip('\r\n').partition('  ')
            marker='/Builds/'+version+'/'
            rel=p.split(marker)
            if (not sep or not re.fullmatch('[0-9a-f]{64}',h) or len(rel)!=2
                    or not rel[1].startswith('ALTITUDE.app/Contents/') or rel[1] in entries
                    or '..' in Path(rel[1]).parts or str(Path(rel[1]))!=rel[1]):
                raise ValueError('Inconsistent manifest')
            entries[rel[1]]=bytes.fromhex(h)
    if not {'ALTITUDE.app/Contents/Info.plist','ALTITUDE.app/Contents/MacOS/ALTITUDE'}<=entries.keys():
        raise ValueError('Missing player or plist in manifest')
    d=hashlib.sha256()
    for p in sorted(entries,key=Path):
        d.update(p.encode()+b'\0F'+entries[p])
    return dict(version=version,manifest_sha256=digest(file),declared_app_sha256=d.hexdigest(),
                files=len(entries),provenance='manifest_only_not_executable_verification')


def rows(file,columns):
    file=safe(file)
    with file.open(encoding='utf-8-sig') as f:
        reader=csv.DictReader(f,delimiter='\t' if file.suffix=='.tsv' else ',')
        names=reader.fieldnames or []
        if len(names)!=len(set(names)) or not set(columns.split())<=set(names):
            raise ValueError('Unexpected '+file.name+' header')
        for row in reader:
            if None in row or None in row.values():
                raise ValueError('Malformed '+file.name+' row')
            yield row


def num(value):
    x=float(value)
    if not math.isfinite(x):
        raise ValueError('Non-finite value')
    return x


def fields(line):
    return dict(re.findall(r'([a-zA-Z_]+)=([^\s]+)',line))


def flags(item):
    return [int(item[k]) for k in ('digital','clear')]


def controlled(item):
    x,y,g,b=(num(item[k]) for k in ('steer','pitch','throttle','brake'))
    if not (-1<=x<=1 and -1<=y<=1 and 0<=g<=1 and 0<=b<=1):
        raise ValueError('Out-of-range control')
    return x,y,g,b


def repeat(first,second):
    a,path=locate(first)
    b,other=locate(second)
    if a!=b or path==other:
        raise ValueError('Use separate launches of the same version')
    identity_info=identity(a)
    trials=[]
    for root in (path,other):
        ev=list(rows(root/'events.tsv','run frame type value'))
        def group(key):
            return [e['value'] for e in ev if e['type']==key]
        launch=group('build')
        if len(launch)!=1 or not launch[0].startswith(a+' / '):
            raise ValueError('Missing or inconsistent build')
        if len(group('finish'))!=1 or len(group('replay-check'))!=1:
            raise ValueError('Wait for both replay sessions to finish')
        f=group('finish')[0]
        params=group('replay-open')
        inputs=group('replay')
        if len(params)!=1 or len(inputs)!=1:
            raise ValueError('Missing source selection')
        check=fields(group('replay-check')[0])
        perf=fields(group('replay-perf')[0])
        frames=rows(root/'frames.csv','realtime_s phase')
        first_frame=num(next(frames)['realtime_s'])
        play=[num(x['realtime_s']) for x in frames if x['phase']=='play']
        content=root/'axes.csv'
        commands=hashlib.sha256()
        motion=hashlib.sha256()
        size=0
        for r in rows(content,'run tick source steer pitch throttle brake s_m offset_m speed_mps impact digital resets clear'):
            if r['source']!='replay' or int(r['tick'])!=size:
                raise ValueError('Expected contiguous replay samples')
            commands.update(repr((size,*controlled(r),*flags(r),int(r['resets']))).encode())
            motion.update(repr(tuple(num(r[k]) for k in ('s_m','offset_m','speed_mps','applied','impact'))).encode())
            size+=1
        if not play or not size or check.get('steps')!=f'{size}/{size}':
            raise ValueError('Incomplete replay')
        trials.append(dict(folder=root.name,settings=[*launch,*group('pace'),*group('pipeline')],
              replay_bytes=int(fields(params[0])['bytes']),selector=int(fields(params[0])['selector']),
              controls_sha256=commands.hexdigest(),physics_sha256=motion.hexdigest(),
              startup_s=first_frame,read_ms=num(perf['totalMS']),parse_ms=num(perf['parseMS']),play_frames=len(play),
              steps=size,axes_sha256=digest(content),hit_positions_m=[num(x) for x in group('hit')],
              score_s=num(fields(f)['score']),finish_digest=hashlib.sha256(f.encode()).hexdigest(),
              reference_match=check['same']=='True',reference_first_mismatch=int(check['first'])))
    keys=('settings','steps','controls_sha256','physics_sha256','hit_positions_m','finish_digest')
    if not all(trials[0][k]==trials[1][k] for k in keys[:3]):
        raise ValueError('Build, render settings or actual inputs differ')
    return dict(identity=identity_info,trials=trials,
                matching_game_samples_and_finish=all(trials[0][k]==trials[1][k] for k in keys),
                byte_identical_axes=trials[0]['axes_sha256']==trials[1]['axes_sha256'],
                replay_selection_differs=any(trials[0][k]!=trials[1][k] for k in ('replay_bytes','selector')))


def route_choices(revision):
    if (0,1,33)<=revision<=(0,1,36):return range(1)
    if (0,1,37)<=revision<=(0,1,40):return range(2)
    if (0,1,41)<=revision<=(0,1,43):return (0,1,3)
    return range(5) if revision>=(0,1,45) else range(4)


def parse_session(root,version):
    info={'events':defaultdict(list),'sport_by_run':defaultdict(set),'player_frames':Counter(),
          'input_by_run':defaultdict(set),'frame_phase':{},'phase':defaultdict(list),
          'menu_at_start':{},'resume_frame':defaultdict(list),'controller':[],
          'menu_problems':[],'switches':0,'max_frame_speed':Counter(),
          'flight_recovery_s':flight_recovery_fee(version)}
    builds=[]
    revision=tuple(map(int,re.match(r'(\d+)\.(\d+)\.(\d+)',version).groups()))
    chosen_lengths={}
    window=dict(blocks=0,returns=0,suppressed=0)
    blocked=False
    selected=mode=screen=None
    previous_started=None
    for e in rows(root/'events.tsv','frame run type value'):
        n=int(e['run']); kind=e['type'];value=e['value']
        if kind=='build':
            builds.append(value.split(' / '))
        elif kind=='play-window':
            if value not in ('blocked','available'):
                info['menu_problems'].append('unknown_window_state')
                continue
            blocked=value=='blocked'
            window['blocks' if blocked else 'returns']+=1
        elif kind=='suppressed':
            window['suppressed']+=1
        elif kind=='phase':
            phase,sport=value.split()
            if blocked and phase in ('play','countdown'):
                info['menu_problems'].append('active_while_window_blocked')
            if phase=='play' and screen in ('pause','lost'):
                info['resume_frame'][n].append(int(e['frame']))
            screen=phase
            info['phase'][n].append(phase)
            if phase=='play':
                info['sport_by_run'][n].add(int(sport))
        elif kind=='select':
            # Selection precedes the next run increment and may be tagged with the preceding id.
            if screen!='menu':
                info['menu_problems'].append('select_outside_menu')
            choice=value.split()
            selected=int(choice[0])
            mode=choice[1] if len(choice)>1 else None
        elif kind=='mode':
            if screen!='menu' or value not in ('free','timed'):
                info['menu_problems'].append('mode_change_outside_menu')
            mode=value
        elif kind=='distance-choice':
            choice=fields(value)
            if (screen!='menu' or selected not in route_choices(revision) or choice.get('sport')!=str(selected)
                    or choice.get('full') not in ('True','False')):
                info['menu_problems'].append('invalid_distance_choice')
            else:
                chosen_lengths[selected]=choice['full']
        elif kind in ('seek-metres','partial'):
            info['events'][n].append((kind,value))
        elif kind=='controller':
            c=fields(value)
            current=all(c.get(k)==v for k,v in [('connected','True'),('center','True'),
                    ('lost','False'),('qr','False')])
            channel='motion' if c.get('motion')=='True' else 'touch'
            transport=c.get('transport','unknown')
            if (transport not in ('native','web','none','unknown')
                    or current and (transport=='none' or transport=='web' and channel=='motion')):
                info['menu_problems'].append('controller_transport_conflict')
            info['controller'].append((int(e['frame']),channel if current else None,transport))
        elif kind in ('selectionFailed','launchFailed'):
            info['menu_problems'].append('route_loading_failure')
        elif kind in ('begin','split','finish','hit','reset','replay-check','neutral-start','neutral-end',
                      'fork','takeoff','land','ski-gate','ski-finish','air-gate','wing-gate'):
            info['events'][n].append((kind,value))
            if kind in ('begin','finish'):
                data=fields(value)
                if 'sport' in data:
                    info['sport_by_run'][n].add(int(data['sport']))
                if kind=='begin':
                    sport=int(data['sport'])
                    full=data.get('full')
                    if blocked and data.get('kind')!='auto':
                        info['menu_problems'].append('active_while_window_blocked')
                    if revision>=(0,1,33) or full is not None:
                        if full not in ('True','False'):
                            info['menu_problems'].append('invalid_length_marker')
                        elif full=='True' and sport not in route_choices(revision):
                            info['menu_problems'].append('unavailable_length')
                        expected='3'
                        if sport==0 and revision>=(0,1,47):
                            expected={47:'4',48:'5'}.get(revision[-1],'6')
                        elif sport==2 and full=='True' and revision>=(0,1,54):
                            expected='4'
                        if (0,1,33)<=revision<=(0,1,54) and data.get('rules')!=expected:
                            info['menu_problems'].append('unexpected_score_rules')
                        if chosen_lengths.get(sport,full)!=full and data.get('kind')!='auto':
                            info['menu_problems'].append('selected_length_changed')
                    info['menu_at_start'][n]=(selected,mode)
                    if previous_started is not None and previous_started!=data['sport']:
                        info['switches']+=1
                    previous_started=data['sport']
    if len(builds)!=1 or len(builds[0])!=9 or builds[0][0]!=version or builds[0][4]!='Metal':
        raise ValueError('Unexpected game version or graphics API')
    info['quality']=builds[0][5]
    info['window']=window
    info['mode']=builds[0][8]
    info['build']=builds[0]
    last=None
    for r in rows(root/'frames.csv','frame realtime_s run sport input phase distance_m speed_mps'):
        if last is not None and int(r['frame'])<=last:
            raise ValueError('Non-increasing frame id')
        last=int(r['frame'])
        if r['phase'] in ('play','result'):
            info['frame_phase'][last]=(int(r['run']),int(r['sport']),r['phase'],r['input'])
        if r['phase']=='play':
            n=int(r['run'])
            info['sport_by_run'][n].add(int(r['sport']))
            info['player_frames'][n]+=1
            info['input_by_run'][n].add(r['input'])
            num(r['distance_m']); num(r['realtime_s'])
            info['max_frame_speed'][n]=max(num(r['speed_mps']),info['max_frame_speed'][n])
    return info


def phone_summary(root,choices=range(4)):
    p=safe(root/'phone.csv')
    records=Counter()
    result=dict(samples=0,checked_inactive=0,non_neutral_while_inactive=0,inactive_pose_reports=0,
                streams={},sequence_gaps=0,channel_restarts=0,changes=0,
                length_commands=0,invalid_length_commands=0,
                connection_changes=0,continuous_input_switches=0,mode_edges=[])
    if not p.is_file() or not p.stat().st_size:
        return result
    last_index=None
    previous=None
    last=None
    changes=0
    for r in rows(p,'index motion flags screen sport steer pitch throttle brake'):
        n=int(r['index'])
        if n<1 or int(r['motion']) not in (0,1):
            raise ValueError('Unknown phone sample or channel')
        if last_index is not None and n!=last_index+1:
            if n==1:
                result['channel_restarts']+=1
            else:
                result['sequence_gaps']+=1
        last_index=n
        sport,screen,status=int(r['sport']),int(r['screen']),int(r['flags'])
        if not (0<=sport<=6 and 0<=screen<=5 and 0<=status<=7):
            raise ValueError('Unknown phone state')
        result['samples']+=1
        axes=controlled(r)
        if r.get('action')=='11':
            result['length_commands']+=1
            if screen!=0 or sport not in choices or status!=1 or any(axes):
                result['invalid_length_commands']+=1
        # A capture restart, a new transport connection, an input-mode
        # change and a sport change are four different events. Do not add
        # motion and touch timestamps: only the receive clock is shared.
        if {'connection','seq','receive_ms'}<=r.keys():
            connection,seq,rx=int(r['connection']),int(r['seq']),num(r['receive_ms'])
            if min(connection,seq)<1 or rx<0:
                raise ValueError('Invalid connection, sequence or receiver time')
            if n==1:
                last=None
                changes=0
            if last is not None:
                prior,conn,serial,at,motion=last
                if rx<at or connection<conn or (conn==connection and seq<=serial):
                    raise ValueError('Reordered phone channel')
                if connection!=conn:
                    result['connection_changes']+=1
                    changes=0
                elif r['motion']!=motion:
                    clear=n==prior+1 and status in (1,5) and not any(axes) and screen not in (1,2)
                    edge=dict(index=n,connection=connection,neutral=clear,lost=bool(status&4),
                              mode='motion' if int(r['motion']) else 'touch',gap_ms=rx-at,
                              absent_seq=seq-serial-1)
                    result['mode_edges'].append(edge)
                    changes=changes+1 if clear else 0
                    result['continuous_input_switches']=max(result['continuous_input_switches'],changes)
            last=(n,connection,seq,rx,r['motion'])
        if screen not in (1,2) or status!=3:
            result['checked_inactive']+=1
            # A calibrated pad still reports posture outside play for the grip
            # check. The native gate must suppress pedals and inactive devices
            # must suppress every axis. Gameplay checks use axes.csv separately.
            if status==3:
                result['inactive_pose_reports']+=int(any(axes[:2]))
            result['non_neutral_while_inactive']+=int(any(axes[2:] if status==3 else axes))
        elif screen==2:
            key='motion' if int(r['motion']) else 'touch'
            records[(sport,key)]+=1
            if previous is not None and previous!=sport:
                result['changes']+=1
            previous=sport
    result['streams']={f'{n}/{src}':v for (n,src),v in records.items()}
    return result


def marked_drift(events,samples):
    # Straight roads and steady fingers cannot establish a motionless device.
    windows=[]
    begin=None
    for tag,row in events:
        if tag not in ('neutral-start','neutral-end'):
            continue
        t=int(fields(row)['tick'])
        if tag=='neutral-start':
            if begin is not None:
                raise ValueError('Nested drift marker')
            begin=t
            continue
        if begin is None or not 0<=begin<t<=len(samples):
            raise ValueError('Unpaired drift marker')
        selected=samples[begin:t]
        eligible=(len(selected)>=7200 and all(r['source']=='motion' and not int(r['clear'])
                 and int(r['resets'])==int(selected[0]['resets']) for r in selected))
        peak=max(abs(num(r['steer'])) for r in selected)
        windows.append(dict(start_tick=begin,end_exclusive=t,seconds=(t-begin)*DT,
             max_absolute_steer=peak,motion_threshold_met=(peak<=.03 if eligible else None)))
        begin=None
    if begin is not None:
        windows.append(dict(start_tick=begin,motion_threshold_met=None))
    return windows


def score_record(begin,finish,sources,issues,notes):
    """Check the save decision as reported. Never read actual PlayerPrefs."""
    if not ('profile' in begin or 'rules' in begin or 'eligible' in finish):
        notes.append('no_record_decision_in_format')
        return None
    profile=begin.get('profile')
    rules=begin.get('rules')
    if (profile not in ('real','test') or not rules or not rules.isdecimal()
            or any(finish.get(k) not in ('True','False') for k in ('eligible','written'))
            or 'previous' not in finish):
        issues.append('invalid_record_metadata')
        return None
    old=num(finish['previous'])
    score=num(finish['score'])
    actual=finish['written']=='True'
    eligible=(profile=='real' and begin.get('mode')=='timed' and begin.get('kind') in ('start','retry')
              and begin.get('source') in REAL and not set(sources)&GENERATED)
    if (finish['eligible']=='True')!=eligible:
        issues.append('record_eligibility')
    if old<0 or (profile=='test' and old):
        issues.append('unexpected_previous_record')
    if actual and not eligible:
        issues.append('ineligible_record_write')
    # Millisecond logs resolve every 120 Hz step, including whole and half-second costs.
    prior_ticks,score_ticks=round(old*120),round(score*120)
    if any(abs(t-k*DT)>.00061 for t,k in ((old,prior_ticks),(score,score_ticks))):
        issues.append('record_not_on_timing_grid')
    if actual!=(eligible and (old==0 or score_ticks<prior_ticks)):
        issues.append('record_decision_mismatch')
    return dict(profile=profile,rules=int(rules),previous_s=old,score_s=score,
                previous_ticks=prior_ticks,score_ticks=score_ticks,
                eligible=finish['eligible']=='True',written=actual)


def ski_counts(gates,n,record,issues):
    """Count independently. Missing the gate and touching a pole may coincide."""
    group=gates[:n]
    if (len(group)!=n or any(int(g['n'])!=k+1 or g.get('inside') not in ('True','False')
            or g.get('post') not in ('True','False') for k,g in enumerate(group))):
        issues.append('ski_gate_fields')
    misses=sum(g.get('inside')=='False' for g in group)
    posts=sum(g.get('post')=='True' for g in group)
    if int(record.get('misses',-1))!=misses or int(record.get('posts',-1))!=posts:
        issues.append('ski_cumulative_counts')
    return dict(gates=n,misses=misses,posts=posts)


def flight_recovery_fee(version):
    parts=re.match(r'(\d+)\.(\d+)\.(\d+)',version)
    if not parts:
        raise ValueError('Unknown flight revision')
    return 2 if tuple(map(int,parts.groups()))>=(0,1,21) else 0


def flight_counts(events,n,sport,record,issues):
    key='air-gate' if sport==3 else 'wing-gate'
    field='core' if sport==3 else 'inside'
    gates=[fields(value) for kind,value in events if kind==key][:n]
    if (len(gates)!=n or any(int(g.get('n',-1))!=i+1 or g.get(field) not in ('True','False')
               for i,g in enumerate(gates))):
        issues.append('flight_gate_sequence')
    misses=sum(g.get(field)=='False' for g in gates)
    if (int(record.get('gates',-1)),int(record.get('core',-1)),int(record.get('misses',-1)))!=(n,n-misses,misses):
        issues.append('flight_cumulative_counts')
    return dict(gates=n,misses=misses,core=n-misses)


def check_finish(finish,begins,events,sport,steps,hits,reset,observed,issues,notes,reset_steps=(),recovery_fee=0):
    report=dict(raw_s=steps*DT,impact_count=len(hits),resets=reset,split_events=[])
    if len(finish)!=1:
        (issues if finish else notes).append('multiple_finishes' if finish else 'no_finish')
        return report
    f=finish[0]
    base=num(f['time'])
    penalty=num(f.get('penalty',0))
    score=num(f.get('score',base))
    reported=[num(x) for x in f['splits'].split('/')]
    if int(f['sport'])!=sport or len(reported)!=2:
        issues.append('wrong_finish_fields')
        return report
    if abs(base-steps*DT)>.0007 or abs(base+penalty-score)>.0011:
        issues.append('finish_or_score_clock')
    if len(hits)!=int(f['hits']) or reset!=int(f['reset']):
        issues.append('hit_or_reset_counter')
    mode=begins[0].get('mode') if begins else None
    air=sport in (3,4) and 'gates' in f
    if air:
        long_flight=sport==3 and bool(begins) and begins[0].get('full')=='True'
        count=44 if long_flight else 8 if sport==3 else 3
        if sum(k==('air-gate' if sport==3 else 'wing-gate') for k,v in events)!=count:
            issues.append('flight_gate_count')
        report['flight']=flight_counts(events,count,sport,f,issues)
        report['flight']['recovery_fee_s']=recovery_fee*reset if mode=='timed' else 0
    v3=sport==1 and bool(begins) and begins[0].get('rules')=='3'
    gates=[fields(v) for k,v in events if k=='ski-gate']
    if v3:
        first_gate,second_gate,total=(22,48,83) if begins[0].get('full')=='True' else (5,10,15)
        if len(gates)!=total or 'penalty' not in f:
            issues.append('ski_gate_fields')
        report['ski']=ski_counts(gates,total,f,issues)
    if 'penalty' in f:
        if air and mode=='timed':
            allowed=[1.5*report['flight']['misses']+recovery_fee*reset]
        elif v3 and mode=='timed':
            allowed=[1.5*report['ski']['misses']]
        elif sport!=0 or mode=='free':
            allowed=[0]
        elif mode=='timed':
            allowed=[len(hits)]
        else:
            allowed=[0,len(hits)]
            notes.append('no_explicit_timing_mode')
        if penalty not in allowed:
            issues.append('wrong_penalty')
    if not (0<reported[0]<reported[1]<score):
        if reported==[0,0] and sport!=0:
            notes.append('no_splits')
        else:
            issues.append('invalid_split_order')
    split_events=[fields(v) for k,v in events if k=='split']
    if split_events:
        if [int(x['n']) for x in split_events]!=[1,2]:
            issues.append('split_events_missing_or_repeated')
        for part in split_events:
            idx=int(part['n'])
            tick=int(part['tick'])
            raw=num(part['time'])
            earned=num(part['score'])
            due=sum(t<tick for t,_ in hits) if penalty and sport==0 else 0
            event=dict(n=idx,tick=tick,raw_s=raw,score_s=earned)
            if air and idx in (1,2):
                n=(8,23)[idx-1] if long_flight else 2 if idx==1 else 4 if sport==3 else 3
                event['flight']=flight_counts(events,n,sport,part,issues)
                if mode=='timed':
                    due=1.5*event['flight']['misses']+recovery_fee*sum(c for i,c in reset_steps if i<tick)
            if v3 and idx in (1,2):
                event['ski']=ski_counts(gates,first_gate if idx==1 else second_gate,part,issues)
                if mode=='timed':
                    due=1.5*event['ski']['misses']
            report['split_events'].append(event)
            if (not 1<=idx<=2 or not 0<tick<steps or abs(raw-tick*DT)>.0007 or
                    abs(earned-raw-due)>.0011 or abs(earned-reported[idx-1])>.0057):
                issues.append('split_event_mismatch')
    else:
        notes.append('no_split_events')
    if sport==0:
        first,second,trap,end=RALLY_MARKS[bool(begins and begins[0].get('full')=='True')]
        if not {first,second,trap,end}<=observed.keys():
            issues.append('rally_missing_marker')
        else:
            for i,metres in enumerate((first,second)):
                tick=observed[metres][0]
                due=sum(t<tick for t,_ in hits) if penalty else 0
                if abs(tick*DT+due-reported[i])>.0052:
                    issues.append('rally_split_crossing')
            if observed[end][0]!=steps or abs(num(f['exit'])-observed[trap][1]*3.6)>.052:
                issues.append('rally_finish_or_trap')
    report.update(score_s=score,penalty_s=penalty,splits_s=reported)
    return report


def review_run(n,info,samples,phone):
    ids=info['sport_by_run'][n]
    if len(ids)!=1:
        raise ValueError('One active discipline required per run')
    sport=next(iter(ids))
    if sport not in range(5):
        raise ValueError('Expected sport 0 to 4')
    events=info['events'][n]
    issues,notes=[],[]
    get=lambda kind:[val for tag,val in events if tag==kind]
    begins=[fields(x) for x in get('begin')]
    finishes=[fields(x) for x in get('finish')]
    begin=begins[0] if begins else {}
    full=begin.get('full')=='True'
    marks=RALLY_MARKS[full]
    seek=get('seek-metres')
    partial=bool(seek or get('partial'))
    if partial:
        notes.append('diagnostic_segment_only')
        if begin.get('kind')!='auto' or begin.get('profile')!='test':
            issues.append('inspection_outside_automatic_test')
    if seek and (not full or sport!=0 or len(seek)!=1 or not 0<num(seek[0])<marks[-1]):
        issues.append('invalid_seek_marker')
    if not begins:
        notes.append('no_begin_marker')
    elif (len(begins)!=1 or begin.get('kind') not in ('start','retry','auto') or
            begin.get('source') not in REAL|GENERATED or begin.get('mode') not in ('timed','free')):
        issues.append('invalid_begin_marker')
    selection,chosen_mode=info['menu_at_start'].get(n,(None,None))
    if (begin and begin.get('kind')!='auto' and (selection not in (None,sport)
            or chosen_mode not in (None,begin.get('mode')))):
        issues.append('selected_sport_or_mode_changed')
    if not info['player_frames'][n]:
        issues.append('no_gameplay_frames')
    sources=Counter()
    last=num(seek[0]) if seek else 0
    hits=[]
    longest=0
    size=0
    movement=0
    digital_steps=fractional_steps=0
    steer_low=steer_high=num(samples[0]['steer']) if samples else 0
    resets=0
    reset_steps=[]
    backwards=0
    discontinuities=0
    handoffs=[]
    neutral_run=0
    observed={}
    last_frame=-1
    last_sector=0
    first_sector={}
    controller=info['controller']
    transports=Counter()
    status_frames=[x[0] for x in controller]
    command_ticks=Counter()
    for i,r in enumerate(samples):
        if int(r['tick'])!=i:
            raise ValueError('Discontinuous 120 Hz simulation')
        src=r['source']
        if src not in REAL|GENERATED:
            raise ValueError('Unsupported input source')
        if 'sport' in r and int(r['sport'])!=sport:
            issues.append('axis_sport_mismatch')
        if 'frame' in r:
            if int(r['frame'])<last_frame:
                issues.append('axis_frame_regression')
            last_frame=int(r['frame'])
            state=info['frame_phase'].get(last_frame)
            if not state or state[:2]!=(n,sport):
                issues.append('axis_frame_not_play_or_result')
            elif state[3]!=src:
                issues.append('axis_and_gameplay_input_disagree')
            if src in ('motion','touch'):
                j=bisect_right(status_frames,last_frame)-1
                if j<0:
                    notes.append('unobserved_controller_status')
                elif controller[j][1]!=src:
                    issues.append('axis_while_phone_unavailable')
                else:
                    transports[controller[j][2]]+=1
        if 'sector' in r:
            sector=int(r['sector'])
            if sector>0:
                first_sector.setdefault(sector,i)
            if sector<last_sector and int(r['resets'])==resets:
                notes.append('sector_moved_backwards')
            last_sector=sector
        if i and samples[i-1]['source']!=src:
            discontinuities+=1
            previous=samples[i-1]['source']
            clear=int(r['clear'])==1
            neutral=not any(controlled(r))
            handoffs.append({'at_tick':i,'from':previous,'to':src,'clear':clear,'neutral':neutral})
            if previous in REAL and src in REAL and not (clear and neutral):
                issues.append('handoff_input_not_cleared')
            if not clear:
                notes.append('source_switched_without_clear')
        sources[src]+=1
        x,y,g,b=controlled(r)
        for label,value in zip(('steer','pitch','throttle','brake'),(x,y,g,b)):
            if value:
                command_ticks[label]+=1
        digital,clear=flags(r)
        if digital not in (0,1) or clear not in (0,1):
            issues.append('invalid_input_flag')
        digital_steps+=digital
        fractional_steps+=int(any(0<abs(v)<1 for v in (x,y,g,b)))
        steer_low=min(steer_low,x)
        steer_high=max(steer_high,x)
        if x or y or g or b:
            movement+=1
            neutral_run=0
        else:
            neutral_run+=1
            longest=max(longest,neutral_run)
        speed=num(r['speed_mps'])
        pos=num(r['s_m'])
        num(r['offset_m']);num(r['applied'])
        if speed<0:
            issues.append('negative_speed')
        count=int(r['resets'])
        if count<resets:
            issues.append('decreasing_reset_count')
        if count>resets:
            reset_steps.append((i,count-resets))
            if not clear:
                notes.append('reset_without_clear_marker')
            if any((x,y,g,b)):
                if src=='pilot' and clear and sport in (3,4):
                    notes.append('generated_fresh_command_on_recovery')
                else:
                    issues.append('nonzero_input_on_reset')
        else:
            if i and pos<last-.001:
                backwards+=1
            if sport==0:
                for mark in marks:
                    if last<mark<=pos:
                        observed.setdefault(mark,(i+1,speed))
        if num(r['impact'])>.04:
            hits.append((i,pos))
        size+=1
        last=pos
        resets=count
    resume_checks=[]
    if samples and 'frame' in samples[0]:
        frames=[int(r['frame']) for r in samples]
        for frame in info['resume_frame'][n]:
            i=bisect_left(frames,frame)
            if i>=len(samples):
                notes.append('no_step_after_resume')
                continue
            s=samples[i]
            neutral=not any(controlled(s))
            clear=int(s['clear'])==1
            resume_checks.append(dict(frame=frame,tick=i,clear=clear,neutral=neutral))
            if not (neutral and clear):
                issues.append('resume_input_not_cleared')
    if samples and 'sector' in samples[0]:
        for ev in get('split'):
            part=fields(ev)
            gate=int(part['n'])
            if first_sector.get(gate)!=int(part['tick'])-1:
                issues.append('sector_tick_mismatch')
    if not samples:
        notes.append('no_axis_samples')
    elif finishes and last<=num(samples[0]['s_m']):
        issues.append('no_net_progress')
    if backwards:
        notes.append('negative_progress_without_reset')
    if set(sources)-info['input_by_run'][n]:
        notes.append('source_not_seen_in_frame_log')
    if sources and begin and begin.get('source')!=samples[0]['source']:
        notes.append('source_changed_during_countdown')
    if sources and not movement:
        notes.append('no_applied_command')
    if any(f'{sport}/{k}' not in phone['streams'] for k in set(sources)&{'motion','touch'}):
        notes.append('missing_phone_stream')
    places=[num(x) for x in get('hit')]
    if len(places)!=len(hits) or any(abs(d-position)>.052 for d,(_,position) in zip(places,hits)):
        issues.append('hit_event_position')
    if len(get('reset'))!=resets:
        notes.append('reset_event_count')
    if finishes and ('result' not in info['phase'][n] or 'play' not in info['phase'][n]):
        issues.append('missing_play_or_result_phase')
    if get('replay-check') and any(fields(v).get('same')!='True' for v in get('replay-check')):
        notes.append('reference_tolerance_exceeded')
    timing=check_finish([] if partial else finishes,begins,events,sport,size,hits,resets,observed,issues,notes,
                        reset_steps,info['flight_recovery_s'])
    if partial and finishes and 'no_finish' in notes:
        notes.remove('no_finish')
    extra={}
    if sport==2:
        # The game only emits "land" when the travel exceeds six metres.
        # A release does not guarantee such a landing, and a jump can be passive.
        jumps=[fields(s) for s in get('land')]
        max_jump=max((num(s['travel']) for s in jumps),default=None)
        if any(s.get('clean') not in ('True','False') for s in jumps):
            issues.append('bad_landing_marker')
        if (max_jump is not None and len(finishes)==1
                and abs(num(finishes[0]['exit'])-max_jump)>.056):
            issues.append('longest_landing_disagrees_with_finish')
        if any(f not in ('deck','earth') for f in get('fork')):
            issues.append('unknown_bike_branch')
        extra['bike']=dict(forks=get('fork'),release_events=len(get('takeoff')),
                recorded_landings_over_6m=len(jumps),clean_landings=sum(s['clean']=='True' for s in jumps),
                longest_landing_m=max_jump)
    drift=marked_drift(events,samples)
    if any(x['motion_threshold_met'] is False for x in drift):
        issues.append('marked_motion_drift_exceeds_3pct')
    active=bool(sources and set(sources)<=REAL and movement and 'missing_phone_stream' not in notes
                and begin.get('kind') in ('start','retry') and begin.get('source') in REAL
                and 'unobserved_controller_status' not in notes)
    if sources and begin and begin.get('source') in GENERATED and set(sources)&REAL:
        issues.append('generated_source_changed_to_live_label')
    if sources and begin and begin.get('source') in REAL and set(sources)&GENERATED:
        issues.append('live_label_changed_to_generated_source')
    if set(sources)&GENERATED:
        notes.append('generated_input')
    record=score_record(begin,finishes[0],sources,issues,notes) if len(finishes)==1 else None
    complete=bool(samples and finishes and not issues and not partial)
    return dict(run=n,sport=sport,full=full,source_counts=dict(sources),kind=begin.get('kind','unknown'),
         mode=begin.get('mode','unknown'),has_live_input_labels=active,valid_finish=complete,
         record=record,command_ticks=dict(command_ticks),phone_transport_steps=dict(transports),
         resume_checks=resume_checks,handoff_checks=handoffs,
         lost_count=info['phase'][n].count('lost'),pause_count=info['phase'][n].count('pause'),
         steps=size,player_frames=info['player_frames'][n],source_changes=discontinuities,
         axis_steps_with_input=movement,max_neutral_steps=longest,neutral_windows=drift,
         digital_steps=digital_steps,fractional_input_steps=fractional_steps,steer_range=[steer_low,steer_high],
         steered_both_ways=steer_low<0<steer_high,
         end_distance_m=last,negative_progress_steps=backwards,first_sector_tick=first_sector,
         timing=timing,issues=sorted(set(issues)),review=sorted(set(notes)),**extra)


def scan(case):
    version,root=locate(case)
    info=parse_session(root,version)
    revision=tuple(map(int,re.match(r'(\d+)\.(\d+)\.(\d+)',version).groups()))
    phone=phone_summary(root,route_choices(revision))
    issues=list(info['menu_problems'])
    evidence={}
    if root.parent==STORE/'QA':
        evidence['capture.json']=digest(root/'capture.json')
        meta=json.loads(safe(root/'capture.json').read_text())
        if (meta.get('quality',info['quality'])!=info['quality']
                or 'fullscreen' in meta and info['mode']!=('FullScreenWindow' if meta['fullscreen'] else 'Windowed')):
            issues.append('manual_quality_or_mode_mismatch')
        profile_required=tuple(map(int,re.match(r'(\d+)\.(\d+)\.(\d+)',version).groups()))>=(0,1,16)
        if any(fields(v).get('profile',None if profile_required else 'test')!='test'
                for events in info['events'].values() for k,v in events if k=='begin'):
            issues.append('manual_capture_outside_test_profile')
    for name in ('events.tsv','frames.csv','axes.csv','phone.csv'):
        f=safe(root/name)
        if f.is_file():
            evidence[name]=digest(f)
    if phone['non_neutral_while_inactive']:
        issues.append('phone_input_while_inactive')
    if phone['sequence_gaps']:
        issues.append('phone_sample_index_gap')
    if phone['invalid_length_commands']:
        issues.append('invalid_length_command')
    if any(not edge['neutral'] for edge in phone['mode_edges']):
        issues.append('phone_mode_change_not_disarmed')
    trials={}
    ignored=[]
    axis=safe(root/'axes.csv')
    if axis.is_file() and axis.stat().st_size:
        from itertools import groupby
        stream=rows(axis,'run tick source steer pitch throttle brake applied s_m offset_m speed_mps impact digital resets clear')
        last=0
        for n,group in groupby(stream,lambda r:int(r['run'])):
            if n<=last:
                raise ValueError('Reordered run ids')
            last=n
            if info['sport_by_run'][n] in ({5},{6}):
                ignored.append(n)
                continue
            trials[n]=review_run(n,info,list(group),phone)
    for n,ids in sorted(info['sport_by_run'].items()):
        if ids in ({5},{6}):
            if n not in ignored:
                ignored.append(n)
            continue
        if n not in trials:
            trials[n]=dict(run=n,sport=next(iter(ids)) if len(ids)==1 else None,
                     source_counts={},has_live_input_labels=False,valid_finish=False,
                     steps=0,kind='unknown',neutral_windows=[],issues=[],review=['no_axis_samples'],
                     player_frames=info['player_frames'][n],record=None)
        # Opting out of axes still leaves the result screen and its reported save decision.
        # Frame values cannot prove continuous manual play or every physics tick.
        trial=trials[n]
        trial['peak_frame_speed_mps']=info['max_frame_speed'][n] if trial['player_frames'] else None
        beginnings=[fields(v) for k,v in info['events'][n] if k=='begin']
        endings=[fields(v) for k,v in info['events'][n] if k=='finish']
        trial['full']=bool(beginnings and beginnings[0].get('full')=='True')
        if len(beginnings)==len(endings)==1:
            b,f=beginnings[0],endings[0]
            if not trial['steps']:
                trial['record']=score_record(b,f,info['input_by_run'][n],trial['issues'],trial['review'])
            if (trial['sport']==3 and b.get('source')=='tour' and 'exit' in f and
                    num(f['exit'])==0 and info['max_frame_speed'][n]>0):
                trial['review'].append('zero_plane_metric_despite_motion')
    scores={}
    for n in sorted(trials):
        run=trials[n]
        record=run.get('record')
        if record is None:
            continue
        key=(record['profile'],run['sport'],record['rules'],run['full'])
        if key in scores and scores[key]!=record['previous_s']:
            issues.append('previous_record_mismatch')
        scores[key]=record['score_s'] if record['written'] else record['previous_s']
    if any(digest(root/k)!=v for k,v in evidence.items()):
        raise ValueError('Evidence changed during analysis')
    timed={r['sport'] for r in trials.values() if r['valid_finish'] and r['has_live_input_labels']
           and r['mode']=='timed' and len(r['timing']['split_events'])==2}
    return dict(folder=root.name,quality=info['quality'],display_mode=info['mode'],phone=phone,
                window=info['window'],
                timed_sports_with_live_labels=sorted(timed),
                sport_changes_between_starts=info['switches'],
                sha256=evidence,ignored_lab_runs=sorted(ignored),issues=issues,runs=[trials[k] for k in sorted(trials)])


def study(cases):
    if not cases:
        raise ValueError('Choose at least one session')
    versions={locate(c)[0] for c in cases}
    if len(versions)!=1:
        raise ValueError('Different versions cannot be combined')
    project=identity(next(iter(versions)))
    sessions=[scan(c) for c in cases]
    if len({s['sha256']['events.tsv'] for s in sessions})!=len(sessions):
        raise ValueError('Duplicate session')
    issues=set()
    notes=set()
    if len({(s['quality'],s['display_mode']) for s in sessions})>1:
        issues.add('mixed_quality_or_display_mode')
    totals=[Counter() for _ in NAMES]
    for session in sessions:
        issues.update(session['issues'])
        if session['phone']['channel_restarts']:
            notes.add('phone_capture_restarted')
        for edge in session['phone']['mode_edges']:
            if edge['gap_ms']>100:
                notes.add('phone_mode_boundary_over_100ms')
            if edge['absent_seq']:
                notes.add('phone_mode_boundary_sequence_gap')
            if edge['lost']:
                notes.add('phone_mode_boundary_lost_lock')
        previous=None
        for run in session['runs']:
            issues.update(run['issues'])
            notes.update(run['review'])
            if run['sport'] not in range(5):
                issues.add('ambiguous_sport')
                continue
            row=totals[run['sport']]
            row['recorded_attempts']+=1
            if run['kind']=='retry' and (not previous or previous['sport']!=run['sport']):
                issues.add('retry_without_same_previous_sport')
            elif run['kind']=='retry' and previous['full']!=run['full']:
                issues.add('retry_changed_length')
            previous=run
            if not run['valid_finish']:
                continue
            row['completed']+=1
            if run['has_live_input_labels']:
                row['live_label_completions']+=1
                row[run['mode']+'_label_completions']+=1
                if len(run['source_counts'])>1:
                    row['mixed_input_completions']+=1
                if set(run['source_counts'])<={'motion','touch'}:
                    row['phone_only_completions']+=1
                if run['mode']=='timed' and len(run['timing']['split_events'])==2:
                    if run['steered_both_ways']:
                        row['timed_both_turns']+=1
                    if run['record'] and run['record']['eligible']:
                        row['timed_record_decisions']+=1
                        if run['record']['written']:
                            row['reported_personal_bests']+=1
                if run['kind']=='retry':
                    row['explicit_retries_completed']+=1
                if set(run['source_counts'])&{'motion','touch'}:
                    row['phone_label_completions']+=1
            else:
                row['other_completions']+=1
            if run['has_live_input_labels'] and run['timing']['split_events']:
                row['completions_with_split_events']+=1
    labels=all(x['live_label_completions']>=3 for x in totals)
    retries=all(x['explicit_retries_completed'] for x in totals)
    split=all(x['completions_with_split_events']>=3 for x in totals)
    if not labels:
        notes.add('need_three_non_generated_finishes_per_sport')
    if not retries:
        notes.add('retry_not_observed_per_sport')
    if not split:
        notes.add('split_checks_incomplete')
    drift=[w for s in sessions for r in s['runs'] for w in r['neutral_windows']]
    if not drift:
        notes.add('no_marked_drift_window')
    elif not any(w['motion_threshold_met'] is not None for w in drift):
        notes.add('no_eligible_drift_window')
    challenge=dict(all_five_timed_in_one_session=not issues and any(
        len(s['timed_sports_with_live_labels'])==5 for s in sessions),
        all_five_timed_with_both_turns=not issues and all(x['timed_both_turns']>0 for x in totals),
        all_five_with_record_decision=not issues and all(x['timed_record_decisions']>0 for x in totals),
        persisted_records_verified=False)
    return dict(identity=project,metadata_only=True,challenge=challenge,
                status='fail' if issues else 'review' if labels and retries and split else 'incomplete',
                physical_iphone_verified=False,live_labels_are_not_proof_of_hardware=True,
                highest_observed_phone_switches_in_one_session=max(s['phone']['changes'] for s in sessions),
                highest_neutral_input_switches_on_one_connection=max(s['phone']['continuous_input_switches'] for s in sessions),
                sports={name:dict(count) for name,count in zip(NAMES,totals)},
                issues=sorted(issues),review=sorted(notes),sessions=sessions)


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('session',nargs='+',help='explicit version/session paths, for example 0.1.11/wall-4')
    p.add_argument('--repeat',action='store_true',help='Compare exactly two single replay sessions')
    opts=p.parse_args()
    if opts.repeat and len(opts.session)!=2:
        p.error('Two replay sessions are required')
    try:
        data=repeat(*opts.session) if opts.repeat else study(opts.session)
    except (KeyError,IndexError,ValueError,OSError,csv.Error,StopIteration,OverflowError) as e:
        # Do not echo arbitrary content from supplied files.
        print('Evidence incomplete or malformed ('+type(e).__name__+').',file=sys.stderr)
        return 2
    print(json.dumps(data,indent=2,ensure_ascii=False,allow_nan=False))
    if opts.repeat:
        return 0 if data['matching_game_samples_and_finish'] else 1
    return {'review':3,'incomplete':2,'fail':1}[data['status']]


if __name__=='__main__':
    sys.exit(main())
