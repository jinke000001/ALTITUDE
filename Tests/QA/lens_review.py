"""Independent read-only checks for single-run -altRecord 1 -altLensLog 1 evidence."""
import argparse
import csv
import json
import math
from pathlib import Path
import re
import sys
from collections import Counter
from itertools import zip_longest

ROOT=Path(__file__).resolve().parents[2]/'Evidence'
FIELDS='frame sport tick phase engine_dt update_dt visual_dt screen_x screen_y depth min_x max_x min_y max_y relative_yaw eye_x eye_y eye_z heading'.split()


def evidence(name):
    if not re.fullmatch(r'0\.\d+\.\d+/[A-Za-z0-9_-]+',name):
        raise ValueError('Expected a version and run under Evidence')
    path=ROOT/name
    timing='logic.csv' if (path/'logic.csv').exists() else 'frames.csv'
    for leaf in ('events.tsv',timing,'axes.csv','view.csv','player.log'):
        p=path/leaf
        if p.resolve()!=p or not p.is_file() or p.stat().st_size<=0:
            raise ValueError('Missing or unsafe '+leaf)
    return path


def rows(path,file):
    with (path/file).open(encoding='utf-8-sig') as f:
        reader=csv.DictReader(f,delimiter='\t' if file.endswith('.tsv') else ',')
        if file=='view.csv' and (not set(FIELDS).issubset(reader.fieldnames or []) or
                                 len(reader.fieldnames)!=len(set(reader.fieldnames))):
            raise ValueError('Unexpected lens telemetry schema')
        yield from reader


def review(path):
    event=list(rows(path,'events.tsv'))
    values=lambda key:[e['value'] for e in event if e['type']==key]
    def single(key):
        a=values(key)
        if len(a)!=1:
            raise ValueError('Require one '+key+' event per isolated run')
        return a[0]
    offscreen=bool(values('offscreen'))
    if offscreen!=((path/'logic.csv').is_file()) or offscreen==(path/'frames.csv').is_file():
        raise ValueError('Ambiguous visual evidence')
    if offscreen and single('offscreen')!='simulated 60Hz / 1920x1080 / no HUD / not a performance sample':
        raise ValueError('Unknown capture mode')
    policy=single('pose-clock')
    match=re.fullmatch(r'legacy=(True|False) simulated_stall=(True|False)',policy)
    if not match or not single('build').startswith(path.parent.name+' / '):
        raise ValueError('Unexpected version or camera policy')
    legacy,inject=(v=='True' for v in match.groups())
    info=dict(re.findall(r'(\w+)=(\w+)',single('begin')))
    sport=int(info['sport'])
    revision=tuple(map(int,path.parent.name.split('.')))
    aircraft=sport==3 and revision>=(0,1,43)
    if info.get('kind')!='auto' or info.get('profile')!='test' or info.get('source') not in ('pilot','tour','replay'):
        raise ValueError('Expected automated test with known source')
    if values('incomplete') or values('reset'):
        raise ValueError('Use a clean isolated attempt without a reset')
    limited=bool(values('partial'))
    partial=limited or bool(values('replay-end'))
    if limited:
        cutoff=re.fullmatch(r'requested=(\d+) elapsed=([0-9.]+) s=([0-9.]+)',single('partial'))
        if (not cutoff or values('finish') or values('replay-end') or sport not in (0,1,2,3) or
                info.get('full')!='True' or info['source']!='pilot'):
            raise ValueError('Unexpected limited run')
    elif partial:
        if (info['source']!='replay' or values('finish') or single('replay-end')!='partial'):
            raise ValueError('Unexpected partial run')
    else:
        finished=single('finish')
        if not finished.startswith(f'sport={sport} ') or not finished.endswith('written=False'):
            raise ValueError('Unexpected finish or persistent score')
    if any('Exception' in l or 'Runtime Error' in l for l in (path/'player.log').read_text(errors='replace').splitlines()):
        raise ValueError('Player exception')
    counts=Counter()
    previous=0
    for tick,row in enumerate(rows(path,'axes.csv')):
        frame=int(row['frame'])
        if (int(row['tick'])!=tick or row['run']!='1' or int(row['sport'])!=sport or frame<previous
                or row['source']!=info['source']):
            raise ValueError('Axis index, frame, subject or source mismatch')
        counts[frame]+=1
        previous=frame
    total=sum(counts.values())
    if not total:
        raise ValueError('Missing physics steps')
    if limited:
        requested=int(cutoff[1])*120
        distance=float(row['s_m'])
        if (requested<=0 or not requested<=total<requested+60 or
                abs(float(cutoff[2])-total/120)>.00055 or not math.isfinite(distance) or
                abs(float(cutoff[3])-distance)>.051):
            raise ValueError('Limited pilot log disagrees with the last step')
    if info['source']=='replay':
        match=re.match(r'same=True steps=(\d+)/(\d+) first=-1(?: |$)',single('replay-check'))
        if not match or [int(n) for n in match.groups()]!=[total,total]:
            raise ValueError('Replay failed or inconsistent tick count')
    elif values('replay-check'):
        raise ValueError('Unexpected replay marker')
    if not partial:
        time=re.search(r' time=([0-9.]+) ',finished)
        if not time or abs(float(time.group(1))-total/120)>.00055:
            raise ValueError('Finish time differs from physical steps')
    previous=None
    last_phase=None
    played=steps=0
    samples=[]
    transitions=[]
    for game,view in zip_longest(rows(path,'logic.csv' if offscreen else 'frames.csv'),rows(path,'view.csv')):
        if not game or not view:
            raise ValueError('Frame and view logs have different lengths')
        frame=int(game['frame'])
        if ((previous is not None and frame!=previous+1) or game['run']!='1' or
                view['frame']!=game['frame'] or view['sport']!=game['sport'] or
                int(view['sport'])!=sport or view['phase']!=game['phase']):
            raise ValueError('Game and camera frame IDs, phases or subjects disagree')
        previous=frame
        phase=view['phase']
        if last_phase!=phase:
            transitions.append(phase)
        first_result=phase=='result' and last_phase=='play'
        last_phase=phase
        steps+=counts.pop(frame,0)
        if int(view['tick'])!=steps:
            raise ValueError('Camera frame is not synchronized to physics')
        v={k:float(view[k]) for k in FIELDS if k!='phase'}
        if not all(math.isfinite(z) for z in v.values()):
            raise ValueError('Non-finite lens data')
        expected=min(.1,v['engine_dt'] if legacy else v['update_dt'])
        if (min(v['engine_dt'],v['update_dt'],v['visual_dt'])<0 or (inject and v['engine_dt']!=0)
                or abs(v['visual_dt']-expected)>1.1e-6):
            raise ValueError('Playback clock does not match selected policy')
        if not (v['min_x']<=v['screen_x']<=v['max_x'] and v['min_y']<=v['screen_y']<=v['max_y']):
            raise ValueError('Inverted projection bounds')
        if phase!='play' and not first_result:
            continue
        if aircraft and (v['min_x']==v['max_x'] or v['min_y']==v['max_y']):
            raise ValueError('Missing aircraft projection bounds')
        if game.get('output_w') or game.get('output_h'):
            w,h=(1920,1080) if offscreen else (int(game['output_w']),int(game['output_h']))
            if min(w,h)<1:
                raise ValueError('Missing screen dimensions')
            v['borders']=(v['min_x']*w,(1-v['max_x'])*w,v['min_y']*h,(1-v['max_y'])*h)
        if game.get('distance_m'):
            v['distance']=float(game['distance_m'])
            if not math.isfinite(v['distance']):
                raise ValueError('Missing course position')
        samples.append(v)
        played+=int(not first_result)
    expected_phases=['countdown','play'] if limited else ['countdown','play','result']
    if (transitions!=expected_phases or not played or counts or steps!=total or
            samples[-1]['tick']!=total or len(samples)<2 or samples[-2]['tick']>=total):
        raise ValueError('Missing play, terminal step or result transition')
    car=sport in (0,6)
    def lost(v):
        return (v['min_x']<=0 or v['min_y']<=0 or v['max_x']>=1 or v['max_y']>=1 or v['depth']<=.01
                or ((car or aircraft) and v['eye_z']>=0))
    playing=samples[:played]
    clipped=[v for v in playing if lost(v)]
    first=clipped[0] if clipped else samples[-1] if lost(samples[-1]) else None
    center=max(abs(v['screen_x']-.5) for v in samples)
    zero=sum(v['visual_dt']<=0 for v in playing)
    nearest=None
    if all('borders' in v for v in samples):
        margins=tuple(min(v['borders'][k] for v in samples) for k in range(4))
        ix=margins.index(min(margins))
        witness=min(samples,key=lambda v:v['borders'][ix])
        edges=('left','right','bottom','top')
        nearest=dict(edge=edges[ix],min_px=dict(zip(edges,[round(m,2) for m in margins])),
                     frame=int(witness['frame']),time_s=round(witness['tick']/120,5),
                     position_m=witness.get('distance'))
    return dict(offscreen=offscreen,status='fail' if first or zero else 'review',sport=sport,policy=policy,
                subject='rally_box' if car else 'aircraft_extremities' if aircraft else 'pivot_only',
                nearest_border=nearest,partial=partial,source=info['source'],
                steps=total,play_frames=played,play_outside=len(clipped),
                transition_outside=None if limited else lost(samples[-1]),zero_visual_steps=zero,
                first_outside_frame=int(first['frame']) if first else None,
                first_outside_s=round(first['tick']/120,5) if first else None,
                max_abs_center_x_error=round(center,5),
                engine_clock_s=round(math.fsum(v['engine_dt'] for v in playing),6),
                update_clock_s=round(math.fsum(v['update_dt'] for v in playing),6),
                visual_clock_s=round(math.fsum(v['visual_dt'] for v in playing),6),
                first_control_frame=int(samples[0]['frame']),
                transition_frame=None if limited else int(samples[-1]['frame']))


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('runs',nargs='+')
    args=p.parse_args()
    codes=[]
    for name in args.runs:
        try:
            item=review(evidence(name))
            codes.append(1 if item['status']=='fail' else 3)
        except (ValueError,KeyError,IndexError,TypeError,OSError,csv.Error) as err:
            item=dict(status='incomplete',reason=str(err))
            codes.append(2)
        print(json.dumps(dict(run=name,**item),ensure_ascii=False))
    return 2 if 2 in codes else min(codes)


if __name__=='__main__':
    sys.exit(main())
