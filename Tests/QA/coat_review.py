"""Compare fixed-build reflection diagnostics. No launches. GPU summaries are not FPS."""
import argparse
import bisect
import csv
from datetime import datetime
import json
import math
from pathlib import Path
import re
from statistics import median
import sys
from qa_report import json_stream, num
from session_review import conditions, player_events

ROOT=Path(__file__).resolve().parents[2]/'Evidence/QA'
MODES={'A':('default','default','active','rear'),
       'B':('default','off','active','sky'),
       'C':('off','default','off','sky')}


def expect(ok,label):
    if not ok:
        raise ValueError(label)


def time_ms(stamp):
    return datetime.fromisoformat(stamp.replace('Z','+00:00')).timestamp()*1000


def classify(stats):
    """Reject mixed windows. Distinguish rendered-but-skipped frames explicitly."""
    hits=[]
    for name,key in [('presented','Presented Frame Stats'),('skipped','Skipped Frame Stats')]:
        s=stats[key]
        n=int(s['Frame Count'])
        if not n:
            continue
        gpu=s['On-GPU Walltime Stats']
        cost=num(gpu['Total (ms)'])
        expect(gpu['Count']==n and n>0 and cost>0,'Missing GPU measurement')
        expect(abs(cost/n-num(gpu['Average (ms)']))<1e-4,'Inconsistent GPU average')
        hits.append((name,n,cost))
    return hits[0] if len(hits)==1 else None


def per_second(stream,pid,lo,hi,at):
    """Select at most one raw interval per elapsed second. Keep real interval edges."""
    counts={'partial_or_outside':0,'mixed_or_empty':0,'duplicate_second':0}
    groups={'presented':{},'skipped':{}}
    for r in stream:
        expect(r['PID']==pid,'PID mismatch')
        for layer in r.get('Layers',[]):
            s=layer.get('Performance Stats',{})
            if not s:
                continue
            start=time_ms(s['Start Date'])
            end=time_ms(s['End Date'])
            if start<lo or end>hi or not 750<=end-start<=1250:
                counts['partial_or_outside']+=1
                continue
            cfg=layer['Configuration']
            expect((cfg['Width (pixels)'],cfg['Height (pixels)'])==(1920,1080),'Unexpected Metal layer size')
            local=classify(s)
            if local is None:
                counts['mixed_or_empty']+=1
                continue
            mode,n,total=local
            middle=(start+end)*.5
            sec=math.floor((middle-lo)/1000+.5)
            k=groups[mode]
            item=dict(start_ms=start-lo,end_ms=end-lo,distance=at(middle),cost_ms=total/n,
                      frames=n,total_ms=total,center_ms=middle-lo,
                      class_samples_per_s=n*1000/(end-start))
            if sec in k:
                counts['duplicate_second']+=1
                if abs(k[sec]['center_ms']-1000*sec)<=abs(item['center_ms']-1000*sec):
                    continue
            k[sec]=item
    return groups,counts


def read(label):
    expect(re.fullmatch(r'[a-zA-Z0-9_-]+',label),'Expected one evidence folder name')
    p=ROOT/label
    for leaf in ['capture.json','summary.json','frames.csv','events.tsv','metal.jsonstream']:
        f=p/leaf
        expect(f.resolve()==f and f.is_file(),label+' missing or unsafe '+leaf)
    cfg=json.loads((p/'capture.json').read_text())
    report=json.loads((p/'summary.json').read_text())
    expect(report['run_config']=={k:v for k,v in cfg.items() if k not in ('app','command')},'Conflicting metadata')
    required=dict(kind='player',path='rally',quality='native',fullscreen=False,loops=1,phone_session=False,
                  executable_changed=False,exit=0,launch_method='launchservices')
    expect(all(cfg.get(k)==v for k,v in required.items()),'Expected a finished single automatic native window run')
    expect(cfg['preflight_sha256']==cfg['app_sha256'] and cfg['monitor']['finished'] and
           not cfg.get('timeout') and not cfg['monitor'].get('pid_reused'),'Invalid session identity')
    expect(len(report['runs'])==1,'Expected one run')
    run=report['runs'][0]
    expect(run['exit_phase']=='result' and run['input']==['pilot'] and
           run['player_output']==run['internal_pixels']==[[1920,1080]],'Unexpected controller or dimensions')
    evidence=p/'events.tsv'
    events=player_events(evidence)
    expect(not events['recorded'] and events['finish']==[1] and events['build']['version']==cfg['product_version'],
           'Wrong version, replay, film or finish')
    signature=(cfg['mirror'],cfg['coat'],*events.get('mirror',[]),*events.get('coat',[]))
    actual=next((name for name,entry in MODES.items() if signature==entry),None)
    expect(actual,'Reflection switches disagree with actual cameras')
    with evidence.open(encoding='utf-8-sig') as f:
        course=[r['value'] for r in csv.DictReader(f,delimiter='\t') if r['type'] in ('begin','split','finish')]
    expect(len(course)==4 and 'hits=0 reset=0' in course[-1],'Missing or inconsistent route')
    lo,hi=run['from_unix_ms'],run['until_unix_ms']
    with (p/'frames.csv').open(encoding='utf-8-sig') as f:
        frames=[(num(r['unix_ms']),num(r['distance_m'])) for r in csv.DictReader(f) if r['phase']=='play']
    times=[t for t,_ in frames]
    expect(len(times)==run['gameplay_rows'] and times==sorted(times) and times[0]==lo,'Frame clock mismatch')
    def at(t):
        return frames[bisect.bisect_right(times,t)-1][1]
    groups,omitted=per_second(json_stream(p/'metal.jsonstream'),cfg['pid'],lo,hi,at)
    profile={k:cfg[k] for k in ('app_sha256','manifest_sha256','qa_sha256','product_version',
                                'architecture','os_build','cpu','pace','quality')}
    profile.update({k:events[k] for k in ('build','pipeline','upscaler')})
    profile['resolved_pace']=events['pace']
    profile.update(course=course,displays=cfg['before']['displays'])
    windows=conditions(events,lo,hi)
    info=dict(folder=label,mode=actual,pid=cfg['pid'],start=lo,end=hi,
              player_window=windows,coverage=run.get('coverage_edges_ms'),
              issues=report['issues']+run['issues'],on_glass_status=report['status'],
              limits=omitted,samples={k:len(g) for k,g in groups.items()},
              thermal=[cfg[k]['thermal_state'] for k in ('before','after')],
              power=[cfg[k]['power'] for k in ('before','after')])
    return profile,info,groups


def paired(groups):
    """Compare only seconds with overlapping elapsed windows in all five runs."""
    keys=sorted(set.intersection(*(set(g) for g in groups)))
    rows=[]
    for k in keys:
        samples=[g[k] for g in groups]
        overlap=min(v['end_ms'] for v in samples)-max(v['start_ms'] for v in samples)
        if overlap<=0:
            continue
        dist=[v['distance'] for v in samples]
        rates=[v['class_samples_per_s'] for v in samples]
        a,b,c,d,e=(v['cost_ms'] for v in samples)
        rows.append(dict(elapsed_s=k,overlap_ms=round(overlap,2),distance_range_m=[min(dist),max(dist)],
                         sample_counts=[v['frames'] for v in samples],
                         class_sample_rate_ratio=max(rates)/min(rates),
                         cost_ms=[a,b,c,d,e],rear_minus_sky_ms=.5*(a+e-b-d),
                         wet_minus_off_ms=.5*(b+d)-c,total_delta_ms=.5*(a+e)-c,
                         first_minus_last_rear_ms=a-e,first_minus_last_sky_ms=b-d))
    if not rows:
        return dict(matched_windows=0,reason='No overlapping windows with identical presentation status')
    def summarize(group):
        if not group:return None
        stats={k:median(v[k] for v in group) for k in group[0] if k.endswith('_ms') and k!='cost_ms'}
        stats['per_run_ms']=[median(v['cost_ms'][n] for v in group) for n in range(5)]
        return stats
    # Sensitivity check only. Always retain every matched window above.
    close=[v for v in rows if v['class_sample_rate_ratio']<=1.05]
    return dict(matched_windows=len(rows),medians=summarize(rows),windows=rows,
                within_5_percent_sample_rate=dict(seconds=[v['elapsed_s'] for v in close],
                                                  medians=summarize(close)))


def compare(names):
    profiles,runs,groups=zip(*(read(s) for s in names))
    expect(all(p==profiles[0] for p in profiles),'Different app, route, display or tool versions')
    expect(''.join(r['mode'] for r in runs)=='ABCBA' and
           all(a['end']<b['start'] for a,b in zip(runs,runs[1:])),'Expected chronological A B C B A')
    return dict(scope='Diagnostic only. GPU cost per frame averaged within each raw interval. This is not presentation timing or an FPS verdict.',
                caveat='Pair by elapsed seconds on identical route. Presentation class alone does not prove equal visibility, clocks or load. One C run.',
                modes={'A':'wet road and rear camera','B':'wet road and sky','C':'both cameras off'},
                profile=profiles[0],runs=runs,matched={k:paired([v[k] for v in groups]) for k in ('presented','skipped')})


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('names',nargs=5,help='Evidence/QA folder names in A B C B A order')
    try:
        print(json.dumps(compare(parser.parse_args().names),ensure_ascii=False,indent=2,allow_nan=False))
    except (ValueError,KeyError,IndexError,TypeError,OSError,csv.Error) as ex:
        print('No comparison:',ex,file=sys.stderr)
        sys.exit(2)
