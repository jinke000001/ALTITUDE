#!/usr/bin/env python3
"""Exercise the actual SwiftUI controller code or same-Mac WebKit. No phone or Player."""
from pathlib import Path
import argparse
import hashlib
import os
import re
import subprocess
import sys
import tempfile

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[3]
FIX=ROOT/"Tests/Phone"
sys.path.insert(0,str(FIX/"Offline"))
from package_hook import require,verify,source,NATIVE
PLUGIN="Assets/Altitude/Phone/Plugins/AltitudePhone.bundle/Contents/MacOS/AltitudePhone"


def change(text,before,after):
    require(text.count(before)==1,"fixture source changed")
    return text.replace(before,after)


def native(work,opt):
    files=[]
    for name in ("Shared/LinkTransport.swift","iOS/AltitudePad/MotionSession.swift","iOS/AltitudePad/PadViews.swift"):
        src=source("Tools/Phone/"+name,opt.revision)
        print("UI",name,hashlib.sha256(src).hexdigest())
        file=work/Path(name).name
        file.write_bytes(src)
        files.append(file)
    code=(HERE.parent/"Preview.swift").read_text()
    if opt.confirmed:
        screens=(HERE/"SelectedPreview.swift.in").read_text().replace("MASK",str(opt.mask))
        if opt.labels:
            # Append only a read-only getter to the isolated test copy, after
            # recording the original hash. Production files remain untouched.
            with (work/"PadViews.swift").open("a") as ui:
                ui.write('\nextension ControllerPanel { var qaLabel:String { [lineTitle,destination,routeName].joined(separator:"|") } }\n')
            marker='                    try render(view,size:CGSize(width:752'
            screens=(HERE/"ExpectedLabels.swift.in").read_text()+change(screens,marker,
                '                    guard view.qaLabel==expectedLabels[sport][selection-1] else {print("FAIL route label",name);exit(2)}\n'+marker)
        code=code[:code.index("        let samples=")]+screens
    else:
        code=change(code,'("legacy",PadDisplay','''("motion-rally",PadDisplay([1,0,0,0,0,0,0,0,2,1])!),
                ("touch-car",PadDisplay([1,0,0,1,0,0,0,0,2,0])!),
                ("motion-plane",PadDisplay([1,0,3,0,0,0,0,0,2,1])!),
                ("wing-menu",PadDisplay([1,0,4,1,0,0,0,0,2,1])!),
                ("ground-menu",PadDisplay([1,0,6,1,0,0,0,0,2,0])!),
                ("prior",PadDisplay([1,0,1,1,0,0,0,0,2,1])!),
                ("legacy",PadDisplay''')
        code=change(code,"for (name,state) in samples {",'''for (name,var state) in samples {
                let masks=["motion-rally":1,"touch-car":1,"motion-menu":2,"touch-menu":4,"motion-plane":8,"wing-menu":16]
                state.routeMask=state.dual && name != "prior" ? MASK : 0
                guard state.offersLength==((masks[name] ?? 0) & MASK != 0) else {
                    print("FAIL native length visibility",name)
                    exit(2)
                }'''.replace("MASK",str(opt.mask)))
        code=change(code,"26 macOS","38 macOS")
    script=work/"Preview.swift"
    script.write_text(code)
    return files+[script]


def web(work,opt):
    harness=(FIX/"PluginHarness.swift").read_text()
    if opt.app:harness=change(harness,PLUGIN,str(opt.app.resolve().relative_to(ROOT)/NATIVE))
    else:
        path=ROOT/PLUGIN
        require(path.resolve()==path,"redirected bridge")
        subprocess.run(["codesign","--verify","--strict",path.parents[2]],check=True)
    (work/"PluginHarness.swift").write_text(harness)
    code=(FIX/"WebKitCheck.swift").read_text()
    if opt.compact:code=change(code,"width:844,height:390","width:568,height:260")
    if opt.mask or opt.confirmed:
        legacy=opt.mask&15
        commands=f"api.state(-1,{legacy});"
        if opt.mask>15:commands+=f"api.state(-2,{opt.mask});"
        if opt.confirmed:commands+="api.state(-3,0);"
        code=change(code,"api.open(0,0,0)",commands+"api.open(0,0,0)")
    code=change(code,"let img=try await web.takeSnapshot",'''guard api.decode()==nil, await js("return location.hash.length")=="0" else {
            check(false,"unconsumed pairing attempt")
            return
        }
        let img=try await web.takeSnapshot''')
    probe=(HERE/("SelectedWeb.swift.in" if opt.confirmed else "WebChecks.swift.in")).read_text().replace("MASK",str(opt.mask)).replace("EXPECTED","true" if opt.mask else "false")
    if opt.labels:
        probe=(HERE/"ExpectedLabels.swift.in").read_text()+probe
        for selection,marker in enumerate(('            if idx<5 {try? await snap("short','                try? await snap("long')):
            expect='expectedLabels[Int(idx)]['+str(selection)+']'
            statement="""            if idx<5 {
                let label=await js("return [$('stage').textContent,$('title').textContent,$('route').textContent.split('/').pop().trim()].join('|')")
                check(label=="""+expect+""","wrong route label for sport "+String(idx))
            }
"""
            probe=change(probe,marker,statement+marker)
    code=change(code,'        try? await snap("menu")',probe+'        try? await snap("menu")')
    code=code.replace("20*256","20*1024").replace("deadline:.now()+16","deadline:.now()+27")
    (work/"Local.swift").write_text(code)
    return [work/"PluginHarness.swift",work/"Local.swift"]


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("surface",choices=["native","web"])
    parser.add_argument("--app",type=Path)
    parser.add_argument("--revision")
    parser.add_argument("--mask",type=int,choices=range(32),default=1)
    parser.add_argument("--labels",action="store_true",help="check the exact 10 course names, destinations and distances")
    parser.add_argument("--confirmed",action="store_true",help="09 controller, verify the actual selection from Mac")
    parser.add_argument("--compact",action="store_true",help="568 by 260 WebKit. SwiftUI always tests two sizes.")
    parser.add_argument("--same-host",action="store_true",help="use the local private interface for one temporary WebKit pair")
    parser.add_argument("--series",help="new synthetic evidence image prefix. Without this flag only compile.")
    opt=parser.parse_args()
    require(not opt.labels or opt.confirmed,"--labels also needs --confirmed")
    require(bool(opt.app)==bool(opt.revision),"specify both --app and --revision or neither")
    if opt.app:
        verify(opt.app,opt.revision)
        require(source(PLUGIN,opt.revision)==(opt.app/NATIVE).read_bytes(),"wrong plug-in identity")
    if opt.confirmed:
        require(b'bool full)' in source("Assets/Altitude/Phone/PhoneLink.cs",opt.revision),
                "confirmed routes require the 09 receiver")
    if opt.mask>15:
        require(b'RouteMask <= 31' in source("Assets/Altitude/Phone/PhoneLink.cs",opt.revision),
                "fifth-sport masks require the optional 07 receiver")
    if opt.surface=="native":require(not opt.same_host and not opt.compact,"native captures both sizes offline")
    elif opt.series:require(opt.same_host,"WebKit requires explicit --same-host")
    if opt.series:
        require(re.fullmatch("[A-Za-z0-9_-]{1,24}",opt.series),"invalid image series")
        require(not any((ROOT/"Evidence/Phone").glob(opt.series+"-*.png")),"use an unused series")
    scratch=ROOT/".work/Phone"
    scratch.mkdir(exist_ok=True,parents=True)
    with tempfile.TemporaryDirectory(dir=scratch) as name:
        work=Path(name)
        binary=work/"panels"
        files=(native if opt.surface=="native" else web)(work,opt)
        subprocess.run(["swiftc","-swift-version","5","-O","-whole-module-optimization","-o",binary,*files],check=True)
        if not opt.series:
            print("Prepared, no UI or network started.")
            return
        subprocess.run([binary],cwd=ROOT,env=dict(os.environ,SERIES=opt.series),stderr=subprocess.DEVNULL,check=True,timeout=45)
        files=list((ROOT/"Evidence/Phone").glob(opt.series+"-*.png"))
        count=38 if opt.surface=="native" else 5
        if opt.confirmed:
            offered=bin(opt.mask).count("1")
            count=4*(5+offered) if opt.surface=="native" else 7+offered
        require(len(files)==count,"unexpected image count")
        print("PASS",len(files),"simulated controller screens. No iPhone deployment.")


if __name__=="__main__":main()
