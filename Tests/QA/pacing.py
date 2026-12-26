"""Read-only comparison of raw Metal intervals, GPU work and neighboring presentations."""
import argparse
import csv
import gzip
import json
from pathlib import Path
import re
from statistics import median
from qa_report import GOALS, continuity, num, quantile, read_events, timing
from session_review import conditions, player_events

ROOT=Path(__file__).resolve().parents[2]/'Evidence/QA'
COSTS={'gpu':'Total On-GPU Time','glass_wait':'Wait to land on glass',
       'flight':'In-Flight Total End-to-end','next_wait':'NextDrawable Wait',
       'cpu_flight':'In-Flight CPU End-to-end','gpu_flight':'In-Flight GPU End-to-end'}
PATTERNS={k:re.compile(r'^'+re.escape(v)+r' = ([0-9.]+)ms$',re.M) for k,v in COSTS.items()}


def require(value,reason):
    if not value:
        raise ValueError(reason)


def costs(message):
    result={}
    for name,pattern in PATTERNS.items():
        values=pattern.findall(message)
        require(len(values)==1,'Ambiguous or missing '+name)
        result[name]=num(values[0])
        require(result[name]>=0,'Negative '+name)
    return result


def breakdown(ms,work,hz):
    require(len(ms)==len(work)>0 and min(ms)>0,'Mismatched intervals')
    require(0<hz<1000,'Unavailable display rate')
    # The maximum refresh rate is a reference, never an assumption of a fixed clock.
    def bin_of(v):
        ticks=round(v*hz/1000)
        return str(ticks) if ticks>=1 and abs(v-ticks*1000/hz)<=.1 else 'other'
    ticks=[bin_of(v) for v in ms]
    def stats(indices):
        data=[work[i] for i in indices]
        if not data:
            return None
        return {k:dict(p50=median(d[k] for d in data),p95=quantile(sorted(d[k] for d in data),.95))
                for k in COSTS}
    def group(ids):
        adjacent=[i for i in ids if (i>0 and ticks[i-1]=='1') or (i+1<len(ms) and ticks[i+1]=='1')]
        return dict(n=len(ids),adjacent_one_tick=len(adjacent),current_ms=stats(ids),
                    following_ms=stats(i+1 for i in ids if i+1<len(ms)))
    bins={key:group([i for i,t in enumerate(ticks) if t==key]) for key in sorted(set(ticks))}
    excess={}
    for p in [95,99]:
        limit=GOALS['p%d_ms_max'%p]
        slow=sum(x>limit for x in ms)
        permitted=len(ms)*(100-p)//100
        excess[str(p)]=dict(limit_ms=limit,above=slow,allowed=permitted,
                            reduce_by_at_fixed_count=max(0,slow-permitted))
    return dict(reference_hz=hz,bins=bins,overall_ms=stats(range(len(ms))),percentile_budget=excess)


def work_by_interval(path,pid,active):
    result={}
    with gzip.open(path/'events.ndjson.gz','rt') as f:
        for line in f:
            event=json.loads(line)
            require(event['processID']==pid,'Wrong signpost PID')
            if event['signpostName']!='OnGlassDrawableInterval':
                continue
            message=event['eventMessage']
            a,b=map(int,re.findall(r'(?:begin|end)_time\D+(\d+)',message))
            key=(event['signpostID'],a,b)
            if key not in active:
                continue
            require(key not in result,'Duplicate positive-width interval')
            result[key]=costs(message)
    require(len(result)==len(active),'Missing signposts')
    return result


def read(label):
    require(re.fullmatch(r'[a-zA-Z0-9_-]+(?:\.[a-zA-Z0-9_-]+)*',label),'Expected one evidence name')
    path=ROOT/label
    for leaf in ('capture.json','summary.json','presented.csv','events.tsv','events.ndjson.gz'):
        f=path/leaf
        require(f.resolve()==f and f.is_file(),'Missing or unsafe '+leaf)
    cfg=json.loads((path/'capture.json').read_text())
    summary=json.loads((path/'summary.json').read_text())
    require(summary['run_config']=={k:v for k,v in cfg.items() if k not in ('app','command')},
            'Conflicting run identity')
    historic=cfg['product_version']=='0.1.3' and 'preflight_sha256' not in cfg
    require(cfg['kind']=='player' and cfg['exit']==0 and not cfg.get('timeout') and
            not cfg['executable_changed'] and (historic or cfg['app_sha256']==cfg['preflight_sha256']) and
            cfg['monitor']['finished'] and not cfg['monitor'].get('pid_reused'),'Invalid player capture')
    events=player_events(path/'events.tsv')
    require(not events['recorded'] and events['build']['version']==cfg['product_version'] and
            events['build']['api']=='Metal','Player mismatch or concurrent recording')
    require(cfg['pace']=='default' or events['pace'].split(' / ')[0]==cfg['pace'],'Pace mismatch')
    hz={d['max_fps'] for k in ('before','after') for d in cfg[k]['displays'] if d['builtin'] and d['main']}
    require(len(hz)==1,'Missing or changing internal main display')
    rate=hz.pop()
    issues=[]
    layers,_,_=read_events(path,cfg,issues)
    require(not issues,'Malformed presentation events')
    with (path/'presented.csv').open() as f:
        table=list(csv.DictReader(f))
    runs=summary['runs']
    require(len(runs)==cfg['loops'] and runs,'Missing runs')
    selected=[]
    for run in runs:
        lo,hi=run['from_unix_ms'],run['until_unix_ms']
        frames=[q for rows in layers.values() for q in rows if q.end_ms>lo and q.start_ms<=hi and q.dt_ms>0]
        require(len({f.layer for f in frames})==1,'Missing or ambiguous layer')
        selected.append((run,frames,conditions(events,lo,hi)))
    def key(q):
        return q.layer,q.begin_tick,q.end_tick
    lookup=work_by_interval(path,cfg['pid'],{key(q) for _,frames,_ in selected for q in frames})
    index=0
    output=[]
    for run,frames,state in selected:
        work=[]
        ms=[]
        for q in frames:
            require(index<len(table),'Too few presented rows')
            r=table[index]
            index+=1
            v=lookup[key(q)]
            require((int(r['layer']),int(r['begin_tick']),int(r['end_tick_inclusive']))==key(q)
                    and q.drawable==int(r['drawable']) and r['run']==str(run['run'])
                    and r['sport']==str(run['sport']) and r['attempt']==str(run['index'])
                    and q.gpu_ms==v['gpu']==num(r['gpu_ms']) and abs(num(r['interval_ms'])-q.dt_ms)<1e-7,
                    'Presentation or GPU mismatch')
            work.append(v)
            ms.append(q.dt_ms)
        require(timing(ms)==run['on_glass'],'Different raw percentiles or count')
        problems=summary['issues']+run['issues']
        if continuity(frames) or frames[0].start_ms>run['from_unix_ms'] or frames[-1].end_ms<run['until_unix_ms']:
            problems=problems+['coverage_gap']
        output.append(dict(run=run['run'],issues=problems,window=state,detached=run['detached_flag_count'],
                           on_glass=None if problems else timing(ms),
                           diagnostics=None if problems else breakdown(ms,work,rate)))
    require(index==len(table),'Extra presented rows')
    return dict(folder=label,sha256=cfg['app_sha256'],preflight_verified=not historic,version=cfg['product_version'],pid=cfg['pid'],
                path=cfg['path'],quality=cfg['quality'],fullscreen=cfg['fullscreen'],pace=events['pace'],
                coat=events.get('coat'),mirror=events.get('mirror'),runs=output)


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('folder',nargs='+')
    args=parser.parse_args()
    report=dict(scope='Diagnostics only. All controlled intervals. Bins indicate proximity within 0.1 ms to multiples of the maximum-rate period. Neighboring times do not prove causation.',
                sessions=[read(label) for label in args.folder])
    print(json.dumps(report,indent=2,allow_nan=False))
