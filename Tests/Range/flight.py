"""Compare complete standalone flight records including airframe clearance.
Run from the project with two evidence paths and, optionally, --grid for checks
against the exact ground, collision and (where present) river surface grids.
"""
import argparse,csv,json,math,hashlib
from pathlib import Path
from itertools import zip_longest

def check(a,b,grid=False):
    fields="run tick sport x y z vx vy vz bank clearance next flags".split()
    stats={'baseline':a.name,'candidate':b.name,'ticks':0,'changed':{},'files':{}}
    with (a/'fly.csv').open() as first,(b/'fly.csv').open() as second:
        r,s=csv.reader(first),csv.reader(second)
        if next(r)!=fields or next(s)!=fields:raise ValueError('unsupported flight header')
        for i,(f,g) in enumerate(zip_longest(r,s)):
            if f is None or g is None:raise ValueError('unequal flight lengths')
            if len(f)!=len(g) or len(f)!=len(fields):raise ValueError('missing data')
            for key,l,m in zip(fields,f,g):
                x,y=float(l),float(m)
                if not math.isfinite(x+y):raise ValueError('bad value')
                if x==y:continue
                d=stats['changed'].setdefault(key,dict(first=i,count=0,worst=0))
                d['count']+=1
                if abs(x-y)>d['worst']:d.update(worst=abs(x-y),at=i,values=[x,y])
            stats['ticks']+=1
    if not stats['ticks']:raise ValueError('empty track')
    for d in [a,b]:
        if '\tfinish\t' not in (d/'events.tsv').read_text():raise ValueError('unfinished run')
    if grid:
        for file in ('obstacles.bin','surface.bin','river-triangles.bin'):
            if file.startswith('river') and not any((d/file).exists() for d in [a,b]):continue
            h=[hashlib.sha256((d/file).read_bytes()).hexdigest() for d in [a,b]]
            stats['files'][file]={'same':h[0]==h[1],'hash':h}
    stats['match']=not stats['changed'] and all(f['same'] for f in stats['files'].values())
    return stats
if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('baseline',type=Path);p.add_argument('candidate',type=Path)
    p.add_argument('--grid',action='store_true')
    a=p.parse_args()
    result=check(a.baseline,a.candidate,a.grid)
    print(json.dumps(result,indent=2))
    raise SystemExit(0 if result['match'] else 1)
