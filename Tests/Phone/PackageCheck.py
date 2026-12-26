#!/usr/bin/env python3
"""Read-only package audit. No QR reading, network listener or app launch."""
import argparse
import base64
import hashlib
import re
import subprocess
import sys
from pathlib import Path

root=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(root/"Tools/Phone"))
from analyze import HEADER,records,TraceError


def require(ok,msg):
    if not ok:
        raise ValueError(msg)


def check(bundle,page,csharp=None,native=None):
    binary=bundle/'Contents/MacOS/AltitudePhone'
    subprocess.run(['codesign','--verify','--strict',str(bundle)],check=True,capture_output=True)
    linked=subprocess.check_output(['nm','-gU',str(binary)]).decode()
    entry=set(re.findall(r'\b_(az_\w+)\b',linked))
    if csharp is None:csharp=(root/'Assets/Altitude/Phone/PhoneLink.cs').read_text()
    imported=set(re.findall(r'\bextern\s+(?:int|void)\s+(az_\w+)\(',csharp))
    require(len(entry)==8 and entry==imported,"C# import and bundle exports differ")
    if native is None:native=(root/'Tools/Phone/Mac/NativeBridge.swift').read_text()
    require(entry==set(re.findall(r'@_cdecl\("(az_\w+)"\)',native)),"native C exports differ")
    require(','.join(HEADER) in csharp,"evidence header differs from C#")
    raw=binary.read_bytes()
    html=page if isinstance(page,bytes) else page.read_bytes()
    require(raw.count(base64.b64encode(html))==1,"embedded page differs from selected HTML")
    require(html.count(b'__PAD_SOCKET__')==1,"unexpected embedded endpoint template")
    print("PASS",bundle.relative_to(root),"signature and",len(entry),"C# imports/exports")
    print("Mach-O sha256",hashlib.sha256(raw).hexdigest(),"size",len(raw))
    print("embedded HTML sha256",hashlib.sha256(html).hexdigest(),"size",len(html))


def check_trace(file):
    # Parse numeric rows only. Do not echo the path, input, raw values or errors.
    count=0
    last=0
    motion=None
    prior=None
    changes=0
    with file.open("r",encoding="utf-8-sig",newline="") as f:
        for _,r in records(f):
            if r["index"]==1:
                last=0
                motion=r["motion"]
            require(r["index"]==last+1,"missing or reordered rows")
            if r["motion"]!=motion:
                require(prior is not None and r["connection"]==prior["connection"] and
                        r["seq"]>prior["seq"] and r["receive_ms"]>=prior["receive_ms"] and
                        r["screen"] not in (1,2) and r["flags"]!=3 and
                        all(r[k]==0 for k in ("steer","pitch","throttle","brake")),
                        "unsafe source transition")
                motion=r["motion"]
                changes+=1
            prior=r
            last=r["index"]
            count+=1
    require(count>0,"empty capture")
    if changes:print("Unarmed input mode changes within the same connection",changes)
    print("PASS numeric CSV",len(HEADER),"allowed columns,",count,"rows, uninterrupted index within each capture")


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--app',type=Path)
    p.add_argument('--web',type=Path,default=root/'Tools/Phone/Web/Controller.html')
    p.add_argument('--trace',type=Path,nargs='*',default=[])
    a=p.parse_args()
    try:
        bundle=a.app/'Contents/PlugIns/AltitudePhone.bundle' if a.app else root/'Assets/Altitude/Phone/Plugins/AltitudePhone.bundle'
        check(bundle.resolve(),a.web)
        for f in a.trace:
            check_trace(f)
    except (OSError,ValueError,TraceError,subprocess.CalledProcessError):
        print("FAIL package identity, C# imports, signature, page or numeric trace validation")
        return 2
    return 0

if __name__=='__main__':
    raise SystemExit(main())
