#!/usr/bin/env python3
"""Sanity checks for the full synthetic flight run. No Unity renderer or physical controller."""
import csv,sys,math,re
from pathlib import Path
tag=sys.argv[1]
if not re.fullmatch('[a-zA-Z0-9_-]+',tag):raise ValueError('bad tag')
d=Path(__file__).resolve().parents[2]/'Evidence/Wing'/tag
def read(name):
    with (d/(name+'.csv')).open() as f:return list(csv.DictReader(f))
def passed(r):return r['landed']=='True' and r['crash']=='False'
def number(rows,key):return [float(r[key]) for r in rows]
steps=(d/'checks.log').read_text().splitlines()
assert len(steps)==38 and all(r.startswith('ok') for r in steps)
print('Offline, 120 Hz. Reference and state checks passed:',len(steps))
print(steps[0])
traces=(d/'run.log').read_text().splitlines()
assert sum('landed=True' in s for s in traces)==6
rows=read('field')
nominal=('ideal','thermal','gust','noise')
for mode in nominal:
    sample=[r for r in rows if r['mode']==mode]
    assert len(sample)=={'ideal':48,'thermal':48,'noise':144,'gust':96}[mode]
    for r in sample:
        assert all(math.isfinite(float(r[k])) for k in ('t','g1x','g1y','g2x','g2y','bx','by','speed','sink','r'))
        assert int(r['deployed'])>int(r['pressed'])>int(r['unlocked'])>0
        assert abs(float(r['bx']))<118 and float(r['by'])>74
        assert all(abs(float(r[f'g{i}x']))<39 and -50<=float(r[f'g{i}y'])<=48 for i in (1,2))
        assert passed(r) and float(r['r'])<42 and float(r['speed'])<16.6 and float(r['sink'])<6.8
    print(f"{mode:<7} passes={len(sample)} delays={sorted(set(int(r['delay'])*1000//120 for r in sample))} ms max side={max(abs(v) for k in ('g1x','g2x') for v in number(sample,k)):.2f} m max vertical={max(abs(v) for k in ('g1y','g2y') for v in number(sample,k)):.2f} m max touchdown radius={max(number(sample,'r')):.2f} m")
    for r in sample:
        if mode in ('thermal','ideal') and int(r['delay'])==0 and (r['period']=='1' or r['keys']=='True'):
            print("  keys",r['keys'],'t',r['t'],'gates',r['g1x'],r['g1y'],r['g2x'],r['g2y'],'bridge',r['bx'],r['by'],'r',r['r'])
fail=('zero','wrong','held','tap','ignore','hard','late8')
recover=('early','flap','late','late3','late5','handoff','clear','lost','weak','trim','oversteer')
for mode in fail+recover:
    cases=[r for r in rows if r['mode']==mode]
    assert len(cases)==2 and all(passed(r)==(mode in recover) for r in cases)
    if mode in ('held','tap','ignore'):assert all(int(r['unlocked'])>=0 and r['pressed']=='-1' for r in cases)
print(f"Deliberate errors blocked={2*len(fail)}, recoveries landed={2*len(recover)}")
entry=read('entry')
for mode in ('single','lift','lift2','lift3'):
    samples=[r for r in entry if r['mode']==mode and r['pitch']=='1.00' and r['onset']=='3.00']
    zero=next(r for r in samples if r['length']=='0.00')
    values=[r['length'] for r in samples if r['inside']=='True']
    print(f"First gate, onset=3 s, {mode} no-input vertical error={zero['yOffset']} m passed button durations={','.join(values) or 'none'}")
    if mode=='lift':assert values==[f'{i*.1:.2f}' for i in range(4,19)] and zero['inside']=='False'
if (d/'simple.csv').exists():
    simple=read('simple')
    for name in ('exact','short','four','late','wide'):
        trial=[r for r in simple if r['mode']==name]
        assert len(trial)==(1 if name=='exact' else 96)
        scores=[sum(r[k]=='True' for r in trial) for k in ('gate1','gate2','bridge','landed')]
        assert 0<=scores[3]<=scores[2]<=scores[1]<=scores[0]<=len(trial)
        if name=='exact':assert scores[3]==1
        print('Button-only',name,len(trial),'gate1 gate2 bridge land',*scores)
if (d/'response.csv').exists():
    rows=read('response')
    assert len(rows)==24
    bad=[r for r in rows if any(float(r[k])*(1 if r['axis']!='dive' else -1)<=0 for k in ('d50','d100','d200'))]
    assert all(int(r['commandTick'])==1 and int(r['firstDeltaTick'])==1 and float(r['residual'])<.01 for r in rows)
    print('Direction checks',len(rows)-len(bad),'/',len(rows),'first physical delta tick=1; threshold ticks',int(min(number(rows,'thresholdTick'))),'to',int(max(number(rows,'thresholdTick'))))
    if bad:raise SystemExit('pitch sign or speed response reversed: '+repr([(r['phase'],r['axis'],r['input']) for r in bad]))
