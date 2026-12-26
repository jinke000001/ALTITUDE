#!/usr/bin/env python3
"""Verify completed, isolated runs. No project writes."""
from pathlib import Path
import csv,sys,hashlib,statistics as st
root=Path(__file__).resolve().parents[2]
folder=root/'Evidence/Challenge'
if len(sys.argv)!=4:raise SystemExit("check.py original candidate wing-tag")
old,test,wing=(folder/tag for tag in sys.argv[1:])
def need(ok,msg):
    if not ok:raise AssertionError(msg)
def rows(path,file):
    with (path/(file+'.csv')).open() as h:return list(csv.DictReader(h))
for path in (old,test,wing):
    for line in (path/'sha256.txt').read_text().splitlines():
        sha,name=line.split('  ',1)
        need(hashlib.sha256((root/name).read_bytes()).hexdigest()==sha,name)
    need((path/'build.log').read_text().strip()=='','build output')
def active(x):return x['mode'] not in ('centred','vibrate')
def failures(rows):return sum(active(v) and v['plan']!=v['actual'] for v in rows)
a=rows(old,'lanes');b=rows(test,'lanes')
def key(v):return tuple(v[f] for f in ('long','keys','mode','lag','period','plan'))
need(len(a)==len(b)==246 and list(map(key,a))==list(map(key,b)),'lane case mismatch')
need(failures(a)==43 and failures(b)==0,'unexpected lane choices')
need(all(v['outcome']==('finish' if active(v) else 'waiting') for v in b),'unintended stop or pass')
n=rows(test,'restart')
need(len(n)==224 and all(q['correct']==q['stopped']=='True' for q in n),'restart')
m=rows(test,'bars')
need(len(m)==136 and all(q['ok']=='True' for q in m),'handlebar drift, direction or cancel')
print(f"Bike {sum(map(active,b))} steering trials, unplanned routes {failures(a)} -> {failures(b)}. {len(n)} restarts, {len(m)} neutral and reversal trials.")
air=rows(test,'flights')
for name,count in [('first',48),('tap',24),('race',12)]:
    r=[q for q in air if q['mode']==name]
    need(len(r)==count and all(q['finished']=='True' for q in r),name+' incomplete')
    if name!='race':need(all(q['respawns']=='0' for q in r),name+' required help')
    print(f"Flight {name} {count} finished. Respawn runs {sum(q['respawns']!='0' for q in r)}.")
need(all(q['finished']=='False' and int(q['gates'])<=3 for q in air if q['mode'] in ('idle','gas','steer')),'falls')
r=rows(test,'rejoin');need(len(r)==128 and all(q['finished']=='True' and float(q['margin'])>0 for q in r),'reattach')
r=rows(test,'upstream')
need(len(r)==148 and all(q['finish']=='True' and q['next']=='44' and q['outer']==q['high'] for q in r),'basin fork')
s=rows(test,'sight')
for mode in ('screen','guided','maxgate','guidedfast','stream'):
    v=[q for q in s if q['mode']==mode];blocked=[float(q['delay10'])/60 for q in v if int(q['delay10'])>0]
    need(len(v)==864 and all(int(q['delay10'])>=0 for q in v),'screen')
    print(f"16:10 {mode} {len(blocked)}/{len(v)} targets first off screen. Mean time to bracket {st.mean(blocked):.3f}s.")
ski=rows(test,'snow')
def use(name):return [q for q in ski if q['long']=='True' and q['mode']==name]
a=use('hold');b=use('press')
need(len(a)==len(b)==36 and all(q['finish']=='True' for q in a+b),'ski held')
print('Long ski mean gain from pressure control {:.3f}s.'.format(st.mean(float(p['adjusted'])-float(q['adjusted']) for p,q in zip(a,b))))
r=rows(wing,'wing')
need(len(r)==64 and all(q['finished']=='False' for q in r if q['mode'] in ('idle','gas','restart','noGas')),'wing input')
need(all(q['finished']=='True' and q['opened']=='1' for q in r if q['mode']=='race'),'wing landing')
v=[q for q in rows(test,'results') if q['mode']=='race']
need(len(v)==26 and all(q['status']=='finish' and q['hit']=='0' for q in v),'closed loop')
print('All fixed short and long race drivers finished.')
