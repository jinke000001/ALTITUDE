#!/usr/bin/python3
"""Verify four finishes across independent processes and the next start's data.
Rebuild elapsed time, both splits and exit speed from the positional samples.
"""
import csv,json,math,re,sys
from pathlib import Path
from Stage import ROOT,HERE,paths,require,sha,files,MANAGED,NATIVE,verify
from Run import STEPS

def close(a,b,tolerance=.0006):return math.isfinite(a) and abs(a-b)<=tolerance
def clocks(row):
    return tuple(float(row[k]) for k in ("best","a","b","exit"))

def review(label):
    work,proof=paths(label)
    info=json.loads((proof/"identity.json").read_text())
    pinned=json.loads((proof/"pinned.json").read_text())
    qa=work/"Isolated"/"ALTITUDE.app"
    main=ROOT/"Builds"/info["version"]/"ALTITUDE.app"
    require(verify(main,info["revision"])==files(main)==info["source"],"production build")
    require(pinned["protected"]==files(qa) and all(sha(main/p)==sha(qa/p) for p in [MANAGED,NATIVE]),"QA build")
    require(sha(work/"Isolated"/"Record.cs")==pinned["helper"],"different QA helper")
    observed={}
    def selection(sample,sport=0,long=False,timed=True):
        require((sample["sport"],sample["long"],sample["timed"])==(str(sport),str(long),str(timed)),sample)
    def check(data,expected):
        require(all(close(a,b,.0001) for a,b in zip(clocks(data),expected)),(data["label"],clocks(data),expected))
    empty=(0.,)*4
    best=empty
    finishes=[]
    last=0
    for step in STEPS:
        d=proof/step
        def load(name,delimiter="\t"):
            with (d/name).open() as src:
                return list(csv.DictReader(src,delimiter=delimiter))
        log=(d/"player.log").read_text(errors="replace")
        require(log.count("ALT check complete "+info["bundle"]+" "+step)==1 and "Exception:" not in log and "Error:" not in log,"runtime")
        events=load("events.tsv")
        require(float(events[0]["unix_ms"])>last,"events overlap")
        last=float(events[-1]["unix_ms"])
        require(not any(e["type"] in ("lost","hit","reset","selectionFailed","fault","seek-metres","replay-open") for e in events),"interrupted run")
        rows=load("scores.tsv")
        snap={r["label"]:r for r in rows}
        require(len(snap)==len(rows) and rows[0]["label"]=="menu" and rows[-1]["label"]=="done","sample sequence")
        require(all(r["id"]==info["bundle"] for r in rows),"identity")
        require(all(int(x["frame"])<int(y["frame"]) for x,y in zip(rows,rows[1:])),"order")
        menu=snap["menu"]
        selection(menu,int(step=="summit"),step=="summit")
        require(menu["state"]=="Menu","menu")
        check(menu,empty if step=="summit" else best)
        axes=load("axes.csv",",")
        ends=[e for e in events if e["type"]=="finish"]
        starts=[e for e in events if e["type"]=="begin"]
        if step in ("identity","summit","home"):
            require(not ends and not axes and len(starts)==int(step=="summit"),("unexpected driving",step))
            if step=="summit":
                selection(snap["return-rally"],0,True)
                check(snap["return-rally"],empty)
                selection(snap["short"])
                check(snap["short"],best)
                check(snap["started-short"],best)
                require(snap["started-short"]["loaded"]=="179","lost reference")
            continue
        ranked=step!="free"
        require(len(starts)==(1 if ranked else 3) and len(ends)==1 and len(axes)>7800,("race count",step))
        start=starts[0]["value"]
        require(start=="sport=0 mode="+("timed" if ranked else "free")+" source=keys kind=start profile=real rules=6 full=False",start)
        require(snap["go"]["state"]=="Play" and snap["result"]["state"]=="Result" and snap["map"]["state"]=="Menu",step)
        for key in ("start","go","result","map"):
            selection(snap[key],timed=ranked)
        require(all(i==int(a["tick"]) and a["source"]=="keys" and a["digital"]=="1" and a["sport"]=="0" and a["resets"]=="0" and not float(a["impact"]) for i,a in enumerate(axes)),"contact, reset or skipped input")
        require(float(axes[-1]["s_m"])>=1790 and sum(float(a["s_m"])>=1790 for a in axes)==1,"finish position")
        result=dict(kv.split("=",1) for kv in ends[0]["value"].split())
        require(result["eligible"]==str(ranked) and close(float(result["previous"]),best[0]),("eligibility",result))
        require(int(snap["go"]["loaded"])==(179 if ranked and best[0] else 0),"loaded marks")
        require(int(snap["result"]["crossed"])==(179 if ranked else 0),"earned marks")
        lines=[next(a for a in axes if float(a["s_m"])>=d) for d in (564,1162,1479)]
        elapsed=len(axes)/120
        data=(elapsed,(1+int(lines[0]["tick"]))/120,(1+int(lines[1]["tick"]))/120,float(lines[2]["speed_mps"])*3.6)
        for k in ("time","score"):
            require(close(float(result[k]),elapsed),("clock",step,k,result))
        require(all(close(float(x),y,.0051) for x,y in zip(result["splits"].split("/"),data[1:3])) and close(float(result["exit"]),data[3],.05001),("split or trap",step))
        won=ranked and (not best[0] or elapsed<best[0])
        require(won==(step in ("bronze","gold")) and result["written"]==str(won),("incorrect write",result))
        if won:best=data
        check(snap["map"],best)
        if not ranked:
            selection(snap["long"],0,True,False)
            check(snap["long"],empty)
            selection(snap["started-long"],0,True,False)
            selection(snap["ski"],1,False,False)
            selection(snap["started-ski"],1,True,True)
            check(snap["started-ski"],empty)
        print(step,round(elapsed,3),"s, loaded",snap["go"]["loaded"],"saved",won,"best",round(best[0],3),"s")
        finishes.append((step,elapsed))
    require(len(finishes)==4,"missing races")
    print("PASS seven independent entries, four timed or free finishes, two updates, two protected results, long/short, ski/rally and split persistence")
    print("Test-only identity. Original managed and controller hashes. No display, iPhone or FPS claims.")
if __name__=="__main__":review(sys.argv[1])
