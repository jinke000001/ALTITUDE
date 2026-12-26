#!/usr/bin/env python3
"""Strict check of the two-channel, single-transport synthetic trace. No iPhone verdict."""
from pathlib import Path
import argparse
import hashlib
import math
import sys
from collections import Counter
ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/"Tools/Phone"))
from analyze import records,quantiles,TraceError

def require(ok,label):
    if not ok:raise ValueError(label)

class ReviewRequired(ValueError):
    """Non-success exit. Inspect the trace before using the result."""

def check(data,duration):
    prev=None
    index=0
    first=None
    gathered=[]
    counts=Counter()
    holes=[]
    gap=[]
    issues=[]
    rates={0:[],1:[]}
    edge_ms=[]
    active=[]
    max_space=0
    for line,r in records(data):
        index+=1
        require(index==r["index"] and r["connection"]==1,"missing row, reset capture or new connection")
        source=r["motion"]
        require(r["flags"] in (1,3),"unexpected lost state")
        require(r["sport"]==3,"expected one exercise on sport 3")
        neutral=not any(r[k] for k in ("steer","pitch","throttle","brake"))
        if not source:require(r["z"]==0,"gravity on touch frame")
        if r["screen"]!=2:require(neutral,"residual axes outside the exercise at row "+str(index))
        if r["flags"]!=3:require(neutral,"residual input while calibration absent")
        rx=r["receive_ms"]
        changed=prev is not None and source!=prev["motion"]
        if prev:
            d=rx-prev["receive_ms"]
            require(d>=0 and r["seq"]>prev["seq"],"reordered sequence or clock")
            max_space=max(d,max_space)
            if r["seq"]-prev["seq"]>1:
                holes.append((index,r["seq"]-prev["seq"]-1,
                            "input" if changed else "screen" if r["screen"]!=prev["screen"] else "center" if prev["action"]==8 else "other"))
            if changed:
                require(prev["screen"]==3 and not prev["throttle"] and not prev["brake"],"edge outside pause")
                edge_ms.append(d)
        if first is None or changed:
            if first is None:first=rx
            require(source==1-len(gathered)%2 and r["flags"]==1 and neutral and r["screen"] in (0,3,5),"new mode must be unarmed")
            segment={"source":"motion" if source else "touch","first":index,"start":rx,"n":0,"center":0,"go":0,"play":0,"gas":0,"steer":0}
            gathered.append(segment)
            active.append([])
            last_raw=None
        segment["n"]+=1
        if r["action"]==8:
            require(not segment["center"] and neutral and r["flags"]==3,"bad center")
            segment["center"]=index
        if r["action"]==3:
            require(segment["center"] and not segment["go"] and r["flags"]==3,"continue without center")
            segment["go"]=index
        if r["screen"]==2:
            require(segment["go"] and r["flags"]==3,"play before explicit continue")
            if not segment["play"]:require(neutral,"first play row carried a stale axis")
            if active[-1]:require(r["throttle"],"dropped held pedal before the pause")
            segment["play"]+=1
            segment["gas"]+=r["throttle"]
            segment["steer"]+=int(abs(r["steer"])>.4 and abs(r["pitch"])>.3)
            if r["throttle"] and r["raw"]:active[-1].append((rx,r["sample_us"],r["steer"]))
        if r["raw"]:
            if last_raw is not None:
                delta=rx-last_raw["receive_ms"]
                rates[source].append(delta)
                sender=(r["sample_us"]-last_raw["sample_us"])/1000
                if delta>100 or sender>100:gap.append((index,round(delta,4),sender))
                require(r["sample_us"]>last_raw["sample_us"],"distinct source sample repeated")
            last_raw=r
        counts[source]+=1
        prev=r
    require(len(gathered)==11,"expected 10 alternating changes")
    for n,segment in enumerate(gathered):
        print(n,segment)
        require(all(segment[x] for x in ("center","go","play","gas","steer")),"mode missing deliberate controls")
    elapsed=prev["receive_ms"]-first
    require(elapsed>=1000*duration,"trace ends too soon")
    print("Observed receiver ms",round(elapsed,3),"maximum between adjacent rows ms",round(max_space,3))
    print("Input-boundary receiver ms",quantiles(edge_ms))
    print("Sequence observations row, missing count, boundary",holes)
    for source in [1,0]:
        print("motion" if source else "touch",counts[source],"rows, distinct raw intervals ms",quantiles(rates[source]))
    print("REVIEW gaps over 100 ms row, rx, sender",gap)
    suspicious=[h for h in holes if h[1]!=1 or h[2]=='other']
    if suspicious:issues.append("unexplained sequence gaps "+str(suspicious[:8]))
    if gap:issues.append("source or receive gap over 100 ms "+str(gap[:8]))
    if max_space>100:issues.append("adjacent receive gap over 100 ms")
    if holes:print("Boundary labels describe observations, not evidence of the cause.")
    if duration==1800:
        # Observe the first continuous two minutes of raw data under held
        # throttle in each segment. Never bridge a source or clock change.
        for n,data in enumerate(active):
            require(data and data[-1][0]-data[0][0]>=120000,"less than 120s under uninterrupted throttle")
            end=next(i for i,v in enumerate(data) if v[0]-data[0][0]>=120000)
            window=data[:end+1]
            intervals=[b[0]-a[0] for a,b in zip(window,window[1:])]
            stamps=[(b[1]-a[1])/1000 for a,b in zip(window,window[1:])]
            signs=[s>0 for _,_,s in window if abs(s)>.45]
            flips=sum(a!=b for a,b in zip(signs,signs[1:]))
            require(flips>=60,"insufficient steering changes")
            if gathered[n]["source"]=="motion" and sorted(intervals)[math.ceil(.95*len(intervals))-1]>35:
                issues.append("motion P95 over 35 ms in window "+str(n))
            print("Window",n,gathered[n]["source"],"raw span ms",round(sum(intervals),3),"reversals",flips,
                  "receiver",quantiles(intervals),"sender",quantiles(stamps))
    if issues:raise ReviewRequired(" / ".join(issues))
    print("PASS one capture, one connection, 10 explicit mode changes, 11 calibrations and continues. Same-Mac synthetic only.")

if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("file",type=Path)
    p.add_argument("--seconds",type=int,choices=(0,120,1800),default=0)
    a=p.parse_args()
    try:
        file=a.file.resolve()
        require(file.is_relative_to(ROOT/"Evidence/Phone") and file.parent.parent.name.endswith("-mode-synthetic") and
                file.name=="phone.csv","select an isolated handoff fixture")
        print("Synthetic SHA256",hashlib.sha256(file.read_bytes()).hexdigest())
        with file.open() as stream:check(stream,a.seconds)
    except ReviewRequired as e:
        print("REVIEW REQUIRED",e)
        raise SystemExit(3)
    except (TraceError,ValueError) as e:
        print("FAIL",e)
        raise SystemExit(2)
