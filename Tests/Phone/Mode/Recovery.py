#!/usr/bin/env python3
"""Load a manifest-pinned Assembly-CSharp.dll, real Mac plug-in and matching Swift client in two test processes. Never opens the app itself."""
import argparse
import hashlib
import re
import subprocess
import sys
import tempfile
from pathlib import Path

HERE=Path(__file__).resolve().parent
TEST=HERE.parent
ROOT=HERE.parents[2]
WORK=ROOT/".work/Phone"
sys.path.insert(0,str(TEST/"Offline"))
from package_hook import MANAGED,NATIVE,attach,dotnet,require,source,verify
from Handoff import BUNDLE,CLIENT

def prepare(path,app,revision,hashes):
    sdk,env=dotnet(WORK)
    output=path/".work/Phone"
    output.mkdir(parents=True)
    link=path/BUNDLE
    link.parent.mkdir(parents=True)
    link.symlink_to((app/NATIVE).parents[2],target_is_directory=True)
    require((link/"Contents/MacOS/AltitudePhone").resolve()==app/NATIVE,"incorrect bundle")
    feed=(TEST/"FeedCheck.swift").read_text()
    feed=feed.replace("        switch f[0] {","        if dual(f){return}\n        switch f[0] {")
    feed=feed.replace("        guard sendSample else","        dualSample()\n        guard sendSample else")
    feed+="\n"+(HERE/"Driver.swift").read_text()
    feed=feed.replace('        case "switch":','''        case "double-swap":
            let first=pad.switchInput()
            let duplicate=pad.switchInput()
            print(first && !duplicate ? "one":"unexpected")
            fflush(stdout)
        case "switch":''')
    (path/"Feed.swift").write_text(feed)
    harness=(TEST/"BridgeCheck.cs").read_text().split("    // A fresh pedal press",1)[0]
    harness=harness[:harness.index("namespace UnityEngine")]+harness[harness.index("\nclass Check"):]
    harness+=(HERE/"Recovery.cs.in").read_text()+(HERE/"Handoff.cs.in").read_text()
    setup='        if(mode=="legacy-client"||mode=="legacy-host"'
    require(harness.count(setup)==1,"handoff fixture changed")
    harness=harness.replace(setup,'        if(mode=="recovery"){ Recovery();return; }\n'+setup)
    (path/"Bridge.cs").write_text(harness)
    (path/"PadEvidence.cs").write_bytes(source("Assets/Altitude/Core/PadEvidence.cs",revision))
    (path/"Recovery.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>
    <UseAppHost>false</UseAppHost><NoWarn>CS0169;CS0649</NoWarn>
    <RestoreSources>$(MSBuildThisFileDirectory)</RestoreSources>
    </PropertyGroup></Project>""")
    attach(path,app,TEST/"Offline",hashes)
    for f in ["Tools/Phone/Shared/LinkTransport.swift",CLIENT,"Tools/Phone/Mac/InputGate.swift","Tests/Phone/Replay.swift"]:
        (path/Path(f).name).write_bytes(source(f,revision))
    for f in sorted(path.iterdir()):
        if f.is_file():print("Source",f.name,hashlib.sha256(f.read_bytes()).hexdigest(),flush=True)
    sw=["swiftc","-swift-version","5","-O","-whole-module-optimization"]
    subprocess.run([*sw,"LinkTransport.swift","MotionSession.swift","Feed.swift","-o",output/"feed-check"],cwd=path,check=True)
    subprocess.run([*sw,"InputGate.swift","Replay.swift","-o",output/"replay"],cwd=path,check=True)
    subprocess.run([sdk,"build","-c","Release","-v","quiet"],cwd=path,env=env,check=True)
    lib=path/"bin/Release/net10.0"
    require(hashlib.sha256((lib/"Assembly-CSharp.dll").read_bytes()).hexdigest()==hashes[MANAGED],"wrong assembly")
    return [sdk,lib/"Recovery.dll","recovery","0"],env

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--app",required=True,type=Path)
    p.add_argument("--revision",required=True)
    p.add_argument("--same-host",help="enable a synthetic, same-host private connection and write under a new evidence label")
    args=p.parse_args()
    app=args.app.resolve()
    hashes=verify(app,args.revision)
    if args.same_host:
        require(re.fullmatch("[A-Za-z0-9_-]{1,24}",args.same_host),"choose an alphanumeric evidence label")
        dest=ROOT/"Evidence/Phone"/(args.same_host+"-recovery-synthetic")
        dest.mkdir()
    WORK.mkdir(exist_ok=True,parents=True)
    with tempfile.TemporaryDirectory(dir=WORK) as scratch:
        temp=Path(scratch)
        cmd,env=prepare(temp,app,args.revision,hashes)
        if args.same_host:
            with (dest/"run.log").open("x") as log:
                result=subprocess.run([*cmd,str(dest)],cwd=temp,env=env,stdout=log,stderr=subprocess.DEVNULL,timeout=90)
            print((dest/"run.log").read_text())
            require(result.returncode==0,"actual bridge test failure")
            with (dest/"phone.csv").open("rb") as stream:
                subprocess.run([temp/".work/Phone/replay"],stdin=stream,check=True,cwd=temp)
        else:
            print("Prepared only, no listener or game process.")
    require(verify(app,args.revision)==hashes,"app changed")
    print("PASS fixed package retained")
if __name__=="__main__":
    try:main()
    except (ValueError,OSError,subprocess.CalledProcessError,subprocess.TimeoutExpired) as ex:
        print("FAIL",str(ex) if isinstance(ex,ValueError) else type(ex).__name__)
        raise SystemExit(2)
