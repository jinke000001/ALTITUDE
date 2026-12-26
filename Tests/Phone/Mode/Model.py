#!/usr/bin/env python3
"""Reproduce start/stop races in ControllerModel without loading any device framework."""
from pathlib import Path
import argparse
import hashlib
import subprocess
import sys
import tempfile

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[2]
WORK=ROOT/".work/Phone"
IOS=Path("Tools/Phone/iOS/AltitudePad")

def main():
    p=argparse.ArgumentParser(description=__doc__)
    group=p.add_mutually_exclusive_group()
    group.add_argument("--candidate",action="store_true",help="use a staged fix in .work/Phone/guard")
    group.add_argument("--before",action="store_true",help="use original source from d9197f7")
    group.add_argument("--stage", help="isolated source folder under .work/Phone")
    a=p.parse_args()
    source = WORK/"guard" if a.candidate else ROOT
    if a.stage:
        import re
        if not re.fullmatch('[a-zA-Z0-9_-]{1,42}',a.stage):p.error("invalid stage")
        source=WORK/a.stage
        if source.resolve(strict=True)!=source:p.error('redirected stage')
    def read(file):
        path=IOS/file
        body=(subprocess.check_output(["git","show","d9197f7:"+str(path)],cwd=ROOT)
              if a.before else (source/path).read_bytes())
        print(file,hashlib.sha256(body).hexdigest(),flush=True)
        return body.decode()
    app=read("AltitudePadApp.swift")
    status=read("MotionSession.swift")
    views=read("PadViews.swift")
    if "accent:true,enabled:motionHint == nil" not in views:raise ValueError("recheck current recenter binding")
    app=app[app.index("private struct GripAdvice"):app.index("@main struct AltitudePadApp")]
    status=status[status.index("struct MotionSample"):status.index("/// One main-queue socket")]
    fixture=(HERE/"ModelCheck.swift").read_text()
    if "private var scanGeneration:" in app:
        # .11b dual-mode clients get the inline fallback. Keep the legacy assertion on older sources.
        old='=="未收到动作数据，请检查动作权限"'
        if fixture.count(old)!=2:raise ValueError("recheck expected timeout messages")
        fixture=fixture.replace(old,'=="未收到动作，点「改用触控」"')
    body=fixture+"\n"+status+"\n"+app
    if "import UIKit" in body or "import CoreMotion" in body or "import AVFoundation" in body:
        raise ValueError("isolated test must not load a device framework")
    WORK.mkdir(exist_ok=True,parents=True)
    with tempfile.TemporaryDirectory(dir=WORK) as tmp:
        file=Path(tmp)/"ModelCheck.swift"
        file.write_text(body)
        exe=Path(tmp)/"model"
        print("Fixture",hashlib.sha256(body.encode()).hexdigest(),flush=True)
        subprocess.run(["swiftc","-parse-as-library","-swift-version","5",file,"-o",exe],check=True)
        result=subprocess.run([exe],timeout=12)
        raise SystemExit(result.returncode)

if __name__=="__main__":
    try:main()
    except (ValueError,OSError,subprocess.CalledProcessError,subprocess.TimeoutExpired) as ex:
        print("FAIL",str(ex) if isinstance(ex,ValueError) else type(ex).__name__)
        sys.exit(2)
