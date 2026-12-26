"""Read-only analysis of one isolated Unity batch. Supply the Results/<stamp> directory."""
import csv, math, statistics as st, sys
from collections import defaultdict
from pathlib import Path
p=Path(sys.argv[1])
rows=list(csv.DictReader((p/'summary.csv').open()))
models=('Baseline','R24','Arcade','ArcadeR24')
trials=sorted({r['case'] for r in rows})
passes=sorted({int(r['repeat']) for r in rows})
records={(r['case'],r['engine'],int(r['repeat'])):r for r in rows}
assert len(rows)==len(records)==len(trials)*len(models)*len(passes)
assert set(r['engine'] for r in rows)==set(models)
for row in rows:
    assert row.get('minimum_hold','-1')=='-1' or int(row['minimum_hold'])>=12
    for col,value in row.items():
        if col not in ('case','engine','driver','status'):assert math.isfinite(float(value))
print(f'Unity editor physics comparison | {len(trials)} fixtures x {len(models)} controllers x {len(passes)} repeats = {len(rows)} rows')
print('Times are Stopwatch wall times around vehicle stepping, including physics-scene simulation and projection for the arcade rig. They exclude camera, render, CSV, driver policy and the first 24 samples. Not player FPS.')
print('Rail counts are shared body-envelope proximity events. Not native collision counts.')
def r(case,model):return records[(case,model,1)]
def report(case,*cols):
    print(case,' '.join(cols))
    for model in models:
        row=r(case,model)
        print(f' {model:<12}',*[row[c] for c in cols])
        assert float(row['steps'])>24
for model in models:
    repeats=0;diff=0;fields=set()
    for case in trials:
        for i in passes[1:]:
            a=r(case,model);b=records[(case,model,i)]
            changes={k for k in a if k not in ('repeat','step_mean_us','step_p95_us') and a[k]!=b[k]}
            diff+=bool(changes);fields.update(changes);repeats+=1
    group=[row for row in rows if row['engine']==model]
    total=sum(int(row['steps'])-24 for row in group)
    mean=sum(float(row['step_mean_us'])*(int(row['steps'])-24) for row in group)/total
    p95=st.median(float(row['step_p95_us']) for row in group)
    print(f'{model:12} differing_non_timing_rows={diff}/{repeats} mean_us_per_step={mean:.3f} median_case_p95_us={p95:.3f} fields={",".join(sorted(fields)) or "none"}')
for case in ('equalDown','equalUp'):
    if case not in trials:continue
    speeds=[float(r(case,m)['start_kmh']) for m in models]
    print(case,'initial speed spread km/h',round(max(speeds)-min(speeds),3))
    report(case,'start_kmh','stop_time_s','stop_distance_m','hold_last_1s_m','status')
turn='equalReverse' if 'equalReverse' in trials else 'reverse'
report(turn,'start_kmh' if turn=='equalReverse' else 'max_kmh','heading_response_ms','reversal_ms','max_heading_deg','max_slip_deg','max_offset_m','near_rail_events')
for case in trials:
    if case.startswith('live'):
        report(case,'status','time_s','final_s','near_rail_events','last_pair_events','exit_kmh','max_slip_deg','max_offset_m','native_hits','minimum_hold')
for case in ('pairA','pairB','routeA','routeB'):
    report(case,'status','final_s','near_rail_events','exit_kmh')
if 'liveRoute' in trials:
    for model,suffix in [('Baseline','A'),('R24','B')]:
        for live,recorded in (('liveRoute','route'),('liveDelayed','pair')):
            a=r(live,model);b=r(recorded+suffix,model)
            fields=[k for k in a if k not in ('case','driver','step_mean_us','step_p95_us') and a[k]!=b[k]]
            print(model,live,'own tape discrepancies:',','.join(fields) or 'none')
    print('Feedback groups (all only synthetic input):')
    for model in models:
        group=[r(case,model) for case in trials if case.startswith('live')]
        print(model,"finishes",sum(g['status']=='finish' for g in group),"of",len(group),"rail proximity events",sum(int(g['near_rail_events']) for g in group))
# Independently confirm that every controller received the same recorded buttons
# until its own run ended, and quantify how soon a recorded tape ceases to fit.
trace=defaultdict(dict)
for row in csv.DictReader((p/'trace.csv').open()):
    trace[(row['case'],row['engine'])][int(row['tick'])]=row
for case in ('down','up','reverse','pairA','pairB','routeA','routeB'):
    native='R24' if case.endswith('B') else 'Baseline'
    master=trace[(case,native)]
    for model in models:
        other=trace[(case,model)]
        ticks=sorted(master.keys() & other.keys())
        assert len(ticks)>3
        assert all(all(master[t][k]==other[t][k] for k in ('turn','gas','brake')) for t in ticks)
        if case.startswith(('pair','route')) and model!=native:
            def crossing(key,threshold):
                return next((round(t/120,3) for t in ticks if abs(float(master[t][key])-float(other[t][key]))>threshold),None)
            print(case,model,'first >1m offset difference s',crossing('offset_m',1),'first >5m progress difference s',crossing('s_m',5))
print('PASS finite outputs, complete case matrix, consistent fixed input samples and any reported key-hold limits')
