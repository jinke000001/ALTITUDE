#!/usr/bin/env python3
"""Independently reconstruct the 15-gate bowl or 83-gate north course."""
import sys
sys.dont_write_bytecode=True
from collections import defaultdict
import csv
import json
import argparse
from course_gates import Gate
from sports import digest, fields, locate, num, rows, scan

COURSE=tuple(zip((87,152,217,288,369,449,525,596,675,742,816,884,952,1029,1100),
               (7,-5.5,6,-7,7,-6.5,5,-7,6,-6,7,-6.5,4,-6,5)))
INNER=1.85
WIDTH=5.5
RADIUS=.27
END=1150
# Authoring coordinates at 547427e. Thresholds and fork decisions are
# recomputed on the recorded chord, without consulting the game callbacks.
PREFIX=5260
NORTH=tuple(zip((
    90,167,239,306,371,449,536,607,672,734,820,915,986,1051,1117,1184,1265,1341,1417,1489,
    1558,1635,1723,1820,1894,1959,2022,2102,2186,2280,2361,2435,2502,2564,2637,2729,2809,2876,2940,3006,
    3087,3174,3258,3338,3414,3490,3566,3646,3740,3820,3896,3962,4025,4106,4195,4273,4349,4416,4479,4544,
    4622,4711,4801,4881,4947,5010,5091,5178),(
    6,-6,7,-6,6,-7,8,-7,6,-6,7,-8,7,-6,6,-6,7,14,6,14,
    6,13,6,-8,7,-6,6,-7,8,-9,8,-7,6,-6,7,-9,7,-6,6,-7,
    8,-7,-14,-6,-14,-6,-14,-7,8,-7,7,-6,6,-7,8,-8,7,-6,6,-6,
    7,-9,9,-7,6,-6,7,-6)))+tuple((s+PREFIX,x) for s,x in COURSE)
BLUE=dict(zip((*range(16,22),*range(42,48)),(-13,-19,-17,-19,-16,-9,9,16,19,17,19,13)))


def crossing(a,b,n,full=False):
    """Intersect step chord with a station plane, including misses outside the posts."""
    s,x=(NORTH if full else COURSE)[n]
    gate=Gate(str(n+1),(x,0,s),(0,0,1),(1,0,0),34,1)
    u=gate.fraction((a[1],0,a[0]),(b[1],0,b[0]))
    if u is None:
        raise ValueError('No forward crossing')
    after=(1-u)*a[1]+u*b[1]
    shelf=full and n in BLUE and abs(after-BLUE[n])<abs(after-x)
    dev=after-(BLUE[n] if shelf else x)
    return dict(n=n+1,s=s,shelf=shelf,deviation_m=dev,inside=abs(dev)<=WIDTH,inner=abs(dev)<=INNER,
                post=abs(abs(dev)-WIDTH)<RADIUS,fraction=u)


def verify(samples,events,full=False):
    course=NORTH if full else COURSE
    stations=(22,48) if full else (5,10)
    length=END+(PREFIX if full else 0)
    total=len(course)
    prior=(0,0)
    gates=[]
    problems=set()
    resets=0
    contacts=[]
    split_ticks=[]
    finish_tick=None
    size=0
    for i,r in enumerate(samples):
        if int(r['tick'])!=i or int(r['sport'])!=1:
            raise ValueError('Unsupported tick or discipline')
        size+=1
        pos=(num(r['s_m']),num(r['offset_m']))
        speed=num(r['speed_mps'])
        new=int(r['resets'])
        hit=num(r['impact'])>.04
        if not (0<=pos[0]<=length+.001 and abs(pos[1])<=25.001 and speed>=0):
            problems.add('ski_out_of_bounds')
        if new!=resets:
            # The first sample contains one physics step after the relocation.
            floor=course[len(gates)-1][0]+.03 if gates else 0
            target=min(prior[0],max(floor,prior[0]-11*(new-resets)))
            if new<resets or abs(pos[0]-target)>.05 or speed>.10 or int(r['clear'])!=1:
                problems.add('ski_reset_unexpected_advance_or_speed')
            resets=new
        elif pos[0]<prior[0]:
            problems.add('ski_progress_regression')
        elif len(gates)<total and prior[0]<course[len(gates)][0]<=pos[0]:
            g=crossing(prior,pos,len(gates),full)
            g.update(tick=i+1,speed_mps=speed,impact=hit,crossing_s=(i+g['fraction'])/120)
            # A berm impact can coincide with crossing the plane well away from the pole.
            if (g['post'] and not hit) or (not g['post'] and hit and abs(pos[1])<22):
                problems.add('ski_post_contact')
            gates.append(g)
            if len(gates) in stations:
                split_ticks.append(i+1)
        if int(r['sector'])!=len(split_ticks):
            problems.add('ski_sector')
        if hit:
            contacts.append(i+1)
        if pos[0]>=length and finish_tick is None:
            finish_tick=i+1
        prior=pos
    logged=events.get('ski-gate',[])
    if len(logged)!=len(gates):
        problems.add('ski_gate_count')
    for g,v in zip(gates,logged):
        if (full and v.get('shelf')!=str(g['shelf'])) or (not full and 'shelf' in v):
            problems.add('ski_choice')
        if ('inside' in v and v['inside']!=str(g['inside'])):
            problems.add('ski_inside_marker')
        if (g['n']!=int(v['n']) or g['s']!=num(v['s']) or str(g['inner'])!=v['tight']
                or str(g['post'])!=v['post'] or abs(g['deviation_m']-num(v['offset']))>.00061
                or abs(g['speed_mps']-num(v['v']))>.0051 or abs(g['tick']/120-num(v['t']))>.00056):
            problems.add('ski_gate_geometry_or_clock')
    if [(int(v['n']),int(v['tick'])) for v in events.get('split',[])]!=list(enumerate(split_ticks,1)):
        problems.add('ski_split_ticks')
    broad=sum(g['inside'] for g in gates)
    inner=sum(g['inner'] for g in gates)
    summary=events.get('ski-finish',[])
    score=events.get('finish',[])
    rule3=any('inside' in v for v in logged)
    def counts(meta,at):
        missed=sum(not x['inside'] for x in gates[:at])
        struck=sum(x['post'] for x in gates[:at])
        if int(meta.get('misses',-1))!=missed or int(meta.get('posts',-1))!=struck:
            problems.add('ski_gate_counts_from_geometry')
    if rule3:
        for split in events.get('split',[]):
            counts(split,stations[int(split['n'])-1])
        for row in [*summary,*score]:
            counts(row,total)
    if summary or score or finish_tick is not None:
        if len(summary)!=1 or len(score)!=1 or len(gates)!=total or finish_tick!=size:
            problems.add('ski_finish_count')
        elif (int(summary[0]['peakGate'])!=total or summary[0]['broad']!=f'{broad}/{total}'
                or summary[0]['tight']!=f'{inner}/{total}' or abs(num(summary[0]['t'])-size/120)>.00056
                or num(score[0]['exit'])!=inner or int(score[0]['hits'])!=len(contacts)):
            problems.add('ski_finish_metric')
    return dict(steps=size,full=full,end_distance_m=prior[0],inner=inner,broad=broad,misses=len(gates)-broad,gates=gates,
                blue_gates=sum(g['shelf'] and g['inside'] for g in gates),
                post_contacts=sum(g['post'] for g in gates),impact_ticks=contacts,resets=resets,
                posts_inside=sum(g['post'] and g['inside'] for g in gates),
                posts_outside=sum(g['post'] and not g['inside'] for g in gates),
                max_plane_to_tick_ms=max((1000*(g['tick']/120-g['crossing_s']) for g in gates),default=None),
                splits=split_ticks,finished=finish_tick is not None,issues=sorted(problems))


def inspect(case):
    _,root=locate(case)
    general=scan(case)
    events=defaultdict(lambda:defaultdict(list))
    samples=defaultdict(list)
    for row in rows(root/'events.tsv','run type value'):
        if row['type'] in ('ski-gate','ski-finish','finish','split'):
            events[int(row['run'])][row['type']].append(fields(row['value']))
    for row in rows(root/'axes.csv','run tick sport sector clear resets impact speed_mps offset_m s_m'):
        if int(row['sport'])==1:
            samples[int(row['run'])].append(row)
    if not samples:
        raise ValueError('No 120 Hz ski records')
    if any(digest(root/name)!=sha for name,sha in general['sha256'].items()):
        raise ValueError('Session changed during review')
    out=[]
    for run in general['runs']:
        if run['sport']!=1:
            continue
        check=verify(samples[run['run']],events[run['run']],run['full'])
        check['issues']=sorted(set(check['issues']+run['issues']))
        out.append(dict(run=run['run'],sources=run['source_counts'],**check))
    status='fail' if general['issues'] or any(o['issues'] for o in out) else (
        'review' if out and all(o['finished'] for o in out) else 'partial')
    return dict(status=status,session=case,sha256=general['sha256'],course='547427e' if any(r['full'] for r in out) else 'd2340bb',
                session_issues=general['issues'],physical_iphone_verified=False,runs=out)


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('session',help='one closed version/session directory under Evidence')
    args=p.parse_args()
    try:
        data=inspect(args.session)
    except (ValueError,KeyError,OSError,csv.Error,OverflowError,IndexError) as e:
        print('Incomplete or incompatible capture ('+type(e).__name__+').',file=sys.stderr)
        return 2
    print(json.dumps(data,ensure_ascii=False,indent=2,allow_nan=False))
    return {'review':3,'partial':2,'fail':1}[data['status']]


if __name__=='__main__':
    sys.exit(main())
