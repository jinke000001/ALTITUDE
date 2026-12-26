"""Compare foreground/paused periods and Metal summaries, retaining all stalls."""
import sys
sys.dont_write_bytecode = True
import argparse
from bisect import bisect_left, bisect_right
import csv
import json
from pathlib import Path
from statistics import median
from qa_report import read_events, json_stream, timing


def agrees(totals, ms):
    checks = {
        'Total (ms)':sum(ms), 'Min (ms)':min(ms, default=0),
        'Max (ms)':max(ms, default=0)
    }
    return totals['Count']==len(ms) and all(abs(totals[k]-v)<=0.001 for k,v in checks.items())


def aggregate_check(root, meta, frames):
    """Same PID, one layer. Apple reports zero-duration events in its aggregate.
    Use inclusive end+1 ticks, not emitted log dates, to assign records.
    Mismatches remain evidence even if one specific long interval explains them.
    """
    end_ticks=[f.end_tick+1 for f in frames]
    mismatches=[]
    records=presented=skipped=verified=zeros=0
    for row in json_stream(root/'metal.jsonstream'):
        if row['PID']!=meta['pid'] or len(row['Layers'])!=1:
            raise ValueError('single target layer required')
        values=row['Layers'][0]['Performance Stats']
        records+=1
        presented+=values['Presented Frame Stats']['On-GPU Walltime Stats']['Count']
        skipped+=values['Skipped Frame Stats']['On-GPU Walltime Stats']['Count']
        left=bisect_left(end_ticks,values['Start Mach Continuous Time'])
        right=bisect_right(end_ticks,values['End Mach Continuous Time'])
        intervals=frames[left:right]
        observed=[f.dt_ms for f in intervals]
        totals=values['Frame-On-Glass Interval Stats']
        if agrees(totals,observed):
            verified+=len(intervals)
            zeros+=sum(t==0 for t in observed)
            continue
        difference={'window':records,'start':values['Start Date'],'end':values['End Date'],
                    'summarized':totals['Count'],'detailed':len(observed),
                    'detailed_minus_summary_ms':sum(observed)-totals['Total (ms)']}
        if totals['Count']+1==len(observed):
            difference['possible_omission_retained_in_raw']=[
                dict(drawable=intervals[i].drawable,ms=t)
                for i,t in enumerate(observed) if abs(t-difference['detailed_minus_summary_ms'])<=.001
                and agrees(totals,observed[:i]+observed[i+1:])]
        mismatches.append(difference)
    return dict(windows=records,matched=records-len(mismatches),mismatches=mismatches,
                verified_intervals=verified,verified_zero_width=zeros,
                system_presented=presented,system_skipped=skipped)


def profile(frames):
    valid=[f for f in frames if f.dt_ms>0]
    gpu=[f.gpu_ms for f in valid if f.gpu_ms is not None]
    return dict(on_glass=timing([f.dt_ms for f in valid]),zero_width=len(frames)-len(valid),
                median_gpu_ms=median(gpu) if gpu else None,
                above_18_5=sum(f.dt_ms>18.5 for f in valid))


def crosscheck(root, summary):
    data=json.loads((root/summary).read_text())
    meta=json.loads((root/'capture.json').read_text())
    issues=[]
    layers,_,_=read_events(root,meta,issues)
    if len(layers)!=1:
        raise ValueError('need one readable layer')
    frames=next(iter(layers.values()))
    result=dict(source=summary,status=data['status'],issues=issues,
                warning='Diagnosis only. Do not remove focus events or stalls from frame statistics.',
                system=aggregate_check(root,meta,frames),runs=[])
    events=[]
    if (root/'events.tsv').exists():
        with (root/'events.tsv').open() as src:
            events=[(float(r['unix_ms']),int(r['frame']),r['type'],r['value'])
                    for r in csv.DictReader(src,delimiter='\t')
                    if r['type'] in ('focus','window','pace')]
    result['pace']=[v for _,_,k,v in events if k=='pace']
    for run in data['runs']:
        lo,hi=run['from_unix_ms'],run['until_unix_ms']
        mid=(lo+hi)/2
        active=[f for f in frames if f.end_ms>lo and f.start_ms<=hi]
        link=[]
        for stall in run['stalls']:
            nearby=[dict(delta_ms=stamp-lo-stall['at_s']*1000,frame=n,event=kind,value=value)
                    for stamp,n,kind,value in events if abs(stamp-lo-stall['at_s']*1000)<=200]
            link.append(dict(stall=stall,nearby_events=nearby))
        result['runs'].append(dict(run=run['run'],all=profile(active),
            first_half=profile([f for f in active if f.start_ms<mid]),
            second_half=profile([f for f in active if f.start_ms>=mid]),stalls=link))
    return result


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('capture',type=Path)
    parser.add_argument('--summary',default='summary.json')
    args=parser.parse_args()
    print(json.dumps(crosscheck(args.capture,args.summary),ensure_ascii=False,indent=2,allow_nan=False))
