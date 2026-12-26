#!/usr/bin/python3
"""Audit one completed local Unity/phone simulation. Never estimate end-to-end latency."""
import csv,json,itertools,math,sys,re,hashlib
from pathlib import Path
from Race import ROOT,HERE,MANAGED,NATIVE,sha,inventory,stage,verify,require,source
sys.path.insert(0,str(ROOT/"Tools"/"Phone"))
from analyze import records,analyze,quantiles

def read(path,separator="\t"):
    with path.open() as f:return list(csv.DictReader(f,delimiter=separator))

def validate(fs,folder,stops):
    def events(kind):return [x for x in fs["events"] if x["type"]==kind]
    def second(run):
        a=[r for r in fs["keys"] if int(r["run"])==run]
        relevant=[x for x in a if x["action"] in ("start","grid","go","pause","hold","resume","resumed","result")]
        require([x["action"] for x in relevant]==["start","grid","go"]+["pause","hold","resume","resumed"]*stops+["result"],("actions",run))
        require(all(r["linked"]==r["centered"]=="True" and (r["motion"]=="True")==bool(2-run)
                    and r["sport"]=="0" for r in relevant),"unexpected input or state")
        return relevant
    rows=fs["phone"]
    modes=[1,0]
    require(rows and {x["connection"] for x in rows}=={1},"more than one connection")
    require([k for k,v in itertools.groupby(rows,key=lambda r:r["motion"])]==modes,"source order")
    require(all(x["index"]==i and x["flags"] in (1,3) for i,x in enumerate(rows,1)),"gap in capture or lost state")
    require(all(not (r["throttle"] or r["brake"]) for r in rows if r["screen"] not in (1,2)),"inactive pedals")
    require(all(r["flags"]==3 or not any(r[n] for n in ["throttle","brake","steer","pitch"]) for r in rows),"uncalibrated input")
    messages=[x for x in rows if x["action"]]
    require([r["action"] for r in messages]==([8,3]+[4,3]*stops)*2+[7,2,8,1,8],"packet actions")
    require([r["sport"] for r in messages[-4:]]==[0,1,1,0],"switch without recalibration")
    require(all(r["flags"]==3 for r in messages if r["action"]==8),"calibration not accepted")
    require(all(r["screen"]==2 for r in messages if r["action"]==4),"pause away from racing")
    require(all(r["seq"]>q["seq"] and r["receive_ms"]>=q["receive_ms"] for q,r in zip(rows,rows[1:])),"non-monotone")
    gaps=[];missing=[]
    for a,b in zip(rows,rows[1:]):
        if b["seq"]!=a["seq"]+1:
            bound=any(a[k]!=b[k] for k in ("motion","screen","sport")) or a["action"]==8
            missing.append(dict(index=b["index"],skipped=b["seq"]-a["seq"]-1,boundary=bound))
        if b["receive_ms"]-a["receive_ms"]>100:gaps.append(b["index"])
    require(not gaps and not any(not r["boundary"] for r in missing),("review packet gaps",gaps[:8],missing[:8]))
    phases=events("phase")
    require([p["value"] for p in phases]==["menu 0"]+(["countdown 0","play 0"]+["pause 0","play 0"]*stops+["result 0"])*2+["menu 0","menu 1","menu 0"],"phase sequence")
    links=[dict(word.split("=",1) for word in r["value"].split()) for r in events("controller")]
    require(sum(x["qr"]=="True" for x in links)==1 and links[-1]["transport"]=="none","pairing count or close")
    online=next(i for i,x in enumerate(links) if x["connected"]=="True")
    require(all(x["connected"]=="True" and x["lost"]==x["qr"]=="False" and x["transport"]=="native" for x in links[online:-1]),"link left native mode")
    require(not any(events(k) for k in ("hit","lost","reset","replay-open","selectionFailed","suppressed")),"collision, reset or interrupted entry")
    require(len(events("finish"))==len(events("begin"))==2 and fs["keys"][-1]["action"]=="done","unfinished")
    require({x["run"] for x in fs["axes"]}=={"1","2"},"extra run")
    require(sum(1 for r in fs["keys"] if r["action"]=="pair")==1,"pair action count")
    for run,mode in enumerate(modes,1):
        name="motion" if mode else "touch"
        data=[x for x in fs["axes"] if int(x["run"])==run]
        require(len(data)>7200 and len(data)<=10800,"stage outside 60-90 s")
        require(all(x["source"]==name and x["sport"]=="0" and x["digital"]=="0" and x["resets"]=="0" and not float(x["impact"]) and int(x["tick"])==i for i,x in enumerate(data)),"step identity")
        require(all(math.isfinite(float(v)) for x in data for k,v in x.items() if k!="source"),"non-finite input")
        require(all(int(a["frame"])<=int(b["frame"]) and float(a["s_m"])<=float(b["s_m"]) for a,b in zip(data,data[1:])),"reordered input or progress")
        require(all(abs(float(x["steer"])*(.62+.38*abs(float(x["steer"])))-float(x["applied"]))<.00001 and abs(float(x["pitch"]))<.001 for x in data),"steering curve or axis leakage")
        require(min(float(x["applied"]) for x in data)<-.42 and max(float(x["applied"]) for x in data)>.42,"both steering directions")
        require(sum(float(x["brake"])>0 for x in data)>160 and sum(float(x["throttle"])>0 for x in data)>2000,"insufficient braking or throttle")
        require(not any(float(x["brake"]) and float(x["throttle"]) for x in data),"overlapping pedals")
        selected=second(run)
        starts=[x for x in phases if x["value"]=="pause 0" and int(x["run"])==run]
        resumes=[x for x in phases if x["value"]=="play 0" and int(x["run"])==run][1:]
        signals=[x for x in messages if x["action"]==4 and x["motion"]==mode]
        require(len(starts)==len(resumes)==len(signals)==stops,"pause count")
        interruptions=[]
        for j,(stop,cont,signal) in enumerate(zip(starts,resumes,signals)):
            i0,i1=int(stop["frame"]),int(cont["frame"])
            require(not any(i0<=int(x["frame"])<i1 for x in data),"paused physics")
            enter=next(i for i,x in enumerate(data) if int(x["frame"])>=i1)
            start,hold,resume,active=selected[3+j*4:7+j*4]
            require(enter==int(hold["tick"])==int(resume["tick"]),"pause clock")
            grace=data[enter:int(active["tick"])]
            require(len(grace)>10 and grace[0]["clear"]=="1" and all(not float(x[k]) for k in ("steer","pitch","brake","throttle","applied") for x in grace),"residual after resume")
            if stops==2:
                key=("throttle","brake")[j]
                require(signal[key]==1 and float(start[("gas","brake")[j]])==1 and float(data[enter-1][key])==1,"pedal not actually held at pause")
            interruptions.append([int(signal["throttle"]),int(signal["brake"]),len(grace)])
        begin=events("begin")[run-1]["value"]
        require(" mode=timed source="+name+" kind="+("start" if run==1 else "retry")+" profile=test " in begin and begin.endswith(" full=False"),"start type")
        result=dict(kv.split("=",1) for kv in events("finish")[run-1]["value"].split())
        require(result["eligible"]==result["written"]=="False" and abs(float(result["score"])-len(data)/120)<=.00051,"score or write")
        require(float(data[-2]["s_m"])<1790<=float(data[-1]["s_m"]),"finish line")
        deltas=[]
        for key,items in itertools.groupby((x for x in rows if x["motion"]==mode),key=lambda r:r["screen"]):
            if key!=2:continue
            raw=[i for i in items if i["raw"]]
            deltas.extend(b["receive_ms"]-a["receive_ms"] for a,b in zip(raw,raw[1:]))
        metric=quantiles(deltas)
        require(metric["n"]>=3500 and metric["p95"]<=35 and metric["max"]<=100,("inspect input spacing",metric))
        print(name,len(data),"ticks",result["score"],"s","pause [gas,brake,clear ticks]",interruptions,"raw receive spacing ms",metric)
    print("PASS one temporary pair. Received",len(rows),"rows, missing seq",missing[:8],"switch to touch, rematch and ski/rally return.")
    print("Same-host software exercise only. No camera, real iPhone, frame-rate or latency result.")

def load(label):
    box,d=stage(label)
    pinned=json.loads((box/"pinned.json").read_text())
    src=ROOT/"Builds"/pinned["version"]/"ALTITUDE.app"
    guest=box/"ALTITUDE.app"
    require(pinned["both"] and pinned["source"]==verify(src,pinned["revision"])==inventory(src),"pinned full build")
    require(inventory(guest)==pinned["guest"] and all(sha(guest/n)==sha(src/n) for n in [MANAGED,NATIVE]),"guest game or native changed")
    require(sha(box/"Pair.cs")==pinned["driver"],"script drift")
    for name,digest in pinned["client"].items():
        require(sha(box/Path(name).name)==digest,"client changed")
        if name.startswith("Tools/"):require(hashlib.sha256(source(pinned["revision"],name)).hexdigest()==digest,"release client mismatch")
    require((d/"BATCH_ONLY.txt").read_text().startswith("Test-only Unity") and (d/"test-ticks.csv").is_file() and not (d/"frames.csv").exists(),"incomplete exit")
    text=(d/"player.log").read_text(errors="replace")
    require(text.count("ALT paired race finished")==1 and "Exception:" not in text and "Error:" not in text,"unclean exit")
    require(not list(d.glob("*.png")),"unexpected image")
    with (d/"phone.csv").open() as f:r=[record for _,record in records(f)]
    return d,dict(phone=r,events=read(d/"events.tsv"),keys=read(d/"actions.tsv"),axes=read(d/"axes.csv",","))
if __name__=="__main__":
    folder,fs=load(sys.argv[1])
    required=int(sys.argv[2])
    require(required in (1,2),"stops")
    validate(fs,folder,required)
