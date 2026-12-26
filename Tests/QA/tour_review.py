#!/usr/bin/env python3
"""Rebuild an automatic 60 s aircraft survey from its logged metres and measured world."""
from collections import defaultdict
from itertools import groupby
import argparse
import csv
import json
import math
import re
import sys
import struct

from air_geometry import Grid, basis, bridge_at, bridge_envelope, mix, plane_probe
from sports import rows, num, fields, identity, locate, safe, digest

# Cross-checks the fixed BushPilot knots, independent of the editor and live source.
SOUTH=((85,33,-735),(20,21,-528),(0,17,-382),(0,17,-288),(0,18,-192),(-3,20,-77),(0,23,0),
       (22,32,134),(15,51,225),(-3,77,296),(-26,123,414))
EAST=((5,172,552),(48,214,640),(120,226,662),(191,213,631),(197,216,548),(144,181,462),(36,134,391))
WEST=((-12,187,560),(-57,258,693),(-161,300,728),(-245,309,674),(-253,287,584),(-169,228,461),(-54,148,361))
RETURN=((7,95,294),(25,54,160),(0,28,0),(-67,26,-204),(-109,42,-366),(-65,68,-522))
ANCHORED={'0.1.21':('d0a15ddd836faa1b67ffd9cf2db39cd3130ac096',EAST),
          '0.1.22':('a575dea9da6b5f5ba0ca3b8e9aa0447cfd2eb6e4',WEST),
          '0.1.23':('acaa6a05d9d669c8cd920c981a981b00c586122a',WEST)}
POINT=re.compile(r'([0-9.]+) \(([-0-9.]+), ([-0-9.]+), ([-0-9.]+)\) bank=([-0-9.]+) h=([-0-9.]+)')


def direction(a,b):
    size=math.dist(a,b)
    if size<1e-7:
        raise ValueError('Degenerate direction')
    return tuple((n-o)/size for o,n in zip(a,b))


class Survey:
    """Distance-parametrized Hermite spline. Double-precision independent reconstruction."""
    def __init__(self,knots):
        p=list(knots)
        p.insert(0,mix(p[0],p[1],-1))
        p.append(mix(p[-1],p[-2],-1))
        previous=p[1]
        samples=[previous]
        s=[0.]
        for w,a,b,c in zip(p,p[1:],p[2:],p[3:]):
            length=math.dist(a,b)
            l=length/(math.dist(w,a)+length)
            r=length/(length+math.dist(b,c))
            n=math.ceil(length*6)
            for j in range(1,n+1):
                t=j/n
                u=1-t
                q=tuple(a[i]+(b[i]-a[i])*(t*t*(3-2*t))+l*(b[i]-w[i])*t*u*u-r*(c[i]-a[i])*u*t*t for i in range(3))
                samples.append(q)
                s.append(s[-1]+math.dist(previous,q))
                previous=q
        self.length=s[-1]
        m=math.ceil(self.length*4)
        self.density=m/self.length
        self.points=[]
        k=1
        for j in range(m+1):
            target=j/self.density
            while k<len(samples)-1 and s[k]<target:
                k+=1
            self.points.append(mix(samples[k-1],samples[k],(target-s[k-1])/(s[k]-s[k-1])))

    def point(self,s):
        d=s*self.density
        i=min(len(self.points)-2,max(0,int(d)))
        return mix(self.points[i],self.points[i+1],d-i)

    def tangent(self,s,d):
        return direction(self.point(s-d),self.point(s+d))


def translated(p,forward,local):
    axes=basis(forward,0)
    return tuple(p[i]+sum(axis[i]*weight for axis,weight in zip(axes,local)) for i in range(3))


def center_room(grid,p):
    x,y,z=p
    h=grid.floor(p)
    if h is None:
        raise ValueError('Tour outside measured data')
    depth=y-h-1.6
    if abs(z)<7:
        depth=min(depth,57.8-36*(x/119)**2-y-3.1)
    return depth


def camera_clearance(grid,q):
    x,y,z=q
    floor=grid.floor(q)
    if floor is None:
        raise ValueError('Camera outside surveyed world')
    room=y-floor
    if abs(z)<=8.5:
        room=min(room,55.8-36*(x/119)**2-y,115.6-abs(x))
    return room


def review_run(survey,run,samples,events,grid,flight=None):
    seen=[(tag,POINT.fullmatch(v)) for tag,v in events if tag in ('fly','bridge')]
    if not seen or any(not record for _,record in seen):
        raise ValueError('No usable position samples')
    get=lambda key:[value for tag,value in events if tag==key]
    begin=get('begin')
    if len(begin)!=1 or fields(begin[0]).get('source')!='tour' or fields(begin[0]).get('sport')!='3':
        raise ValueError('Not a plane survey')
    claims=get('min-clearance')
    checks=defaultdict(list)
    conflicts=defaultdict(list)
    minima={}
    worst={}
    crossings=[]
    previous=survey.point(0)
    n=0
    step=0
    def record(name,value,sample):
        if name not in minima or value<minima[name]['m']:
            minima[name]=dict(tick=tick,t_s=(tick+1)/120,m=value,point=sample)
        if value<=0:
            groups=conflicts[name]
            if not groups or groups[-1]['end_tick']<tick-1:
                groups.append(dict(first_tick=tick,start_s=(tick+1)/120))
            groups[-1].update(end_tick=tick,end_s=(tick+1)/120)
    def residual(name,value,tolerance):
        if name not in worst or value>worst[name]['error']:
            worst[name]=dict(tick=tick,error=value)
        if value>tolerance:
            checks[name].append(tick)
    for tick,r in enumerate(samples):
        if int(r['tick'])!=tick or int(r['sport'])!=3 or r['source']!='tour' or int(r['resets']) or int(r['run'])!=run:
            raise ValueError('Tour run, clock, source or resets changed')
        step=tick+1
        s=num(r['s_m'])
        residual('distance',abs(s-step/7200*survey.length),.04)
        residual('speed',abs(num(r['speed_mps'])-survey.length/60),.002)
        bank=num(r['applied'])*60
        p=survey.point(s)
        v=survey.tangent(s,7.5)
        if flight is not None:
            row=next(flight,None)
            if row is None or tuple(int(row[c]) for c in ('run','tick','sport'))!=(run,tick,3):
                raise ValueError('Missing or out-of-order measured positions')
            measured=tuple(num(row[k]) for k in 'xyz')
            velocity=tuple(num(row['v'+k]) for k in 'xyz')
            residual('measured_xyz',math.dist(measured,p),.04)
            residual('measured_speed',abs(math.hypot(*velocity)-num(r['speed_mps'])),.002)
            residual('measured_bank',abs(bank-num(row['bank'])),.001)
            residual('measured_forward',math.dist(direction((0,0,0),velocity),v),.004)
            residual('telemetry_flags',abs(int(row['flags']))+abs(int(row['next'])),0)
            p,v=measured,velocity
        eye=translated(p,survey.tangent(s-5,17),(0,3.17,-16.66))
        depth=center_room(grid,p)
        if flight is not None:
            residual('measured_center',abs(num(row['clearance'])-depth),.035)
        record('center',depth,p)
        record('body',plane_probe(p,v,bank,grid),p)
        right,up,_=basis(v,bank)
        for side in (-1,1):
            tip=tuple(x+side*5.48*a+.55*b for x,a,b in zip(p,right,up))
            record('wingtips',camera_clearance(grid,tip)-.21,tip)
        for index in range(16):
            q=mix(eye,p,index/16)
            record('camera' if index==0 else 'line_of_sight',camera_clearance(grid,q),q)
        box=bridge_envelope(p,v,bank,3)
        if box:
            record('bridge_box',box['safe_box_m'],p)
        crossed=(p[2]<0)!=(previous[2]<0)
        if crossed:
            t=previous[2]/(previous[2]-p[2])
            q=mix(previous,p,t)
            crossings.append(dict(tick=tick,t_s=(tick+t)/120,point=q,channel=bridge_at(q),north=p[2]>previous[2]))
        if crossed or not tick%240:
            if n>=len(seen) or seen[n][0]!=('bridge' if crossed else 'fly'):
                raise ValueError('Wrong crossing count or order')
            time,x,y,z,roll,clearance=map(num,seen[n][1].groups())
            residual('position',max(abs(m-g) for m,g in zip(p,(x,y,z))),.07)
            residual('bank',abs(roll-bank),.051)
            residual('time',abs(time-step/120),.0052)
            residual('reported_center',abs(clearance-depth),.081)
            n+=1
        previous=p
    if n!=len(seen) or step!=7200 or len(claims)!=1 or len(get('finish'))!=1:
        raise ValueError('Incomplete 60 s evidence')
    if flight is not None and next(flight,None) is not None:
        raise ValueError('Unexpected measured data beyond the final tick')
    residual('global_minimum',abs(num(claims[0])-minima['center']['m']),.081)
    if [(c['channel'],c['north']) for c in crossings]!=[('under',True),('under',False)]:
        checks['two_bridge_passes'].append(-1)
    return dict(run=run,steps=step,position_samples=n,measured_ticks=step if flight is not None else 0,
                crossings=crossings,minimum=minima,
                negative_windows=conflicts,logged_minimum_m=num(claims[0]),max_error=worst,
                mismatch={k:dict(count=len(t),first_tick=t[0]) for k,t in checks.items()},
                status='fail' if checks or conflicts else 'review')


def inspect(case):
    version,root=locate(case)
    measured=safe(root/'fly.csv').exists()
    if version not in ('0.1.21','0.1.22') and not measured:
        raise ValueError('Unpinned tours require measured positions')
    # Further revisions must verify the west reconstruction on every tick.
    commit,knots=ANCHORED.get(version,ANCHORED['0.1.22'])
    plan=Survey(SOUTH+knots+RETURN)
    manifest={k:digest(root/k) for k in ('surface.bin','obstacles.bin','axes.csv','events.tsv')}
    if measured:
        manifest['fly.csv']=digest(root/'fly.csv')
    grid=Grid(safe(root/'surface.bin'))
    grid.obstacles=Grid(safe(root/'obstacles.bin'),True)
    events=defaultdict(list)
    build=[]
    for e in rows(root/'events.tsv','run type value'):
        if e['type']=='build':
            build.append(e['value'].split(' / ')[0])
        if e['type'] in ('begin','finish','fly','bridge','min-clearance'):
            events[int(e['run'])].append((e['type'],e['value']))
    if build!=[version]:
        raise ValueError('Tour build mismatch')
    trials=[]
    flights=groupby(rows(root/'fly.csv','run tick sport x y z vx vy vz bank clearance next flags'),
                    lambda row:int(row['run'])) if measured else None
    for n,g in groupby(rows(root/'axes.csv','run tick sport source speed_mps s_m applied resets'),lambda row:int(row['run'])):
        if n!=len(trials)+1 or n not in events:
            raise ValueError('Repeated tour')
        data=None
        if flights is not None:
            index,data=next(flights,(None,None))
            if index!=n:
                raise ValueError('Missing tour positions')
        trials.append(review_run(plan,n,g,events.pop(n),grid,data))
    if flights is not None and next(flights,None) is not None:
        raise ValueError('Unmatched position stream')
    if not trials or events or any(digest(root/k)!=h for k,h in manifest.items()):
        raise ValueError('Records changed or missing')
    return dict(status='fail' if any(r['status']=='fail' for r in trials) else 'review',identity=identity(version),
                session=root.name,course_commit=commit,sha256=manifest,route_m=plan.length,
                source='World height and obstacle masks, estimated airframe, line of sight and chase. No rendered mesh intersections.',
                position_source='fly.csv' if measured else 'Reconstructed from distance and fixed knots',
                runs=trials)


if __name__=='__main__':
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('session')
    try:
        result=inspect(ap.parse_args().session)
    except (OSError,ValueError,ArithmeticError,KeyError,IndexError,EOFError,struct.error,csv.Error) as e:
        print('Incomplete tour evidence ('+type(e).__name__+').',file=sys.stderr)
        sys.exit(2)
    print(json.dumps(result,indent=2,allow_nan=False))
    sys.exit(1 if result['status']=='fail' else 3)
