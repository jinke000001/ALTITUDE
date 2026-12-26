#!/usr/bin/env python3
"""Nonactivating WebKit touch fallback. Private connection in memory, optional post-pair UI snapshots."""
import argparse
from pathlib import Path
import os
import re
import subprocess
import tempfile

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[2]

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--same-host",action="store_true",help="opt in to temporary private interface on the same Mac")
    p.add_argument("--relay",action="store_true",help="test the 02 patch, map toggle and relay handoff")
    p.add_argument("--snapshots",help="write only controller surfaces with an unused evidence series name")
    p.add_argument("--project",action="store_true",help="read the integrated plug-in in this project")
    p.add_argument("--compact",action="store_true",help="use a small landscape WebKit viewport")
    args=p.parse_args()
    stage=ROOT/(".work/Phone/relay" if args.relay else ".work/Phone/dual")
    if args.project:stage=ROOT
    source=(HERE.parent/"WebKitCheck.swift").read_text()
    source=source.replace('        try? await snap("menu")','''        let profile=await js("return [window.isSecureContext,typeof DeviceMotionEvent,typeof DeviceOrientationEvent].join(' / ')")
        log("macOS WebKit private HTTP: secure context / motion / orientation = "+profile)
        try? await snap("menu")''')
    if args.relay:
        source=source.replace('        try? await snap("menu")','''        try? await snap("menu")
        check(await js("return $('map').offsetWidth>0 && $('aux').offsetWidth>0 && $('map').innerText==='山图'")=="true","visible menu and mode")
        await tap("map",code:7)
        await tap("map",code:7)
        await tap("aux",code:9)
        log("PASS map open, close, timing buttons")
        api.state(0,1)
        await wait(170)
        await tap("center",code:8)
        api.state(4,1)
        await wait(170)
        check(await js("return $('left').lastElementChild.innerText==='接力骑行' && $('go').innerText==='再来一次' && $('right').lastElementChild.innerText==='山图' && $('map').hidden")=="true","ski finish labels")
        try? await snap("relay")
        await tap("left",code:2)
        await tap("go",code:6)
        await tap("right",code:7)
        api.state(0,2)
        await wait(170)
        check(api.flags==1,"relay disarms before bike")
        try? await snap("bike")
        log("PASS ski result left to bike, other retry and map buttons intact")
        api.state(0,0)
        await wait(170)
        await tap("center",code:8)
        api.state(4,0)
        await wait(170)
        check(await js("return $('left').lastElementChild.innerText==='重试'")=="true","non-ski retry label")
        await tap("left",code:6)
        log("PASS other result has no bike shortcut")
        api.state(0,0)
        await wait(170)''')
    env=os.environ.copy()
    if args.compact:
        source=source.replace("width:844,height:390","width:568,height:260")
    if args.snapshots:
        assert args.same_host and re.fullmatch(r"[0-9A-Za-z_-]{1,24}",args.snapshots)
        assert not any((ROOT/"Evidence/Phone").glob(args.snapshots+"-wk-*"))
        source=source.replace('let img=try await web.takeSnapshot', '''guard api.decode()==nil, await js("return location.hash.length")=="0" else {check(false,"UI only");return}
        let img=try await web.takeSnapshot''')
        if not args.project:
            source=source.replace('fileURLWithPath:"Evidence/Phone/', 'fileURLWithPath:"../../../Evidence/Phone/')
        env["SERIES"]=args.snapshots
    else:
        source=re.sub('        try\\? await snap\\("[a-z]+"\\)','',source)
        source=source[:source.index('    @MainActor static func snap(')]+source[source.index('    @MainActor static func run()'):]
    bundle=stage/"Assets/Altitude/Phone/Plugins/AltitudePhone.bundle"
    assert bundle.resolve()==bundle
    subprocess.run(["codesign","--verify","--strict",bundle],check=True)
    scratch=ROOT/".work/Phone"
    scratch.mkdir(parents=True,exist_ok=True)
    with tempfile.TemporaryDirectory(dir=scratch) as work:
        executable=Path(work)/"local-web"
        script=Path(work)/"Local.swift"
        script.write_text(source)
        subprocess.run(["swiftc","-swift-version","5","-O","-whole-module-optimization","-o",executable,
                        HERE.parent/"PluginHarness.swift",script],check=True)
        if args.same_host:
            subprocess.run([executable],check=True,cwd=stage,stderr=subprocess.DEVNULL,env=env)
        else:
            print("Prepared only. No listener opened.")

if __name__=="__main__":
    main()
