#!/usr/bin/env python3
"""Summarize the exact run, never fill in unavailable matrix rows."""
import csv, hashlib, sys, re, statistics as st
from pathlib import Path
here=Path(__file__).resolve().parent
root=here.parents[1]
tag='drive-'+sys.argv[1]
if not re.fullmatch('[A-Za-z0-9_-]+',tag):raise ValueError('tag')
wd=root/'Evidence/EchoExtension'/tag
def rows(stem):
    with (wd/(stem+'.csv')).open() as f:return list(csv.DictReader(f))
def group(seq,**keys):
    return [r for r in seq if all(r[k]==str(v) for k,v in keys.items())]
def display(subset):
    n=len(subset)
    if not n:return 'not run'
    hits=[int(r['hits']) for r in subset]
    t=st.median(float(r['score']) for r in subset)
    return f'{hits.count(0):2}/{n:2} clean; {sum(hits):3} total hits; median {st.median(hits):3.0f} hits {t:6.2f}s'
for line in (wd/'sha256.txt').read_text().splitlines():
    saved,rel=line.split('  ',1)
    if hashlib.sha256((root/rel).read_bytes()).hexdigest()!=saved:raise ValueError('Source changed since probe: '+rel)
print('Input, route, driver and test sources match the run.')
laps=rows('laps')
lead=group(laps,tape=1)
assert len(lead)==1
print('Demonstration',lead[0])
signs=rows('signs')
assert len(signs)==78 and int(signs[-1]['end'])<14560
print('First alert while secondary, metres:',[int(s['start']) for s in signs if s['brakeInPreview']=='1'])
print('First alert for <=65 km/h corners')
for r in signs:
    if int(r['kph'])>65:continue
    print('{start:>5} {direction}{level} target={kph} entry={entryKph} lead={leadMetres}m/{leadSeconds}s brake={brakeMetres}m/{brakeSeconds}s'.format(**r))
print('Matrix: keys, all steering preview and threshold settings')
for lag in (0,4,8,12):
    data=[r for r in group(laps,mode='keys',delay=lag,grid='0.00') if r['preview']!='0.72']
    print('lag',lag,display(data))
print('Reading 0.50–1.50 s, key hold 100–167 ms, observation lag 0/33/67 ms')
data=[r for r in laps if int(r['reading'])>0]
for horizon in [60,90,120,150,999]:
    for single in (1,0):
        sub=group(data,horizon=horizon,single=single)
        print(f'horizon={horizon:3}m signs={2-single}',display(sub))
for single in (1,0):
    for reading in (60,90,120,150,180):
        sub=group(data,horizon=999,single=single,reading=reading)
        print(f'reading={reading/120:.2f}s signs={2-single}',display(sub))
print('Coarse observations, 133 ms held keys, speed rounded to 1 km/h, alignment to 0.2 m')
for horizon in [-1,30,45,60,75,90,105,125,160,999]:
    sub=group(laps,reading=0,grid='0.20',mode='keys',single=0,horizon=horizon)
    print(f'horizon={horizon:3}m',display(sub),[int(r['hits']) for r in sub])
print('Axes SHA-256',hashlib.sha256((wd/'axes.csv').read_bytes()).hexdigest())
