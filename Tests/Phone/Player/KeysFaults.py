#!/usr/bin/python3
"""Fault samples stay in memory. Test transitions at the earliest consumed step."""
import csv,io,contextlib,sys
from pathlib import Path
from KeysReview import review,check

def run(folder):
    review(folder)
    axes=(folder/"axes.csv").read_text().splitlines()
    rows=list(csv.DictReader(axes))
    cols=axes[0].split(",")
    with (folder/"actions.tsv").open() as src:
        keys={a["action"]:int(a["frame"]) for a in csv.DictReader(src,delimiter="\t")}
    class Memory:
        def __truediv__(self,name):
            return self if name=="axes.csv" else folder/name
        def open(self,**kw):
            return io.StringIO("\n".join(bad))
    missed=[];total=0
    for action in ("start","resume","reset","launch"):
        i=next(i for i,row in enumerate(rows) if int(row["frame"])>keys[action])
        check(int(rows[i]["throttle"])==int(action=="launch"),"original accelerator")
        for name in ("throttle","steer","pitch","brake"):
            total+=1
            bad=axes[:]
            s=bad[i+1].split(",")
            s[cols.index(name)]="0" if s[cols.index(name)]=="1" else "1"
            bad[i+1]=",".join(s)
            try:
                with contextlib.redirect_stdout(io.StringIO()):review(Memory())
            except ValueError:continue
            missed.append((action,rows[i]["frame"],name))
    print(total,"faults",len(missed),"accepted",missed)
    check(not missed,"unexpected acceptance")

if __name__=="__main__":run(Path(sys.argv[1]))
