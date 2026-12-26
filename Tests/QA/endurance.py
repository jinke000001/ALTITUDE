#!/usr/bin/env python3
"""Same-build, one-process Metal endurance check. Only 'run' launches the app."""
import sys
sys.dont_write_bytecode=True
import argparse
import csv
import fcntl
import json
import math
from pathlib import Path
import re
from statistics import median
import subprocess
from types import SimpleNamespace

import matrix
import metal
from qa_report import analyze, num, timing
from session_review import assess, player_events


def options(plan,key,dest,loops):
    case=matrix.CASES[key]
    if case['path'] not in plan['routes'] or not 5<=loops<=400:
        raise ValueError('Choose an enabled route and 5–400 complete laps')
    identity=plan['identity']
    return SimpleNamespace(action='run',app=metal.ROOT/'Builds'/identity['product_version']/'ALTITUDE.app',
        out=metal.evidence_path(dest),expected_identity=identity,loops=loops,
        timeout=max(7200,loops*120),launchservices=True,
        pace=None if plan['pace']=='default' else plan['pace'],**case)


def segment_pair(presented,memory,laps):
    """Compare a common distance span, not differing positions at minute 1 and 60."""
    regions={1:[],laps:[]}
    prior={}
    complete=set()
    with presented.open(encoding='utf-8-sig') as f:
        for row in csv.DictReader(f):
            lap=int(row['run'])
            if lap not in regions:
                continue
            distance=num(row['estimated_distance_m'])
            if 100<=distance<400:
                if lap in complete or (not regions[lap] and prior.get(lap,100)>=100):
                    return None
                start,end=num(row['start_unix_ms']),num(row['end_unix_ms'])
                dt=num(row['interval_ms'])
                if dt<=0 or abs((end-start)-dt)>.02:
                    return None
                regions[lap].append((start,end,dt,distance))
            elif regions[lap]:
                if distance<100:
                    return None
                complete.add(lap)
            prior[lap]=distance
    if len(complete)!=2:
        return None
    with memory.open(encoding='utf-8-sig') as f:
        raw=[(num(r['unix_ms']),int(r['phys_footprint_bytes'])/1048576,r['proc_start_abstime'])
             for r in csv.DictReader(f)]
    if len({t[2] for t in raw})!=1:
        return None
    def stats(n):
        rows=regions[n]
        lo,hi=rows[0][0],rows[-1][1]
        values=[size for stamp,size,_ in raw if lo<=stamp<hi and size>0]
        return dict(run=n,estimated_first_m=rows[0][3],estimated_last_m=rows[-1][3],
                    timing=timing([r[2] for r in rows]),memory_samples=len(values),
                    footprint_mib=median(values) if values else None)
    first,last=stats(1),stats(laps)
    if first['footprint_mib'] is None or last['footprint_mib'] is None:
        return None
    return dict(estimated_from_m=100,estimated_until_m=400,first=first,last=last,
                footprint_delta_mib=last['footprint_mib']-first['footprint_mib'],
                timing_delta={k:last['timing'][k]-first['timing'][k] for k in ('fps','p95_ms','p99_ms')})


def grade(summary,events,spec,identity,pair):
    laps=summary['run_config']['loops']
    if type(laps) is not int or not 5<=laps<=400:
        raise ValueError('A separate long run is required')
    result=assess(summary,events,spec,identity,laps=laps)
    rows=summary['runs']
    controlled=math.fsum(num(r['gameplay_s']) for r in rows)
    elapsed=(num(rows[-1]['until_unix_ms'])-num(rows[0]['from_unix_ms']))/1000 if rows else 0
    long=summary.get('long_session')
    problems=[]
    if any(num(b['from_unix_ms'])<num(a['until_unix_ms']) for a,b in zip(rows,rows[1:])):
        problems.append('overlapping_or_reordered_laps')
    if controlled<3600 or elapsed<3600 or not long:
        problems.append('less_than_one_hour_of_controlled_play')
    elif (abs(num(long['play_s'])-controlled)>.001 or abs(num(long['wall_s'])-elapsed)>.001):
        problems.append('inconsistent_long_session_clock')
    if not pair:
        problems.append('missing_same_segment_memory_or_timing')
    if problems:
        result['issues']=sorted(set(result['issues']+problems))
        result.update(status='incomplete',all_lap_timing_gates_met=None)
    result.update(laps=len(rows),controlled_s=controlled,first_control_to_last_exit_s=elapsed,
                  matched_segment=pair,long_session=long,
                  scope='Automated same-route run only. Check Finder, phone, switches, logs, memory trend and visuals independently.')
    return result


def read_report(folder,plan,key,summary_name):
    if not re.fullmatch(r'summary(?:-review-\d+)?\.json',summary_name):
        raise ValueError('Unexpected analysis name')
    matrix.check_files(folder)
    capture=json.loads((folder/'capture.json').read_text())
    summary=json.loads((folder/summary_name).read_text())
    if summary['run_config']!={k:v for k,v in capture.items() if k not in ('app','command')}:
        raise ValueError('Report and capture disagree')
    presented=summary_name.replace('summary','presented').replace('.json','.csv')
    if not all((folder/p).is_file() and (folder/p).stat().st_size for p in (*matrix.RAW,presented)):
        raise ValueError('Missing raw evidence')
    pair=segment_pair(folder/presented,folder/'memory.csv',capture['loops'])
    report=grade(summary,player_events(folder/'events.tsv'),dict(matrix.CASES[key],pace=plan['pace']),
                 plan['identity'],pair)
    report.update(summary_file=summary_name,case=key)
    return report


def main():
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('action',choices=('preview','run','report','recover'))
    ap.add_argument('--matrix',required=True,type=Path)
    ap.add_argument('--case',choices=matrix.CASES,required=True)
    ap.add_argument('--out',required=True,type=Path)
    ap.add_argument('--loops',type=int,default=62,help='preview/run only. 62 laps target ≥60 minutes of control.')
    ap.add_argument('--summary',default='summary.json',help='report only, e.g. summary-review-1.json')
    ap.add_argument('--save',action='store_true',help='Save a new, numbered comparison after analysis')
    args=ap.parse_args()
    root=metal.evidence_path(args.matrix)
    dest=metal.evidence_path(args.out)
    if dest.is_relative_to(root) or root.is_relative_to(dest):
        ap.error('Use a separate evidence directory outside the 1+3 matrix')
    plan=matrix.read_plan(root)
    opts=options(plan,args.case,dest,args.loops)
    summary=args.summary
    if args.action in ('preview','run') and dest.exists():
        raise FileExistsError('Use a new capture directory')
    if args.action=='preview':
        _,_,meta=metal.target(opts,dest)
        print(json.dumps(dict(meta,timeout_s=opts.timeout,launch='launchservices',launched=False),indent=2))
        return 0
    if args.action in ('run','recover'):
        with (root/'matrix.json').open('rb') as lock:
            fcntl.flock(lock,fcntl.LOCK_EX|fcntl.LOCK_NB)
            if matrix.read_plan(root)!=plan:
                raise ValueError('Plan changed')
            if args.action=='run':
                metal.capture(opts)
            matrix.check_files(dest)
            summary=analyze(dest)['summary_file']
    data=read_report(dest,plan,args.case,summary)
    if args.save:
        for n in range(1,10000):
            try:
                metal.write_json(dest/f'hour-{n:04d}.json',data)
                break
            except FileExistsError:
                continue
        else:
            raise ValueError('Report number exhausted')
    print(json.dumps(data,indent=2,ensure_ascii=False,allow_nan=False))
    return {'fail':1,'incomplete':2,'review':3}[data['status']]


if __name__=='__main__':
    try:
        sys.exit(main())
    except (OSError,ValueError,TypeError,KeyError,IndexError,RuntimeError,subprocess.SubprocessError) as e:
        print('No automatic restart.',str(e),file=sys.stderr)
        sys.exit(2)
