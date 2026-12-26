#!/usr/bin/env python3
"""Summarize matched offline controls. Never use simulated inputs as device evidence."""
import csv,statistics,sys
from pathlib import Path
from collections import defaultdict

def val(rows,key):
    return [float(row[key]) for row in rows]
def stat(rows,key):
    return f"{min(val(rows,key)):.3f}/{statistics.median(val(rows,key)):.3f}/{max(val(rows,key)):.3f}"
def group(rows,field):
    out=defaultdict(list)
    for row in rows:out[row[field]].append(row)
    return out
def signature(r):
    return tuple(r[k] for k in ('route','keys','period','phase','delay','power','seed'))
def paired(g,kind,control):
    x={signature(r):r for r in g[kind]}
    y={signature(r):r for r in g[control]}
    assert len(x)==len(g[kind]) and set(x)==set(y)
    delta=[float(y[k]['t'])-float(x[k]['t']) for k in x]
    return f"{sum(d>0 for d in delta)}/{len(delta)} faster; delta min/median/max {min(delta):.3f}/{statistics.median(delta):.3f}/{max(delta):.3f} s"
for tag in sys.argv[1:]:
    d=Path(__file__).resolve().parents[2]/'Evidence/BikeB'/tag
    rows=list(csv.DictReader((d/'samples.csv').open()))
    print(f"\n{tag} .NET step=1/120s, matched controllers, closed loop, no phone or player")
    print(f"{sum(r['complete']=='True' for r in rows)}/{len(rows)} completed,{sum(r['route']!=r['branch'] for r in rows)} wrong branch,{sum(r['hits']!='0' for r in rows)} runs with impact")
    for name in ('maxh','gravity','ballistic','tilt','floor','maxstep'):
        print(f"max {name}: {max(val(rows,name)):.7f}")
    g=group(rows,'policy')
    for kind,r in g.items():
        print(f"{kind:<8} n={len(r):3d} s={stat(r,'t')} impacts={sum(x['hits']!='0' for x in r):2d} release={sum(val(r,'takeoff')):.0f}/{6*len(r)} clean={sum(val(r,'clean')):.0f}/{sum(val(r,'land')):.0f}")
    for kind in ('cue','predict'):
        for control in ('hold','off','mash','random','late','bad'):print(f"{kind:7s} vs {control:6s}: {paired(g,kind,control)}")
    by_group=[r for r in rows if r['policy'] in ('hold','cue','mash','random','predict')]
    for field in ('period','power','route'):
        for k,r in group(by_group,field).items():
            sub=group(r,'policy')
            print(f"cue {field:6} {k:>4} vs hold {paired(sub,'cue','hold')} vs random {paired(sub,'cue','random')}")
    for lane in ('W','E'):
        sub=group([r for r in rows if r['route']==lane],'policy')
        print(f"{lane} auto {stat(sub['auto'],'t')} vs beat {stat(sub['beat'],'t')}")
        print(f"{lane} offset frames vs 1.7 m target: "+' '.join(f"{r['seed']}:{r['t']}s/{r['takeoff']}" for r in sub['offset']))

    if (d/'holdout.csv').exists():
        new=list(csv.DictReader((d/'holdout.csv').open()))
        print(f"Holdout {sum(r['complete']=='True' for r in new)}/{len(new)} completed,{sum(r['route']!=r['branch'] for r in new)} wrong branch,{sum(r['hits']!='0' for r in new)} runs with impact")
        for other in ('hold','mash','random'):
            print('Holdout cue vs',other,paired(group(new,'policy'),'cue',other))
    if (d/'stress.csv').exists():
        stress=list(csv.DictReader((d/'stress.csv').open()))
        print(f"Stress complete {sum(r['finish']=='True' for r in stress)}/{len(stress)}; duplicate launch {int(sum(val(stress,'double')))}, height error max {max(val(stress,'yerr')):.7f} m, deck/earth mismatch {int(sum(val(stress,'edge')))}")
    if (d/'cost.csv').exists():
        sample=list(csv.DictReader((d/'cost.csv').open()))
        print(f"Controller + Step net10 CPU wall time us/tick {stat(sample,'usPerStep')}, thread allocations max {max(val(sample,'threadBytes')):.0f} bytes/batch")
