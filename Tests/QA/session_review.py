"""Read-only checks on one attempt. Never infer presentation timing from Unity's clock."""
import csv
import re
from qa_report import GOALS, SPORTS, SOURCE, num

WINDOW_KEYS = {'found','focus','active','visible','minimized','exposed','lowPower','thermal','maxHz'}


def player_events(path):
    result = {'window':[], 'focus':[], 'finish':[], 'recorded':False, 'survey':[], 'markers':{}}
    if not path.exists():
        return result
    with path.open(encoding='utf-8-sig') as f:
        for row in csv.DictReader(f,delimiter='\t'):
            event,val = row['type'], row['value']
            if event=='window':
                d = {}
                for key,field in re.findall(r'(\w+)=(True|False|\d+)',val):
                    if key in WINDOW_KEYS:
                        d[key] = int(field=='True') if field in ('True','False') else int(field)
                result[event].append((num(row['unix_ms']),d))
            elif event=='focus' and val in ('foreground','background'):
                result[event].append((num(row['unix_ms']),val))
            elif event=='build':
                parts = val.split(' / ')
                if len(parts)==9:
                    result['build'] = {key:parts[n] for key,n in
                        [('version',0),('api',4),('quality',5),('initial_size',6),('display',7),('mode',8)]}
            elif event=='render' and val.startswith('active='):
                result['upscaler']=val[7:].split(' available=',1)[0]
            elif event=='mirror':
                result.setdefault('mirror',[]).append(val.removeprefix('mirror='))
            elif event=='coat':
                result.setdefault('coat',[]).append(val.removeprefix('env='))
            elif event in ('pace','pipeline'):
                result[event]=val
            elif event=='survey':
                result['survey'].append(val)
            elif event in ('bike','bridge','min-clearance'):
                m=result['markers'].setdefault(int(row['run']),{'deck':[], 'bridge':[], 'min_clearance':[]})
                if event=='bike' and val.endswith(' deck=True'):
                    match=re.search(r' s=([0-9.]+) ',val)
                    if match:
                        m['deck'].append(num(match[1]))
                elif event=='bridge':
                    match=re.fullmatch(r'([0-9.]+) .+ h=([-0-9.]+)',val)
                    if match:
                        m['bridge'].append((num(match[1]),num(match[2])))
                elif event=='min-clearance':
                    m['min_clearance'].append(num(val))
            elif event=='finish':
                result['finish'].append(int(row['run']))
            elif event in ('shot','film','film-segment','replay','ui'):
                result['recorded']=True
    return result


def first_frame_label(path,spec,row):
    """A known zero-distance label before the pilot's first simulation tick.

    Preserve the raw row, duration, input source and visible warning. Any second
    key-labelled row, or a nonzero first position, remains ineligible.
    """
    expected='pilot' if spec['path']=='rally' else 'tour'
    if row['input']!=['keys',expected]:
        return False
    seen=0
    with path.open(encoding='utf-8-sig') as src:
        for r in csv.DictReader(src):
            if r['phase']!='play':
                continue
            if r['run']!='1':
                break
            if not seen:
                if (r['input']!='keys' or num(r['distance_m'])!=0
                        or num(r['unix_ms'])!=row['from_unix_ms']):
                    return False
            elif r['input']!=expected:
                return False
            seen+=1
    return seen>1 and seen==row['gameplay_rows']


def window_spans(events, lo, hi):
    current={}
    start=lo
    for stamp,state in events['window']:
        if stamp > hi:
            break
        if stamp > start:
            yield stamp-start,current
            start=stamp
        current=state
    if start < hi:
        yield hi-start,current


def conditions(events, lo, hi):
    unknown,hidden,unfocused,low,thermal,hz = 0,0,0,0,[],set()
    for elapsed,w in window_spans(events,lo,hi):
        if not w.get('found') or not WINDOW_KEYS.issubset(w):
            unknown+=elapsed
        else:
            if not w['visible'] or not w['exposed'] or w['minimized']:
                hidden+=elapsed
            if not w['focus'] or not w['active']:
                unfocused+=elapsed
            hz.add(w['maxHz'])
        if w.get('lowPower'):
            low+=elapsed
        if 'thermal' in w:
            thermal.append(w['thermal'])
    return dict(window_unknown_s=unknown/1000, observed_hidden_s=hidden/1000,
                observed_unfocused_s=unfocused/1000, observed_low_power_s=low/1000,
                thermal_max=max(thermal,default=None), max_hz=sorted(hz))


def review_run(row,events):
    lo,hi=row['from_unix_ms'],row['until_unix_ms']
    out = {k:row.get(k) for k in ('index','attempt','sport','run','input','exit_phase','gameplay_s',
            'player_output','internal_pixels','metal_output_pixels','on_glass','footprint',
            'previous_exit_to_control_ms','countdown_to_control_ms','issues','warnings','status')}
    out['conditions']=conditions(events,lo,hi)
    out['stalls']=[]
    for stall in row.get('stalls',[]):
        start=lo+stall['at_s']*1000
        end=start+stall['duration_ms']
        near=[{'ms_from_start':t-start,'state':s} for t,s in events['focus'] if start-200<=t<=end+200]
        out['stalls'].append(dict(stall,conditions=conditions(events,start,end),focus_nearby=near))
    return out


def check_settings(events,config,spec,identity,laps=4):
    issues,notes=[],[]
    b=events.get('build',{})
    if any(b.get(k)!=v for k,v in [('version',identity['product_version']),('api','Metal'),
           ('quality',spec['quality']),('mode','FullScreenWindow' if spec['fullscreen'] else 'Windowed')]):
        issues.append('player_version_api_quality_or_mode')
    survey=events.get('survey',[])
    markers=events.get('markers',{})
    if spec['path']=='bike-tour':
        # Older tours predate the interactive branch and have no tour flag.
        if len(survey)!=1 or not re.fullmatch(r'bike [0-9]+(?:\.[0-9]+)? m deck(?: tour=True)?',survey[0]):
            issues.append('wrong_or_unverified_bike_branch')
        if any(not markers.get(i,{}).get('deck') for i in range(1,laps+1)):
            issues.append('missing_deck_traversal')
    if spec['path']=='plane-tour':
        if len(survey)!=1 or not re.fullmatch(r'plane [0-9.]+ m',survey[0]):
            issues.append('unverified_flight_route')
        for i in range(1,laps+1):
            passage=markers.get(i,{})
            bridge=passage.get('bridge',[])
            floor=passage.get('min_clearance',[])
            if len(bridge)!=2 or not 0<bridge[0][0]<bridge[1][0]<=60:
                issues.append('missing_double_bridge_pass')
            if len(floor)!=1 or floor[0]<=0 or any(h<=0 for _,h in bridge):
                issues.append('missing_or_nonpositive_reported_centre_clearance')
    if events['recorded']:
        issues.append('performance_run_includes_capture_or_replay')
    if config.get('mirror','default')!='default':
        issues.append('experimental_mirror_setting')
    if config.get('coat','default')!='default':
        issues.append('experimental_coat_setting')
    if spec['path']=='rally':
        version=tuple(map(int,identity['product_version'].split('.')[:3])) if re.fullmatch(r'\d+\.\d+\.\d+',identity['product_version']) else ()
        expected=version>=(0,1,31) and version[:2]==(0,1)
        coat=events.get('coat',[])
        if coat and coat!=['rear']:
            issues.append('inactive_or_ambiguous_rear_camera')
        elif expected and not coat:
            issues.append('missing_rear_camera_log')
        mode=events.get('mirror',[])
        if mode and mode!=['active']:
            issues.append('inactive_or_ambiguous_rain_mirror')
        elif not mode:
            if (0,1,29)<=version<(0,1,31):
                notes.append('mirror_predates_activation_log')
            elif expected:
                issues.append('missing_rain_mirror_log')
    if events['finish']!=list(range(1,laps+1)):
        issues.append('missing_or_wrong_finish_order')
    pace=events.get('pace','').split(' / ')[0]
    if not pace or (spec['pace']!='default' and pace!=spec['pace']):
        issues.append('missing_or_different_frame_pacing')
    if not events.get('pipeline') or 'upscaler' not in events:
        issues.append('missing_pipeline_or_render_evidence')
    elif spec['quality']=='scaled' and not events['upscaler']:
        issues.append('missing_active_upscaler')
    elif spec['quality']=='native' and events['upscaler']:
        notes.append('inspect_upscaler_on_native')
    for k in ['before','after']:
        state=config.get(k,{})
        screens=state.get('displays',[])
        if len(screens)!=1 or not screens[0].get('builtin'):
            notes.append('check_internal_display')
        if state.get('thermal_state')!=0:
            notes.append('thermal_not_nominal_or_unknown')
        if state.get('low_power_mode') is not False or state.get('power')!='AC Power':
            notes.append('check_power_mode_or_power_source')
    return issues,notes


def timing_ok(row):
    g=row.get('on_glass')
    return bool(g and g['thresholds_met'] and g['fps']>=GOALS['fps_min']
        and g['p95_ms']<=GOALS['p95_ms_max'] and g['p99_ms']<=GOALS['p99_ms_max'])


def assess(summary,events,spec,identity,frames=None,*,laps=4):
    cfg=summary['run_config']
    issues=list(summary['issues'])
    notes=list(summary['warnings'])
    wanted=dict(spec,**identity,kind='player',loops=laps,launch_method='launchservices',
                preflight_sha256=identity['app_sha256'],executable_changed=False,exit=0)
    if any(cfg.get(k)!=v for k,v in wanted.items()):
        issues.append('capture_settings_or_identity_mismatch')
    if summary.get('source')!=SOURCE or summary.get('goals')!=GOALS:
        issues.append('measurement_source_or_threshold_mismatch')
    if ((laps==4 and not summary.get('one_plus_three_complete')) or
            len(summary['runs'])!=laps or summary['status']=='incomplete'):
        issues.append('missing_first_or_three_repeats' if laps==4 else 'missing_long_session_laps')
    extra,signals=check_settings(events,cfg,spec,identity,laps)
    issues.extend(extra)
    notes.extend(signals)
    rows=[review_run(r,events) for r in summary['runs']]
    for n,row in enumerate(rows,1):
        row['route_markers']=events.get('markers',{}).get(n,{})
        notes.extend(row['warnings'])
        source_ok=row['input']==['pilot' if spec['path']=='rally' else 'tour']
        if not source_ok and n==1 and frames and first_frame_label(frames,spec,summary['runs'][0]):
            source_ok=True
            notes.append('first_play_frame_at_zero_labelled_keys_review_pilot_start')
        if (row['issues'] or row['index']!=n or row['attempt']!=('first' if n==1 else 'repeat')
                or row['exit_phase']!='result' or str(row['run'])!=str(n)
                or str(row['sport']).lower() not in SPORTS[spec['path']]
                or not source_ok):
            issues.append('missing_or_wrong_segment_route_or_controls')
        size,inner=row['metal_output_pixels'],row['internal_pixels']
        if (not size or len(size)!=1 or not inner or len(inner)!=1 or size!=row['player_output']
                or (not spec['fullscreen'] and list(size[0])!=[1920,1080])
                or (spec['quality']=='native' and inner!=size)
                or (spec['quality']=='scaled' and any(i>=o for i,o in zip(inner[0],size[0])))):
            issues.append('wrong_output_or_internal_resolution')
        if not row['on_glass'] or len(row['stalls'])!=row['on_glass']['ge50ms']:
            issues.append('missing_presentation_or_stall_details')
        if row['stalls']:
            notes.append('inspect_stall_locations')
        c=row['conditions']
        if c['window_unknown_s'] or c['observed_hidden_s'] or not c['max_hz']:
            notes.append('window_occlusion_or_visibility_unknown')
        if c['observed_unfocused_s']:
            notes.append('unfocused_during_play')
        if c['observed_low_power_s'] or c['thermal_max']!=0:
            notes.append('power_or_thermal_during_play')
        if not row['footprint']:
            notes.append('missing_process_memory')
    # LaunchServices attaches after launch. A clean play segment does not prove cold startup.
    notes.append('initial_presentation_may_have_been_missed')
    if rows and any((r['internal_pixels'],r['metal_output_pixels'])!=(rows[0]['internal_pixels'],
            rows[0]['metal_output_pixels']) for r in rows[1:]):
        issues.append('different_resolutions_between_runs')
    met=all(timing_ok(row) for row in rows) if not issues else None
    status='incomplete' if issues else 'fail' if not met else 'review'
    before,after=cfg.get('before',{}),cfg.get('after',{})
    env={k:cfg.get(k) for k in ('cpu','os','os_build','architecture','physical_memory_bytes','qa_sha256')}
    env.update({k:before.get(k) for k in ('power','modes','low_power_mode','displays')})
    return dict(status=status,all_four_timing_gates_met=met if laps==4 else None,
                all_lap_timing_gates_met=met,issues=sorted(set(issues)),
                review=sorted(set(notes)),app_sha256=cfg.get('app_sha256'),pid=cfg.get('pid'),
                startup=summary.get('startup'),same_position_review=summary.get('suspected_repeat_stalls_within_10m'),
                environment=env,thermal_before=before.get('thermal_state'),thermal_after=after.get('thermal_state'),
                survey=events.get('survey',[]),
                rendering={k:events.get(k) for k in ('build','pace','pipeline','upscaler','mirror','coat')},runs=rows)
