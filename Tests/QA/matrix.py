#!/usr/bin/env python3
"""A fixed-build 3 × 2 × 2 Metal study. Only 'next' and 'batch' can launch games."""
import sys
sys.dont_write_bytecode = True
import argparse
import fcntl
import itertools
import json
import hashlib
from pathlib import Path
import re
import subprocess
from types import SimpleNamespace

import metal
import qa_report
from session_review import assess, player_events

ROUTES=('rally','bike-tour','plane-tour')
PACES=('default','swap1','swap2','software')
CASES={f"{path}-{q}-{'full' if full else 'window'}":
       dict(path=path,quality=q,fullscreen=full)
       for full,q,path in itertools.product((False,True),('native','scaled'),ROUTES)}
ATTEMPT=re.compile(r'attempt-([0-9]{4})')
RAW=('frames.csv','memory.csv','events.ndjson.gz','metal.jsonstream','events.tsv')


def make_plan(identity,routes,pace):
    version=identity['product_version']
    if (not metal.VERSION.fullmatch(version) or identity['bundle_identifier']!=metal.IDENTIFIER
            or any(not re.fullmatch('[0-9a-f]{64}',identity[k]) for k in ('manifest_sha256','app_sha256'))
            or not routes or not set(routes)<=set(ROUTES) or pace not in PACES):
        raise ValueError('Invalid plan settings')
    version_tuple=tuple(map(int,re.match(r'^(\d+)\.(\d+)\.(\d+)',version).groups()))
    if version_tuple<=(0,1,6) and set(routes)-{'rally'}:
        raise ValueError('Tour routes were not implemented in this build')
    if version_tuple<=(0,1,9) and 'bike-tour' in routes:
        raise ValueError('Bike tour was not implemented in this build')
    return dict(schema=1,identity=identity,routes=[r for r in ROUTES if r in routes],pace=pace,
                loops=4,launch='launchservices',goals=qa_report.GOALS,cases=CASES)


def initialize(app,out,routes,pace):
    _,identity=metal.verify_app(app)
    plan=make_plan(identity,routes,pace)
    if out is not None:
        root=metal.evidence_path(out)
        root.mkdir(parents=True,exist_ok=False)
        metal.write_json(root/'matrix.json',plan)
    return plan


def read_plan(root):
    source=metal.evidence_path(root/'matrix.json')
    plan=json.loads(source.read_text())
    if plan!=make_plan(plan['identity'],plan['routes'],plan['pace']):
        raise ValueError('Unsupported or altered plan')
    return plan


def attempts(root,key):
    base=metal.evidence_path(root/'runs'/key)
    if not base.exists():
        return []
    found=[]
    for p in sorted(base.iterdir()):
        if not ATTEMPT.fullmatch(p.name) or p.is_symlink() or not p.is_dir():
            raise ValueError('Unexpected entry in matrix run directory')
        found.append(p)
    return found


def check_files(folder):
    # Never follow a substituted evidence file when recovering or reading a report.
    if any(p.is_symlink() or not p.is_file() for p in folder.iterdir()):
        raise ValueError('Non-regular entry in attempt')


def pinned_files(folder):
    check_files(folder)
    files={}
    for name in (*RAW,'capture.json','summary.json','presented.csv'):
        digest=hashlib.sha256()
        with (folder/name).open('rb') as f:
            for block in iter(lambda:f.read(1024*1024),b''):
                digest.update(block)
        files[name]=digest.hexdigest()
    return files


def adopt(root,plan,key,source):
    """Reference a finished, independently recorded 1+3 session without moving it."""
    source=metal.evidence_path(source)
    with metal.evidence_path(root/'matrix.json').open('rb') as lock:
        fcntl.flock(lock,fcntl.LOCK_EX|fcntl.LOCK_NB)
        if read_plan(root)!=plan or source.is_relative_to(root) or (source/'adopted.json').exists():
            raise ValueError('Expected separate original capture')
        _,dest=choose(root,plan,key)
        saved=pinned_files(source)
        record=read_attempt(source,plan,key)
        if record['status']=='incomplete':
            raise ValueError('Incompatible or incomplete existing run: '+str(record['issues']))
        dest.mkdir(parents=True)
        metal.write_json(dest/'adopted.json',{'source':str(source.relative_to(metal.ROOT)),'files':saved})
        return key,record


def read_attempt(folder,plan,key):
    try:
        check_files(folder)
        provenance=None
        if (folder/'adopted.json').is_file():
            provenance=json.loads((folder/'adopted.json').read_text())
            folder=metal.evidence_path(metal.ROOT/provenance['source'])
            if pinned_files(folder)!=provenance['files']:
                raise ValueError('Original capture changed')
        capture=json.loads((folder/'capture.json').read_text())
        candidates=[folder/'summary.json']
        candidates.extend(sorted((f for f in folder.glob('summary-review-*.json')
            if re.fullmatch(r'summary-review-\d+\.json',f.name)),key=lambda p:int(p.stem.split('-')[-1])))
        summary=None
        for path in candidates:
            try:
                summary=json.loads(path.read_text())
                break
            except (FileNotFoundError,json.JSONDecodeError):
                continue
        if summary is None:
            return dict(status='incomplete',issues=['analysis_not_finalized'],recoverable=True)
        if summary['run_config']!={k:v for k,v in capture.items() if k not in ('app','command')}:
            raise ValueError('Capture and report disagree')
        result=assess(summary,player_events(folder/'events.tsv'),dict(CASES[key],pace=plan['pace']),
                      plan['identity'],folder/'frames.csv')
        result['summary_file']=path.name
        if provenance:
            result['adopted_from']=provenance['source']
        if not all((folder/p).is_file() and (folder/p).stat().st_size for p in (*RAW,
                path.name.replace('summary','presented').replace('.json','.csv'))):
            result['issues'].append('missing_raw_evidence')
            result.update(status='incomplete',all_four_timing_gates_met=None)
        return result
    except (ValueError,TypeError,KeyError,IndexError,OSError,AttributeError) as e:
        return dict(status='incomplete',issues=['invalid_or_interrupted_attempt_'+type(e).__name__])


def report(root,plan):
    result=dict(identity=plan['identity'],pace=plan['pace'],cases={},
                scope='Per-launch timing only. Review visibility, repeated stalls, physical iPhone, long play and picture separately.')
    warnings=set()
    profiles={}
    for key,spec in CASES.items():
        enabled=spec['path'] in plan['routes']
        items=[]
        for folder in attempts(root,key):
            entry=read_attempt(folder,plan,key)
            items.append(dict(entry,directory=folder.name))
        latest=items[-1] if items else {}
        status=latest.get('status','pending' if enabled else 'unavailable')
        case={'status':status,'attempts':items,'enabled':enabled}
        result['cases'][key]=case
        if items and not enabled:
            warnings.add('unexpected_attempts_on_unavailable_route')
        if len(items)>1:
            warnings.add('preserve_and_review_earlier_attempts')
        if status not in ('fail','review'):
            continue
        render=latest['rendering']
        for tag,value in [('route_'+spec['path'],latest['survey']),('device_environment',latest['environment']),('pacing',render['pace']),
                          (spec['quality']+'_rendering',(render['pipeline'],render['upscaler'])),
                          ('display_'+str(spec['fullscreen']),latest['runs'][0]['metal_output_pixels'])]:
            if profiles.setdefault(tag,value)!=value:
                warnings.add('inconsistent_'+tag)
    cases=result['cases']
    result['next_pending']=next((k for k,v in cases.items() if v['status']=='pending'),None)
    result['review']=sorted(warnings)
    result['timing_groups_meeting_1_plus_3']=sum(bool(c['attempts'] and
        c['attempts'][-1].get('all_four_timing_gates_met')) for c in cases.values())
    result['recorded_runs_complete']=all(c['enabled'] and c['status'] in ('fail','review') for c in cases.values())
    result['status']=('fail' if any(c['status']=='fail' for c in cases.values())
                      else 'review' if result['recorded_runs_complete'] else 'incomplete')
    return result


def choose(root,plan,key=None,retry=False):
    if retry and not key:
        raise ValueError('--retry requires --case')
    if key is None:
        key=next((k for k,s in CASES.items()
                  if s['path'] in plan['routes'] and not attempts(root,k)),None)
        if key is None:
            return None
    if key not in CASES or CASES[key]['path'] not in plan['routes']:
        raise ValueError('Case not enabled in this build')
    old=attempts(root,key)
    if bool(old)!=retry:
        raise ValueError('Use --case with --retry only for a previous attempt')
    index=int(old[-1].name.split('-')[1])+1 if old else 1
    if index>9999:
        raise ValueError('Attempt limit exceeded')
    dest=metal.evidence_path(root/'runs'/key/f'attempt-{index:04d}')
    return key,dest


def execute(root,plan,key=None,retry=False,recover=False):
    """One locked attempt or offline recovery. Never average, resume or overwrite a partial process."""
    with metal.evidence_path(root/'matrix.json').open('rb') as lock:
        fcntl.flock(lock,fcntl.LOCK_EX|fcntl.LOCK_NB)
        if read_plan(root)!=plan:
            raise ValueError('Plan changed')
        return run_locked(root,plan,key,retry,recover)


def pending(root,plan,group):
    if group not in ('window','full','all'):
        raise ValueError('Choose window, full or all')
    return [k for k,v in CASES.items() if v['path'] in plan['routes'] and
            (group=='all' or k.endswith('-'+group)) and not attempts(root,k)]


def batch(root,plan,group):
    """One process at a time, original attempts only, no recovery or retry."""
    completed=[]
    with metal.evidence_path(root/'matrix.json').open('rb') as lock:
        fcntl.flock(lock,fcntl.LOCK_EX|fcntl.LOCK_NB)
        for key in pending(root,plan,group):
            if read_plan(root)!=plan:
                raise ValueError('Plan changed')
            print('Starting',key,flush=True)
            item=run_locked(root,plan,key)
            completed.append(item)
            entry=item[1]
            print(key,entry['status'],entry['issues'],entry.get('review',[]),flush=True)
            if entry['status']=='incomplete':
                print('Paused on incomplete evidence. Review this attempt before resuming.',flush=True)
                break
    return completed


def run_locked(root,plan,key,retry=False,recover=False):
    """Caller holds the exclusive lock on this exact plan."""
    if recover:
        history=attempts(root,key)
        if not history or not read_attempt(history[-1],plan,key).get('recoverable'):
            raise ValueError('No finished capture awaiting analysis')
        dest=history[-1]
    else:
        picked=choose(root,plan,key,retry)
        if not picked:
            return None
        key,dest=picked
        app=metal.ROOT/'Builds'/plan['identity']['product_version']/'ALTITUDE.app'
        opts=SimpleNamespace(action='run',app=app,out=dest,expected_identity=plan['identity'],
              loops=4,timeout=600,launchservices=True,pace=None if plan['pace']=='default' else plan['pace'],
              **CASES[key])
        metal.capture(opts)
    check_files(dest)
    qa_report.analyze(dest)
    return key,read_attempt(dest,plan,key)


def display(result):
    identity=result['identity']
    print('ALTITUDE',identity['product_version'], identity['app_sha256'])
    for k,v in result['cases'].items():
        print(k,v['status'],len(v['attempts']))
        for attempt in v['attempts']:
            print(' ',attempt['directory'],attempt['status'],attempt.get('issues',[]),attempt.get('review',[]))
            for r in attempt.get('runs',[]):
                m=r.get('on_glass')
                if not m:
                    print('   ',r['index'],'No usable Metal samples')
                    continue
                print(f"    {r['index']} {r['attempt']} {m['fps']:.2f} FPS "
                      f"P95 {m['p95_ms']:.3f} P99 {m['p99_ms']:.3f} ms ≥50 {m['ge50ms']}")
                for stall in r['stalls']:
                    print(f"      {stall['at_s']:.3f} s ~{stall['estimated_distance_m']:.1f} m "
                          f"{stall['duration_ms']:.3f} ms",stall['conditions'],stall['focus_nearby'])
    print('Timing groups',result['timing_groups_meeting_1_plus_3'],'/ 12',
          'next',result['next_pending'],'overall',result['status'],result['review'])


def main():
    p=argparse.ArgumentParser(description=__doc__)
    subs=p.add_subparsers(dest='action',required=True)
    init=subs.add_parser('plan',help='Read-only preview. Add --out to create an immutable plan in a new directory.')
    init.add_argument('--app',type=Path,required=True)
    init.add_argument('--out',type=Path)
    init.add_argument('--routes',nargs='+',choices=ROUTES,default=['rally'])
    init.add_argument('--pace',choices=PACES,default='default')
    group=subs.add_parser('batch',help='Run only unattempted cases serially. Stops at an incomplete capture.')
    group.add_argument('--out',required=True,type=Path)
    group.add_argument('--group',required=True,choices=('window','full','all'))
    group.add_argument('--preview',action='store_true',help='Only list pending cases. Launch nothing.')
    for name in ('next','report','recover','adopt'):
        cmd=subs.add_parser(name)
        cmd.add_argument('--out',required=True,type=Path)
        if name=='report':
            cmd.add_argument('--json',action='store_true',help='Print full machine-readable results to stdout')
            cmd.add_argument('--save',action='store_true',help='Also create a numbered JSON report')
        else:
            cmd.add_argument('--case',choices=CASES,required=name!='next')
            if name=='adopt':
                cmd.add_argument('--source',required=True,type=Path)
            if name=='next':
                cmd.add_argument('--retry',action='store_true',help='One new process, preserving prior attempts')
    a=p.parse_args()
    if a.action=='plan':
        data=initialize(a.app,a.out,a.routes,a.pace)
        print(json.dumps(data,indent=2,ensure_ascii=False))
        return 0
    root=metal.evidence_path(a.out)
    plan=read_plan(root)
    if a.action=='batch':
        if a.preview:
            print(json.dumps(pending(root,plan,a.group)))
            return 0
        done=batch(root,plan,a.group)
        if not done:
            print('No pending cases in this group. Review earlier attempts with report.')
            return 2
        outcomes={record['status'] for _,record in done}
        return 2 if 'incomplete' in outcomes else 1 if 'fail' in outcomes else 3
    if a.action=='report':
        data=report(root,plan)
        if a.save:
            for n in range(1,10000):
                try:
                    metal.write_json(root/f'report-{n:04d}.json',data)
                    break
                except FileExistsError:
                    continue
            else:
                raise ValueError('Report number exhausted')
        if a.json:
            print(json.dumps(data,indent=2,ensure_ascii=False,allow_nan=False))
        else:
            display(data)
    else:
        item=(adopt(root,plan,a.case,a.source) if a.action=='adopt' else
              execute(root,plan,a.case,getattr(a,'retry',False),a.action=='recover'))
        if not item:
            print('No unattempted enabled case. Inspect report for interrupted or failed cases.')
            return 2
        key,data=item
        print(key,data['status'],data['issues'],data.get('review',[]))
    return {'fail':1,'incomplete':2,'review':3}[data['status']]


if __name__=='__main__':
    try:
        sys.exit(main())
    except (OSError,ValueError,KeyError,TypeError,RuntimeError,subprocess.SubprocessError) as e:
        print('No automatic retries.',str(e),file=sys.stderr)
        sys.exit(2)
