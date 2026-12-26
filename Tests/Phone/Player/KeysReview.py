#!/usr/bin/python3
"""Review guest Player input transitions. Virtual Unity keyboard only, never device/FPS."""
import bisect,csv,sys,math,re
from pathlib import Path

def check(ok,problem):
    if not ok:raise ValueError(problem)

def review(proof):
    def read(name,delimiter="\t"):
        with (proof/name).open(newline="") as src:
            return list(csv.DictReader(src,delimiter=delimiter))
    check((proof/"BATCH_ONLY.txt").read_text().startswith("Unity virtual keyboard."),"test identity")
    key=read("actions.tsv")
    ev=read("events.tsv")
    axes=read("axes.csv",",")
    def values(name):
        return [e["value"] for e in ev if e["type"]==name]
    def sequence(actual,expected):
        check(actual==expected,(actual[:55],expected))
    sequence([k["action"] for k in key if k["action"]!="drive"],
             "boot free free-up timed timed-up full full-up short short-up early start stale-start release-start accelerate pause stale-pause resume stale-resume release-resume accelerate-left reset stale-reset release-reset accelerate-right retry release-retry launch finish rematch rematch-up hold-countdown hold-countdown-up map map-up ski ski-up return return-up close-map close-map-up done".split())
    one={k["action"]:k for k in key}
    check(all(float(k["time"])<float(n["time"]) and int(k["frame"])<int(n["frame"]) for k,n in zip(key,key[1:])),"clock")
    for state,names in [("Menu","boot start map-up ski-up return-up done"),("Play","release-start pause stale-resume reset release-reset retry"),("Countdown","stale-start release-retry launch rematch-up hold-countdown"),("Pause","stale-pause resume map"),("Result","finish rematch")]:
        for label in names.split():
            check(one[label]["state"]==state,(label,one[label]))
    check(one["ski-up"]["sport"]=="1" and one["done"]["sport"]=="0","sport")
    sequence(values("mode"),["free","timed"])
    sequence(values("distance-choice"),["sport=0 full=True","sport=0 full=False"])
    sequence(values("atlas"),["open","closed"])
    starts=[x for x in ev if x["type"]=="begin"]
    check(len(starts)==3,"start count")
    run,retry,again=[s["run"] for s in starts]
    check(len({run,retry,again})==3,"run ID")
    for s,kind in zip(starts,("start","retry","retry")):
        check(s["value"].startswith("sport=0 mode=timed source=keys kind="+kind+" profile=test ") and s["value"].endswith("full=False"),s)
    check(axes and {a["run"] for a in axes}=={run,retry},"race count")
    for a in axes:
        check(a["source"]=="keys" and a["sport"]=="0" and all(math.isfinite(float(v)) for k,v in a.items() if k!="source"),a)
    for race in (run,retry):
        part=[int(a["tick"]) for a in axes if a["run"]==race]
        check(part==list(range(len(part))),("discontinuity",race))
    def window(a,b):
        return [x for x in axes if int(one[a]["frame"])<int(x["frame"])<=int(one[b]["frame"])]
    def demand(start,end,gas,steer,reset):
        samples=window(start,end)
        check(len(samples)>=12,(start,"too few",len(samples)))
        for x in samples:
            check([float(x[f]) for f in ("throttle","steer","brake","pitch","resets")]==[gas,steer,0,0,reset],(start,x))
            if gas:check(x["digital"]=="1",x)
        return len(samples)
    suppressed=demand("start","release-start",0,0,0)
    demand("accelerate","pause",1,0,0)
    check(not window("pause","resume") and one["stale-pause"]["tick"]==one["resume"]["tick"],"clock advanced in pause")
    suppressed+=demand("resume","release-resume",0,0,0)
    demand("accelerate-left","reset",1,-1,0)
    suppressed+=demand("reset","release-reset",0,0,1)
    demand("accelerate-right","retry",1,1,1)
    for label in ("release-start","release-resume","release-reset"):
        check(one[label]["neutral"]=="True",("lost neutral gate",label))
    check(one["launch"]["neutral"]=="False","fresh input not armed")
    driven=[a for a in axes if a["run"]==retry]
    check(len(driven)>6000 and all(a["throttle"]=="1" for a in driven[:20]),"launch")
    check(all(x["resets"]=="0" and x["digital"]=="1" for x in driven),"assisted or reset")
    check({float(x["steer"]) for x in driven}=={-1,0,1} and any(x["brake"]=="1" for x in driven),"turn/brake")
    # Events are queued after Update. The preceding frame is the last
    # possible command behind each sample, including the first step at GO.
    frames=[int(k["frame"]) for k in key]
    for row in driven:
        previous=bisect.bisect_left(frames,int(row["frame"]))-1
        check(previous>=0,"step without a decision")
        keys=key[previous]["keys"].split("+") if key[previous]["keys"] else []
        check(set(keys)<={"W","A","S","D"} and len(keys)==len(set(keys)),"unsupported controls")
        wanted=[int("W" in keys),int("S" in keys),int("D" in keys)-int("A" in keys),0]
        check([float(row[f]) for f in ("throttle","brake","steer","pitch")]==wanted,("input",keys,row))
    results=[e for e in ev if e["type"]=="finish"]
    check(len(results)==1 and results[0]["run"]==retry and "eligible=False" in results[0]["value"] and "written=False" in results[0]["value"],("guest finish",results))
    result=results[0]["value"]
    check(abs(float(re.search(r"\btime=([\d.]+)",result)[1])-len(driven)/120)<.0006,"stopwatch")
    decisions=[k for k in key if k["action"]=="drive"]
    check(len(decisions)>200 and min(float(b["time"])-float(a["time"]) for a,b in zip(decisions,decisions[1:]))>=.12499,"decision schedule")
    print("PASS Menu, free/timed, full/short, start, pause/resume, reset, retry, finish, rematch, atlas, ski/rally")
    print("PASS",suppressed,"physics steps with held inputs suppressed. Fresh acceleration at GO. Zero paused ticks.")
    print("PASS",len(decisions),"virtual steering decisions,",len(driven),"ticks.",result)
    print("Virtual keyboard in isolated Mac Player, no system input, iPhone or frame-rate claim.")

if __name__=="__main__":review(Path(sys.argv[1]))
