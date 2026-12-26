#!/usr/bin/env python3
"""Synthetic stream integrity fixtures around source changes, never open a socket."""
from pathlib import Path
import argparse
import hashlib
import io
import sys

root=Path(__file__).resolve().parents[3]
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument("--project",action="store_true",help="test the installed analysis tool")
args=parser.parse_args()
stage=root if args.project else root/".work/Phone/dual"
sys.path.insert(0,str(stage/"Tools/Phone"))
from analyze import analyze,HEADER,TraceError

def probe(**changes):
    fields=dict(index=2,connection=1,receive_ms=740,seq=5,sample_us=100,raw=1,motion=0,echo_ms=3,
                x=0,y=0,z=0,steer=0,pitch=0,throttle=0,brake=0,action=0,screen=3,sport=3,flags=1,sensitivity=1)
    fields.update(changes)
    body=','.join(HEADER)+'\n1,1,40,1,250000,1,1,3,-1,0,0,0,0,0,0,0,3,3,3,1\n'+','.join(str(fields[k]) for k in HEADER)+'\n'
    return analyze(io.StringIO(body),"simulation",allow_switch=True)

print("Analyzer SHA",hashlib.sha256((stage/"Tools/Phone/analyze.py").read_bytes()).hexdigest())
for f in [1,5]:
    a=probe(flags=f)
    edge=a["input_mode_changes"][0]
    print("700ms synthetic, 3 missing seq, lost="+str(f==5),edge)
    assert edge["rx_gap_ms"]==700 and edge["skipped_seq"]==3 and edge["lost"]==(f==5)
    assert a["absent_during_input_switches"]==3 and len(a["input_switch_gaps_over_100_ms"])==1
    assert all(c["sample_ms"] is None for c in a["captures"])
for k,v in [("steer",.05),("throttle",1),("screen",2),("flags",3),("connection",2),("index",3),("seq",1)]:
    try:probe(**{k:v})
    except TraceError:continue
    raise AssertionError(k)
assert not probe(receive_ms=140)["input_switch_gaps_over_100_ms"]
print("PASS cross-mode receiver gaps, sequence losses and lost flags. No cross-mode sensor subtraction. 7 invalid transitions rejected.")
