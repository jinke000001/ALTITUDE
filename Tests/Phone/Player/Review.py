#!/usr/bin/env python3
"""Read-only checks for the QA-only Player or the production-pair reconnection fixture."""
from collections import Counter, defaultdict
from pathlib import Path
import argparse
import csv
import hashlib
import itertools
import json
import re
import sys

ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/"Tools/Phone"))
from analyze import records,analyze,TraceError,quantiles
sys.path.insert(0,str(ROOT/"Tests/Phone/Offline"))
from package_hook import require,MANAGED,NATIVE

def sha(path):
    require(path.resolve()==path and path.is_file(),"redirected or missing file")
    return hashlib.sha256(path.read_bytes()).hexdigest()

def first_values(r):
    return [float(r[k]) for k in ("steer","pitch","throttle","brake")]

def trace(folder):
    file=folder/"phone.csv"
    print("Synthetic phone SHA",sha(file))
    with file.open() as stream:r=[v for _,v in records(stream)]
    with file.open() as stream:summary=analyze(stream,"simulation",allow_switch=True)
    require(r and all(x["index"]==i for i,x in enumerate(r,1)),"trace dropped a record")
    require(all(x["flags"]==3 or not any(first_values(x)) for x in r),"residual locked input")
    require(all(x["motion"] or x["z"]==0 for x in r),"motion leaked into touch")
    changes=summary["input_mode_changes"]
    print("Trace rows",len(r),"connections",len(set(x["connection"] for x in r)),
          "raw source changes",len(changes),"missing sequence values inside segments",
          sum(c["absent_sequence_numbers"] for c in summary["captures"]),
          "at source changes",summary["absent_during_input_switches"])
    print("Input-boundary receiver delta ms",quantiles([c["rx_gap_ms"] for c in changes]))
    print("Actions",dict(Counter(x["action"] for x in r if x["action"])))
    print("Boundary observations, count only. Sequence numbers can be consumed by dropped state frames.")
    return r,changes

def recovery(folder,rows,edges):
    require(len(edges)==2 and [x["motion"] for x in edges]==[0,1],"unexpected switch")
    expected=[(1,1),(1,0),(2,0),(3,0),(4,0),(4,1)]
    groups=[(k,list(g)) for k,g in itertools.groupby(rows,key=lambda x:(x["connection"],x["motion"]))]
    require([k for k,g in groups]==expected,"unexpected reconnect or mode")
    retries=[]
    for (conn,motion),group in groups:
        keys=[x for x in group if x["action"]]
        require([x["action"] for x in keys[:2]]==[8,3],"center then explicit continue required")
        live=[x for x in group if x["screen"]==2]
        require(live and not any(first_values(live[0])) and keys[1]["index"]<live[0]["index"],"first play frame")
        if not motion:
            # No additional scripted stick gestures during the quiet hold.
            # Consecutive distinct timestamps close to 60 Hz come from the
            # production timer. A keepalive reusing sensor data cannot count.
            pressed=lambda r:r["raw"]==1 and r["throttle"]==1 and r["brake"]==0 and r["steer"]>.45 and r["pitch"]<-.4
            def windows():
                run=[]
                for x in live:
                    if pressed(x):run.append(x)
                    elif run:yield run;run=[]
                if run:yield run
            held=max(windows(),key=len,default=[])
            require(len(held)>=55,"timer lost or not restarted")
            steps=[(b["sample_us"]-a["sample_us"])/1000 for a,b in zip(held,held[1:])]
            dt=quantiles(steps)
            require(0<min(steps) and dt["max"]<100 and 12<dt["p50"]<21 and dt["p95"]<35,
                    "touch timer has missing or duplicate ticks")
            require(held[-1]["sample_us"]-held[0]["sample_us"]>=1_100_000,"short hold")
            if conn>1:
                require(group[0]["flags"]==5 and all(not any(first_values(r)) for r in group if r["index"]<=keys[0]["index"]),
                        "unexpected automatic resume")
            print("Connection",conn,"touch timer held raw stamps",len(held),"ms",dt)
        retries.extend(x for x in keys if x["action"]==6)
    require(len(retries)==3 and all(x["screen"]==3 for x in retries),"not all retries entered receiver")
    for x in retries:
        new=next((y for y in rows[x["index"]:] if y["motion"]!=x["motion"] or y["sport"]!=x["sport"]),None)
        require(new and new["receive_ms"]-x["receive_ms"]<220 and not any(first_values(new)),"old command was not queued near transition")
    lines=(folder/"run.log").read_text()
    require(lines.count("PASS suspension ")==3 and "PASS clean close" in lines and
            "PASS old retry" in lines and lines.count("old retry cleared")==2 and "Runtime provider Assembly-CSharp" in lines and
            "FAIL" not in lines,"missing managed consumption assertions")
    print("PASS three suspended touch sessions restored by production timer. Three accepted old retry events flushed; two debounced mode transitions. Same-Mac processes only.")

def read_table(folder,name):
    file=folder/name
    print(name,"SHA",sha(file))
    with file.open() as stream:
        return list(csv.DictReader(stream,delimiter="\t" if name.endswith(".tsv") else ","))

def recovery_frames(folder,events):
    """Locate real Player images of the locked touch reconnect, never a pairing page."""
    state=None
    outage=None
    pending=None
    found=[]
    for e in events:
        frame=int(e["frame"])
        if e["type"]=="controller":
            fields=dict(pair.split("=",1) for pair in e["value"].split())
            if fields.get("transport")=="none":
                state=pending=None
                continue
            require(fields.get("transport")=="native" and fields.get("qr")=="False",
                    "synthetic native sessions only")
            state=fields
            if state.get("connected")=="False":
                outage=frame
                pending=None
            elif (outage is not None and frame>outage and state.get("center")=="False"
                  and state.get("lost")=="True" and state.get("motion")=="False"):
                pending=frame
            else:pending=None
            continue
        if (e["type"]!="ui" or not state or pending is None or
            not re.fullmatch(r"ui-\d{3}-lost\.png",e["value"])):continue
        require(frame>=pending,"image before recovered connection")
        image=folder/e["value"]
        print("Inspect image",image.name,"SHA",sha(image),"offline frame",outage,
              "reconnected",pending,"UI",frame,"touch online, not yet centered")
        found.append(image)
    require(len(found)==1,"expected one captured interval after touch reconnect and before deliberate center")
    print("Image linked to controller log. Confirm the rendered wording and layout visually.")

def player(folder,rows,edges):
    # Restrict to our test fixture. A normal player session including a
    # manually paired phone must never be evaluated as generated input.
    tag=folder.name.removesuffix("-synthetic")
    require(re.fullmatch(r"player-[a-zA-Z0-9-]+",tag),"select a synthetic-only player")
    stage=ROOT/".work/Phone"/tag
    fixed=json.loads((stage/"pinned.json").read_text())
    mask=fixed["routeMask"]
    manual=fixed["manualFocus"]
    require(type(mask)==int and 0<mask<32 and type(manual)==bool,"wrong manifest")
    print("Revision",fixed["revision"],"manifest",fixed["manifest"],"route mask",mask,"manual foreground",manual)
    events=read_table(folder,"events.tsv")
    axes=read_table(folder,"axes.csv")
    build=next(x["value"] for x in events if x["type"]=="build").split(" / ")[0]
    require(re.fullmatch(r"[0-9]+(?:\.[0-9]+){2}",build),"missing fixed version")
    src=ROOT/"Builds"/build/"ALTITUDE.app"
    require(build==fixed["version"] and sha(ROOT/"Evidence"/build/"app.sha256")==fixed["manifest"],
            "manifest version mismatch")
    qa=stage/"ALTITUDE.app"
    for key,base in [("source",src),("qa",qa)]:
        actual={str(f.relative_to(base)):sha(f) for f in base.rglob("*") if f.is_file()}
        require(actual==fixed[key],"source or QA build changed")
    require(fixed["source"][MANAGED]==fixed["qa"][MANAGED] and fixed["source"][NATIVE]!=fixed["qa"][NATIVE],
            "expected original assembly and a test-only replacement bridge")
    if fixed.get("batch"):
        require(sha(stage/"before-batch.json") and (folder/"BATCH_ONLY.txt").is_file(),"batch metadata missing")
        prior=json.loads((stage/"before-batch.json").read_text())
        require(prior["qa"][NATIVE]==fixed["qa"][NATIVE] and prior["source"]==fixed["source"],"batch receiver mismatch")
        require(not (folder/"frames.csv").exists() and (folder/"controller-ticks.csv").is_file(),"ambiguous presentation data")
        print("PASS original managed DLL. Batch simulation with isolated receiver and virtual M, no real presentation.")
    else: print("PASS original + QA app unchanged since staging. Synthetic bridge only.")
    ctrls=[]
    for event in events:
        if event["type"]!="controller":continue
        state=dict(k.split("=",1) for k in event["value"].split())
        state["frame"]=int(event["frame"])
        if state["transport"]=="none":continue
        require(state["transport"]=="native" and state["qr"]=="False","not the closed QA fixture")
        ctrls.append(state)
    mode=[b for a,b in zip(ctrls,ctrls[1:]) if b["motion"]!=a["motion"]]
    require(len(edges)==len(mode)==10 and all(int(s["motion"]=="True")==r["motion"] and
            s["connected"]=="True" and s["center"]=="False" for s,r in zip(mode,edges)),"controller log disagrees with receiver")
    require(sum(x["connected"]=="False" for x in ctrls)==1,"expected one controlled suspension only")
    require(set(x["connection"] for x in rows)=={1,2},"unexpected connection count")
    for edge in edges:
        start=edge["index"]-1
        cmds=[r["action"] for r in rows[start:] if r["action"]][:2]
        require(cmds==[8,3] and rows[start]["flags"]==1 and not any(first_values(rows[start])),"wrong switch order")
    starts=[r for r in events if r["type"]=="begin"]
    require(len(starts)==5 and all("profile=test" in r["value"] and "kind=start" in r["value"] for r in starts),
            "unexpected profile, start or restart")
    selected=[]
    atlas=False
    for r in events:
        if r["type"]=="atlas":atlas=r["value"]=="open"
        if r["type"]=="begin":atlas=False
        if r["type"]=="distance-choice":
            require(atlas,"selection outside atlas")
            fields=dict(pair.split("=",1) for pair in r["value"].split())
            selected.append((int(fields["sport"]),fields["full"]))
    route=[(i,d) for i in range(5) if mask & (1<<i) for d in ("True","False")]
    require(selected==route,"wrong route or failed restoration")
    require([int(re.search(r"sport=([0-4])",r["value"])[1]) for r in starts]==list(range(5)),
            "wrong sport at start")
    for i,r in enumerate(starts):
        require("full="+str(bool(mask & (1<<i))) in r["value"],"wrong route started")
    choices=[r for r in rows if r["action"]==11]
    require([r["sport"] for r in choices]==[i for i,d in route],"receiver and game disagree on length changes")
    for r,(_,long) in zip(choices,route):
        require(r["screen"]==0 and r["flags"]==1 and not any(first_values(r)),"length change not disarmed")
        cmds=[x["action"] for x in rows[r["index"]:] if x["action"]]
        if long=="True":require(cmds[:3]==[7,8,3],"must show selected route then re-center before starting")
        else:require(cmds[:1]==[2],"must restore short route before leaving")
    require(not any(r["type"]=="selectionFailed" for r in events),"selection failed")
    print("PASS atlas choices",selected,"starts match route, all restores verified.")
    phases=[(int(r["frame"]),r["value"].split()[0]) for r in events if r["type"]=="phase"]
    firstBegin=int(starts[0]["frame"])
    blocked=[(int(r["frame"]),r["value"]) for r in events if r["type"]=="play-window" and int(r["frame"])>=firstBegin]
    focus=[(int(r["frame"]),r["value"]) for r in events if r["type"]=="focus" and int(r["frame"])>=firstBegin]
    if manual:
        require([v for f,v in blocked] in (["blocked","available"],["available"]),"expected a single availability change")
        require([v for f,v in focus]==["background","foreground"],"operator focus changes not recorded")
        first=min(focus[0][0],blocked[0][0])
        back=blocked[-1][0]
        pauses=[f for f,s in phases if s=="pause" and firstBegin<=f<=back]
        require(len(pauses)==1 and firstBegin<pauses[0]<=first and first<back and focus[-1][0]<=back,"no matching pause")
        resume=next((f for f,s in phases if s=="play" and f>pauses[0]),None)
        require(resume is not None and resume>back,"manual continue too early")
        require(not any(pauses[0]<=int(x["frame"])<resume for x in axes),"unfocused physics tick")
        recorded=[r for r in rows if r["screen"]==3]
        firstPause=list(itertools.takewhile(lambda r:r["screen"]==3,rows[recorded[0]["index"]-1:]))
        require(len(firstPause)>=2 and all(not r["action"] and not any(first_values(r)) for r in firstPause),
                "phone auto-resumed or moved during manual hold")
        print("PASS manual hold, pause",pauses[0],"blocked",first,"back",back,"play",resume,"neutral receiver rows",len(firstPause))
    else:require(not blocked and not focus,"unexpected focus loss in non-manual scenario")
    require(sum(phase=="pause" for f,phase in phases)==15+int(manual),"wrong pause count")
    def frames(items):
        seq=iter(items)
        latest=None
        pending=next(seq,None)
        for row in axes:
            frame=int(row["frame"])
            while pending and pending[0]<=frame:
                latest=pending[1];pending=next(seq,None)
            yield row,latest
    # A reconnect can resume the same sport and source. Treat each period of
    # play separately, even if no mode changed on either side of an outage.
    transitions=[(int(r["frame"]),(i,r["value"].split()[0],int(r["value"].split()[1])))
                 for i,r in enumerate(events) if r["type"]=="phase"]
    require([f for f,_ in transitions]==sorted(f for f,_ in transitions),"phase clock moved backwards")
    beginnings=set()
    lastFrame=-1
    for row,entry in frames(transitions):
        require(entry and entry[1]=="play","physics advanced outside play")
        require(int(row["frame"])>=lastFrame and int(row["sport"])==entry[2],"wrong step frame or sport")
        lastFrame=int(row["frame"])
        if entry[0] not in beginnings:
            beginnings.add(entry[0])
            require(row["clear"]=="1" and float(row["applied"])==0 and not any(first_values(row)),
                    "first step did not clear all controls")
    play={i for _,(i,state,_) in transitions if state=="play"}
    require(len(play)==16+int(manual) and beginnings==play,"missing or unexpected play segment")
    print("PASS",len(beginnings),"fresh starts and resumes, including same-input reconnection. Clear set, all axes and applied steering neutral.")
    for row,ctrl in frames([(x["frame"],x) for x in ctrls]):
        require(ctrl and ctrl["connected"]=="True" and ctrl["center"]=="True" and ctrl["lost"]=="False" and
                row["source"]==("motion" if ctrl["motion"]=="True" else "touch"),"unarmed axes or stale source")
    counts=defaultdict(list)
    for sport,g in itertools.groupby(axes,key=lambda r:int(r["sport"])):
        group=list(g)
        require(all(int(x["tick"])==i for i,x in enumerate(group)),"simulation step jump")
        for source,values in itertools.groupby(group,key=lambda r:r["source"]):
            data=list(values)
            counts[sport].append(source)
            require(not any(first_values(data[0])),"transition frame carried input")
            require(all(any(float(x[k])<-.35 for x in data) and any(float(x[k])>.35 for x in data) for k in ("steer","pitch")),
                    "missing bidirectional steering or pitch")
            require(all(any(float(x[k])==1 for x in data) for k in ("throttle","brake")),"missing pedals")
            print("Sport",sport,source,len(data),"physics ticks from frame",data[0]["frame"],"to",data[-1]["frame"])
    require(list(counts)==list(range(5)) and all(x==["motion","touch","motion"] for x in counts.values()),"sport coverage")
    require(rows[-1]["screen"]==0 and rows[-1]["sport"]==5 and rows[-1]["flags"]==3,"expected completion in the two-axis practice menu")
    print("PASS",len(axes),"physics rows. 5 starts,",15+int(manual),"pauses, 10 source changes, 1 planned disconnect, scripted re-centers, no simulation ticks during intermissions.")
    print("QA-only Unity Player. No production networking, real device, timing or display assessment.")
    return events

if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder",type=Path)
    parser.add_argument("--ui",action="store_true",help="require a logged -altTell image after a scripted touch reconnect")
    a=parser.parse_args()
    try:
        folder=a.folder.resolve()
        require(folder.parent==ROOT/"Evidence/Phone" and folder.name.endswith("-synthetic"),"synthetic evidence folder required")
        if folder.name.endswith("-recovery-synthetic") and not a.ui:recovery(folder,*trace(folder))
        elif folder.name.startswith("player-"):
            events=player(folder,*trace(folder))
            if a.ui:recovery_frames(folder,events)
        else:raise ValueError("unknown fixture")
    except (TraceError,ValueError,KeyError,OSError) as e:
        print("FAIL",str(e) if isinstance(e,(TraceError,ValueError)) else type(e).__name__)
        raise SystemExit(2)
