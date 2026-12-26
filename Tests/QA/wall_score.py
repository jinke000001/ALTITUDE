"""Reconstruct expected rally times from actual samples. No Unity or user preferences."""
from collections import defaultdict
import csv
from hashlib import sha256
from pathlib import Path
import re
import sys
from course_gates import Gate,OrderedGates

REPO=Path(__file__).resolve().parents[2]
SOURCE=REPO/'.work/Driving/wall/w11-r24/axes.csv'
PIN='96af04534b61972572ba02e1cb13a9c23c85b15ebb03101221fd5396655c5c20'


def reconstruct(file):
    runs=defaultdict(list)
    with file.open(encoding='utf-8-sig') as stream:
        for row in csv.DictReader(stream):
            run=int(row['run'])
            if len(runs[run])!=int(row['tick']):
                raise ValueError('Missing sample in '+str(run))
            runs[run].append(row)
    if not runs:
        raise ValueError('Empty stream')
    stages=[(Gate(tag,(0,0,s),(0,0,1),(1,0,0),4.8,2),) for tag,s in
            [('A',564),('B',1162),('bridge',1479),('finish',1790)]]
    for number,rows in sorted(runs.items()):
        course=OrderedGates(stages)
        prev=(0,0,0)
        speed=0
        hits=[]
        resets=0
        recorded={}
        for i,row in enumerate(rows):
            curr=(float(row['offset_m']),0,float(row['s_m']))
            n=int(row['resets'])
            if n<resets:
                raise ValueError('Decreasing reset count')
            if float(row['impact'])>.04:
                hits.append((i,round(curr[2],3)))
            previous=len(course.hits)
            course.advance(prev,curr,i/120,(i+1)/120,n!=resets)
            for name,stamp in course.hits[previous:]:
                recorded[name]=(i+1)/120+len(hits)
                if name=='bridge':
                    speed=float(row['speed_mps'])*3.6
            prev=curr
            resets=n
        if not course.finished or recorded['finish']!=len(rows)/120+len(hits):
            raise ValueError('Incomplete or trailing race data')
        yield number,dict(steps=len(rows),hits=hits,reset=resets,score=recorded['finish'],
            time=len(rows)/120,splits=[recorded['A'],recorded['B']],exit=speed)


def aligned(log,result):
    with log.open(encoding='utf-8-sig') as src:
        events=list(csv.DictReader(src,delimiter='\t'))
    at=[float(r['value']) for r in events if r['type']=='hit']
    values,=[r['value'] for r in events if r['type']=='finish']
    parts=dict(re.findall(r'(\w+)=([^ ]+)',values))
    if (len(at)!=len(result['hits']) or
            any(abs(x-y[1])>.051 for x,y in zip(at,result['hits']))):
        raise ValueError('Different hit positions')
    if int(parts['hits'])!=len(at) or float(parts['penalty'])!=len(at) or int(parts['reset'])!=result['reset']:
        raise ValueError('Incorrect hit or penalty count')
    splits=list(map(float,parts['splits'].split('/')))
    if len(splits)!=2 or any(abs(a-b)>.0052 for a,b in zip(splits,result['splits'])):
        raise ValueError('Incorrect cumulative splits')
    for key,tol in [('score',.0006),('time',.0006),('exit',.051)]:
        if abs(float(parts[key])-result[key])>tol:
            raise ValueError('Mismatch on '+key)
    print('Finish fields and collision positions match the supplied event log.')


def main():
    if len(sys.argv)==1:
        if sha256(SOURCE.read_bytes()).hexdigest()!=PIN:
            raise ValueError('Expected the fixed synthetic input')
        file=SOURCE
        print('Synthetic candidates only. Expected outcomes from source rows, not game tests.')
    elif len(sys.argv)==2 and re.fullmatch(r'0\.1\.\d+/[A-Za-z0-9_-]+',sys.argv[1]):
        file=REPO/'Evidence'/sys.argv[1]/'axes.csv'
        if any(p.resolve()!=p for p in (file,file.with_name('events.tsv'))):
            raise ValueError('Unaliased evidence required')
        print('Game rows and event log',sys.argv[1],sha256(file.read_bytes()).hexdigest())
    else:
        raise ValueError('Expected a single run folder, e.g. 0.1.11/wall-2')
    runs=list(reconstruct(file))
    for n,v in runs:
        print(f"run={n} rows={v['steps']} hits_tick_m={v['hits']} raw_s={v['time']:.6f} "+
              f"adjusted_s={v['score']:.6f} A_s={v['splits'][0]:.6f} B_s={v['splits'][1]:.6f} exit_kmh={v['exit']:.3f}")
    if file!=SOURCE:
        if len(runs)!=1:
            raise ValueError('Need exactly one game run')
        aligned(file.with_name('events.tsv'),runs[0][1])


if __name__=='__main__':
    main()
