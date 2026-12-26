#!/usr/bin/env python3
"""Offline clock/continuity review of a NativeBundleCheck --soak --multi capture.
No real phone verdict, device connection, discovery, screen capture or network.
"""
import argparse
import datetime as dt
import hashlib
import io
import math
import re
import sys
from collections import Counter
from pathlib import Path

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/"Tools/Phone"))
from analyze import records,quantiles,TraceError

SPORTS=[0,1,2,3,4,0,6,5,4,3,0]
GAINS=[100,80,125,100,80,125,100,80,125,80,100]
DURATION=1800
QUIET=60.25
AXES=("steer","pitch","throttle","brake")


def need(ok,text):
    if not ok:
        raise ValueError(text)


def iso(epoch):
    return dt.datetime.fromtimestamp(epoch,dt.timezone.utc).isoformat(timespec="milliseconds").replace("+00:00","Z")


def anchor(log,key):
    m=re.search(r" ANCHOR "+key+r" mark_s=([\d.]+) before_s=([\d.]+) unix_s=([\d.]+) after_s=([\d.]+)",log)
    need(m,"missing "+key+" anchor")
    mark,lo,wall,hi=map(float,m.groups())
    need(mark<=lo<=hi and hi-lo<.1,"unordered "+key+" anchor")
    return mark,wall-.5*(lo+hi),hi-lo


def audit(log,data,preview=False):
    need("Same-host private-address native client" in log and "Not camera/Wi-Fi" in log,"use synthetic multi-sport logs only")
    start,wall0,_=anchor(log,"begin")
    active,wall,bracket=anchor(log,"active")
    capture=re.search(r"CAPTURE uptime_before_s=([\d.]+) uptime_after_s=([\d.]+)",log)
    need(capture,"missing capture epoch")
    lo,hi=map(float,capture.groups())
    need(start<lo<=hi<active,"capture bracket order")
    origin=(lo+hi)*.5
    print("Synthetic sessions only. UTC anchors are external references. Durations and posture windows use the monotonic sample clock.")
    print("Clock begin", iso(start+wall0),"capture",iso(origin+wall),"active",iso(active+wall))
    print(f"Capture lead {(active-origin)*1000:.4f} ms, capture bracket {(hi-lo)*1e6:.3f} us, clock read bracket {bracket*1e6:.3f} us")
    pairs=[(int(k),int(ms)) for k,ms in re.findall(r"SIM pair (\d+) (\d+) ms",log)]
    need([k for k,_ in pairs]==list(range(1,11)),"expected 10 synthetic pairings")
    print("Same-Mac invite decoding and neutral handshake ms (includes 130 ms wait)",[ms for _,ms in pairs])
    changes=re.findall(r"(?m)^\s*([\d.]+) SIM change (\d+), sport (\d+), same connection, sensitivity (\d+), grip side (-?1)$",log)
    schedule=[]
    for index,(stamp,step,sport,gain,grip) in enumerate(changes,1):
        need(index<len(SPORTS) and int(step)==index and int(sport)==SPORTS[index] and
             int(gain)==GAINS[index] and int(grip)==(-1)**index,"unexpected switching order")
        schedule.append(start+float(stamp))
    for name in ("TIMER","POLL"):
        gaps=re.findall(r"(?m)^\s*([\d.]+) "+name+r" gap ([\d.]+) ms",log)
        print(name,"diagnostic gaps reported",len(gaps),"largest ms",max([float(x[1]) for x in gaps],default=0),
              "over 100 ms UTC",[(iso(start+float(stamp)+wall),ms) for stamp,ms in gaps if float(ms)>100])
    switches=[]
    samples=0
    n=0
    holes=Counter()
    rejected=[]
    raw_at=None
    prev=None
    frames=[]
    rx=[];source=[];echo=[];deltas=[]
    posture=[[],[]]
    waveform=0
    neutral_rows=0
    max_error=0.0
    edge=Counter()
    epochs=[]
    last_center=-1
    for line,r in records(data):
        n+=1
        need(r["index"]==n and r["connection"]==1 and r["motion"]==1,"mixed capture or missing row "+str(n))
        need(r["flags"] in (1,3),"unexpected lost input at row "+str(n))
        need(r["flags"]==3 or not any(r[k] for k in AXES),"nonzero uncentered output at row "+str(n))
        if prev is not None:
            need(r["receive_ms"]>=prev["receive_ms"] and r["sample_us"]>=prev["sample_us"],"backward time at row "+str(n))
            gap=r["seq"]-prev["seq"]-1
            need(gap>=0,"packet order at row "+str(n))
            if gap:
                kind="sport" if r["sport"]!=prev["sport"] else "screen" if r["screen"]!=prev["screen"] else "center" if prev["action"]==8 else "other"
                holes[kind]+=gap
                rejected.append((n,gap,kind))
            for k in ("throttle","brake"):
                if prev[k]!=r[k]:edge[(k,r[k])]+=1
        if prev is None or r["sport"]!=prev["sport"]:
            switches.append(r["sport"])
            need(switches==SPORTS[:len(switches)],"route order at row "+str(n))
            if prev is not None:need(r["flags"]==1,"old calibration on sport change")
        if r["action"]==8:
            need(len(epochs)+1==len(switches),"missing or duplicate route center")
            last_center=r["sport"]
            epochs.append(r["receive_ms"])
            need(r["flags"]==3 and not any(r[k] for k in AXES),"non-neutral center event")
        if r["flags"]==3:
            need(last_center==r["sport"],"calibrated input before recenter")
        prev=r
        if not r["raw"]:continue
        samples+=1
        stamp=r["sample_us"]*1e-6
        sec=stamp-active
        if raw_at is not None:
            delta=r["receive_ms"]-raw_at["receive_ms"]
            sensor=(r["sample_us"]-raw_at["sample_us"])*.001
            need(sensor>0,"duplicate raw sensor stamp")
            rx.append(delta)
            source.append(sensor)
            if delta>100:frames.append((n,round(delta,3),round(sensor,3),iso(origin+r["receive_ms"]*.001+wall)))
        raw_at=r
        if r["echo_ms"]>=0:echo.append(r["echo_ms"])
        # Distinct OS timebases: this offset assumes no Mac sleep. It must
        # never be interpreted as end-to-end device or display latency.
        deltas.append((origin-stamp)*1000+r["receive_ms"])
        if r["flags"]!=3 or r["screen"]!=2 or not (0<=sec<DURATION):continue
        need(round(100*r["sensitivity"])==GAINS[len(switches)-1],"sensitivity disagrees with route")
        side=1 if len(switches)%2==1 else -1
        angle=math.degrees(math.atan2(-side*r["y"],-side*r["x"]))
        pitch=math.degrees(math.asin(min(1,max(-1,r["z"]))))
        rest=sec<QUIET or sec>DURATION-QUIET
        if rest:
            slot=0 if sec<QUIET else 1
            posture[slot].append((stamp,*(abs(r[k]) for k in AXES)))
        # During switching the client releases both pedals and emits a fixed
        # centered pose while waiting for the new page and acknowledgement.
        if not rest and abs(angle)<1e-8 and abs(pitch+34)<1e-8:
            neutral_rows+=1
            if not preview:
                need(any(-1.2<stamp-change<.1 for change in schedule),"unexpected stationary reading during drive")
            continue
        expected=.58*math.sin(sec*.4) if rest else 30*math.sin(sec*2.05)
        tilt=-34+(.55 if rest else 13)*math.cos(sec*1.72)
        err=max(abs(angle-expected),abs(pitch-tilt))
        max_error=max(err,max_error)
        waveform+=1
    need(samples>=2,"incomplete synthetic data")
    print("Rows",n,"distinct",samples,"one connection, routes",switches)
    print("Skipped sequence counts",dict(holes),"row/gap/context",rejected)
    print("Center observations UTC", [iso(origin+wall+x*.001) for x in epochs])
    print("Pedal press/release counts",[(k,edge[(k,1)],edge[(k,0)]) for k in ("throttle","brake")])
    print("Receiver intervals ms",quantiles(rx),"source intervals ms",quantiles(source))
    print("Recent challenge echoes ms",quantiles(echo))
    print("Approximate same-Mac source to receive offsets ms",quantiles(deltas),"minimum",round(min(deltas),4))
    print("Intervals over 100 ms (row, rx, source, UTC)",frames)
    print("Waveform observations",waveform,"neutral transition rows",neutral_rows,"maximum absolute error degrees",round(max_error,8))
    for k,bucket in enumerate(posture):
        if not bucket:
            need(preview,"missing quiet screen interval")
            continue
        first,final=bucket[0][0],bucket[-1][0]
        peaks=[max(v[i] for v in bucket) for i in range(1,5)]
        print(("First" if k==0 else "Last"),"quiet UTC",iso(first+wall),iso(final+wall),f"{final-first:.6f}s",len(bucket),"peak",peaks)
        if not preview:need(final-first>=60 and not any(peaks),"quiet window not satisfied")
    if preview:
        print("IN PROGRESS only. No complete soak or fault verdict.")
        return
    end,wall_end,_=anchor(log,"end")
    stop,wall_stop,_=anchor(log,"stop")
    print("Active end",iso(end+wall_end),f"duration {end-active:.6f}s, final stop",iso(stop+wall_stop),f"UTC offset drift {(wall_end-wall)*1000:.3f} ms")
    need(end-active>=DURATION and stop>end,"duration not reached")
    if max(wall0,wall,wall_end,wall_stop)-min(wall0,wall,wall_end,wall_stop)>.1:
        print("REVIEW wall clock drift > 100 ms. UTC estimates during the run may be unreliable.")
    need(switches==SPORTS and len(epochs)==len(switches) and len(schedule)==10,"missing route or center")
    need(not holes["other"],"sequence gaps need manual review")
    need(all(edge[(k,1)]==edge[(k,0)]>0 for k in ("throttle","brake")),"unpaired pedal")
    need(max_error<.0001,"synthetic phase or orientation mismatch")
    need(quantiles(rx)["p95"]<=35,"interval p95 exceeds 35 ms")
    fault=re.findall(r"(?m)^\s*([\d.]+) SIM fault (\d+) / (.*?) -> neutral observed (\d+) ms",log)
    need(len(fault)==9,"missing fault injection")
    for i,(offset,number,name,ms) in enumerate(fault):
        expected=("sensor gap","suspend","360ms phone event-loop pause")[i%3]
        need(int(number)==i+1 and name==expected and 0<=int(ms)<500,"fault type or duration")
        # Console row clock is after reconnect. The integer elapsed value was
        # captured specifically at the first neutral observation.
        print("Fault",number,name,ms,"ms to observed neutral. Recovery log at",iso(start+float(offset)+wall_stop))
    need("PASS native synthetic regression only." in log and "FAIL " not in log,"fixture did not exit successfully")
    if frames:print("REVIEW individual intervals over 100 ms before interpreting any gap.")
    print("PASS recorded integrity, 10 switches, two quiet windows and 9 injected faults. No iPhone or hand-to-screen verdict.")


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("log",type=Path)
    parser.add_argument("trace",type=Path)
    parser.add_argument("--preview",action="store_true",help="partial capture, never a completed verdict")
    a=parser.parse_args()
    try:
        b=a.trace.read_bytes()
        if a.preview:b=b[:b.rfind(b"\n")+1]
        else:print("Capture SHA256",hashlib.sha256(b).hexdigest())
        log=a.log.read_text()
        audit(log,io.TextIOWrapper(io.BytesIO(b),encoding="utf-8-sig",newline=""),a.preview)
    except (OSError,ValueError,TraceError) as e:
        print("FAIL",str(e) if type(e)==ValueError or isinstance(e,TraceError) else type(e).__name__)
        return 2
    return 0


if __name__=="__main__":
    raise SystemExit(main())
