#!/usr/bin/env python3
"""Same-Mac mode switching candidate only. No app launch or device access."""
import argparse
import hashlib
import re
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

HERE=Path(__file__).resolve().parent
TEST=HERE.parent
ROOT=HERE.parents[2]
STAGE=ROOT/".work/Phone/dual"
sys.path.insert(0,str(TEST/"Offline"))
from package_hook import dotnet,require

VARIANTS=("both","legacy-client","legacy-bridge","legacy-host","unknown-version")
BUNDLE="Assets/Altitude/Phone/Plugins/AltitudePhone.bundle"
MANAGED="Assets/Altitude/Phone/PhoneLink.cs"
CLIENT="Tools/Phone/iOS/AltitudePad/MotionSession.swift"


def prepare(path,variant):
    sdk,env=dotnet(ROOT/".work/Phone")
    output=path/".work/Phone"
    output.mkdir(parents=True)
    swift=(TEST/"FeedCheck.swift").read_text()
    if variant!="legacy-client":
        swift=swift.replace("        switch f[0] {","        if dual(f){return}\n        switch f[0] {")
        swift=swift.replace("        guard sendSample else","        dualSample()\n        guard sendSample else")
        swift+="\n"+(HERE/"Driver.swift").read_text()
    client=(subprocess.check_output(["git","show","d0a15dd:"+CLIENT],cwd=ROOT).decode()
            if variant=="legacy-client" else (STAGE/CLIENT).read_text())
    if variant=="unknown-version":
        require(client.count('("X-Altitude-Input","2")')==1,"version header not found")
        client=client.replace('("X-Altitude-Input","2")','("X-Altitude-Input","3")')
    (path/"FeedCheck.swift").write_text(swift)
    (path/"MotionSession.swift").write_text(client)
    bridge=(TEST/"BridgeCheck.cs").read_text().split("    // A fresh pedal press",1)[0]
    bridge+=(HERE/"Handoff.cs.in").read_text()
    (path/"Bridge.cs").write_text(bridge)
    shutil.copyfile(ROOT/"Assets/Altitude/Core/PadEvidence.cs",path/"PadEvidence.cs")
    if variant=="legacy-bridge":
        (path/"PhoneLink.cs").write_bytes(subprocess.check_output(["git","show","d0a15dd:"+MANAGED],cwd=ROOT))
    else:
        shutil.copyfile(STAGE/MANAGED,path/"PhoneLink.cs")
    (path/"Handoff.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>
    <UseAppHost>false</UseAppHost><NoWarn>CS0169;CS0649</NoWarn>
    <RestoreSources>$(MSBuildThisFileDirectory)</RestoreSources>
    </PropertyGroup></Project>""")
    for name in ("FeedCheck.swift","MotionSession.swift","Bridge.cs","PhoneLink.cs","PadEvidence.cs"):
        print(variant,name,hashlib.sha256((path/name).read_bytes()).hexdigest(),flush=True)
    subprocess.run(["swiftc","-swift-version","5","-O","-whole-module-optimization","-o",output/"feed-check",
                    STAGE/"Tools/Phone/Shared/LinkTransport.swift","MotionSession.swift","FeedCheck.swift"],cwd=path,check=True)
    subprocess.run([sdk,"build","-c","Release","--verbosity","quiet"],cwd=path,env=env,check=True)
    return [sdk,path/"bin/Release/net10.0/Handoff.dll"],env


def exercise(path,variant,folder,seconds):
    cmd,env=prepare(path,variant)
    if folder is None:
        print("PASS prepared only. No plug-in loaded.")
        return 0
    stored=STAGE/BUNDLE
    if variant=="legacy-host":
        stored=ROOT/"Builds/0.1.21/ALTITUDE.app/Contents/PlugIns/AltitudePhone.bundle"
        old=hashlib.sha256((stored/"Contents/MacOS/AltitudePhone").read_bytes()).hexdigest()
        require(old=="57834966d64cdbe4a3d75c255b073a536c550072933ea0169b3500436a23e955","unexpected legacy host")
    require(stored.resolve()==stored,"expected isolated candidate or installed host")
    subprocess.run(["codesign","--verify","--strict",stored],check=True)
    print(variant,"plug-in",hashlib.sha256((stored/"Contents/MacOS/AltitudePhone").read_bytes()).hexdigest(),flush=True)
    link=path/BUNDLE
    link.parent.mkdir(parents=True)
    link.symlink_to(stored,target_is_directory=True)
    folder.mkdir()
    # The client only receives transient pairing pixels on standard input.
    # No browser or invitation output enters the log.
    with (folder/"run.log").open("x") as log:
        result=subprocess.run([*cmd,variant,str(seconds),str(folder)],cwd=path,env=env,
                              stdout=log,stderr=subprocess.DEVNULL)
    print(("PASS" if not result.returncode else "FAIL"),variant,"exit",result.returncode,flush=True)
    return result.returncode


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--same-host",help="opt into a short, private LAN listener and same-host peers, unique series name")
    p.add_argument("--mode",choices=(*VARIANTS,"matrix"),default="both")
    p.add_argument("--seconds",type=int,choices=[0,120,1800],default=0)
    global STAGE
    group=p.add_mutually_exclusive_group()
    group.add_argument("--relay",action="store_true",help="use the isolated 02 relay branch")
    group.add_argument("--project",action="store_true",help="read the integrated sources and plug-in in this project")
    a=p.parse_args()
    if a.project:
        STAGE=ROOT
    elif a.relay:
        STAGE=ROOT/".work/Phone/relay"
    out=None
    if a.same_host:
        require(re.fullmatch("[0-9A-Za-z_-]{1,24}",a.same_host),"simple unique label required")
        out=ROOT/"Evidence/Phone"/(a.same_host+"-mode-synthetic")
        out.mkdir()
    failures=[]
    for mode in VARIANTS if a.mode=="matrix" else [a.mode]:
        scratch=ROOT/".work/Phone"
        scratch.mkdir(parents=True,exist_ok=True)
        with tempfile.TemporaryDirectory(dir=scratch) as temp:
            if exercise(Path(temp),mode,out/mode if out else None,a.seconds if mode=="both" else 0):
                failures.append(mode)
    require(not failures,"failed variants "+str(failures))

if __name__=="__main__":
    try:main()
    except subprocess.CalledProcessError as e:raise SystemExit(e.returncode)
    except ValueError as e:
        print("FAIL",e)
        raise SystemExit(2)
