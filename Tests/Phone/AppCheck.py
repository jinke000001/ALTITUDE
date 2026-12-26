#!/usr/bin/env python3
"""Audit a chosen ALTITUDE.app. Never launches the game or installs to a device.

No listener unless --same-host. This option uses the packaged plug-in's private
LAN port for a same-Mac synthetic client. Pairing pixels stay in RAM.
"""
import argparse
import hashlib
import re
import shlex
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

from Offline.package_hook import ROOT, MANAGED, NATIVE, attach, dotnet, require, source, verify
from PackageCheck import check, check_trace

FIXTURE = ROOT / "Tests/Phone"
WORK = ROOT / ".work/Phone"
PROOF = ROOT / "Evidence/Phone"
BUNDLE = "Contents/PlugIns/AltitudePhone.bundle"


def slot(name):
    if not re.fullmatch(r"[0-9a-zA-Z_-]{1,32}",name):
        raise argparse.ArgumentTypeError("use a short unique label")
    return name


def handoff(app, name):
    # Print only. QA owns the combined, manually started presentation trace.
    folder = ROOT/"Evidence/QA"/("phone-"+name+"-"+app.parent.name)
    require(tuple(map(int,app.parent.name.split(".")))>=(0,1,14),
            "choose 0.1.14 or later for the optional isolated phone profile")
    require(not folder.exists(), "choose a new evidence label")
    driver = ROOT/"Tests/QA/metal.py"
    require("--phone-session" in driver.read_text(),"manual QA phone capture option unavailable")
    args = ["python3","-B",driver,"run","--launchservices","--app",app,
            "--path","manual","--phone-session","--quality","native","--out",folder]
    print("仅打印可选的真机验收命令。未启动游戏、未采集，也不会自动截图或录屏。")
    print("手动执行后才会记录本机上屏、按键及手机姿态。游戏使用独立测试成绩区。")
    print(shlex.join([str(a) for a in args]))


def stage(path, app, hashes, revision):
    work = path/".work/Phone"
    work.mkdir(parents=True)
    link = path/"Assets/Altitude/Phone/Plugins/AltitudePhone.bundle"
    link.parent.mkdir(parents=True)
    link.symlink_to(app/BUNDLE, target_is_directory=True)
    require((link/"Contents/MacOS/AltitudePhone").resolve()==app/NATIVE, "plug-in path changed")
    # Use only the already installed, local Playwright. No automatic installation.
    deps = WORK/"node_modules"
    require((deps/"playwright-core").is_dir() and shutil.which("node"), "local touch test tools missing")
    require(Path("/Applications/Google Chrome.app/Contents/MacOS/Google Chrome").is_file(),"Chrome missing")
    (work/"node_modules").symlink_to(deps,target_is_directory=True)
    tests = path/"Tests/Phone"
    tests.mkdir(parents=True)
    for name in ("FeedTouch.cjs","FeedCheck.swift","PluginHarness.swift","SoakClock.swift","NativeBundleCheck.swift"):
        shutil.copyfile(FIXTURE/name,tests/name)
    # Compile ONLY a test shell, Unity texture storage and the CSV writer.
    # PhoneLink comes from the selected build's Assembly-CSharp, never the tree.
    harness = (FIXTURE/"BridgeCheck.cs").read_text()
    harness = harness[:harness.index("namespace UnityEngine")]+harness[harness.index("\nclass Check"):]
    point = "    static void Run() {"
    require(harness.count(point)==1,"check fixture changed")
    harness = harness.replace(point,point+'''
        Require(typeof(PhoneLink).Assembly.GetName().Name=="Assembly-CSharp","wrong PhoneLink assembly");
        Console.WriteLine("Runtime controller provider "+typeof(PhoneLink).Assembly.GetName().Name);''')
    (path/"BridgeCheck.cs").write_text(harness)
    (path/"PadEvidence.cs").write_bytes(source("Assets/Altitude/Core/PadEvidence.cs",revision))
    (path/"Bridge.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk">
      <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>
      <RestoreSources>$(MSBuildThisFileDirectory)</RestoreSources><UseAppHost>false</UseAppHost></PropertyGroup>
      </Project>""")
    attach(path, app, FIXTURE/"Offline", hashes)
    objects = []
    for name in ("Tools/Phone/Shared/LinkTransport.swift","Tools/Phone/iOS/AltitudePad/MotionSession.swift"):
        file=path/Path(name).name
        file.write_bytes(source(name,revision))
        objects.append(file)
    gate=path/"InputGate.swift"
    gate.write_bytes(source("Tools/Phone/Mac/InputGate.swift",revision))
    (tests/"Replay.swift").write_bytes(source("Tests/Phone/Replay.swift",revision))
    for file in [*objects,gate,path/"BridgeCheck.cs",path/"PadEvidence.cs",*sorted(tests.glob("*"))]:
        print("Test input",file.name,hashlib.sha256(file.read_bytes()).hexdigest())
    sys.stdout.flush()
    swift=["swiftc","-swift-version","5","-O","-whole-module-optimization",*objects]
    subprocess.run([*swift,tests/"FeedCheck.swift","-o",work/"feed-check"],cwd=path,check=True)
    subprocess.run([*swift,tests/"PluginHarness.swift",tests/"SoakClock.swift",
                    tests/"NativeBundleCheck.swift","-o",work/"native"],cwd=path,check=True)
    subprocess.run(["swiftc","-swift-version","5","-O","-whole-module-optimization",
                    gate,tests/"Replay.swift","-o",work/"replay"],cwd=path,check=True)
    sdk,env=dotnet(WORK)
    subprocess.run([sdk,"build","-c","Release","-v","quiet"],cwd=path,env=env,check=True)
    binary=path/"bin/Release/net10.0"
    require(hashlib.sha256((binary/"Assembly-CSharp.dll").read_bytes()).hexdigest()==hashes[MANAGED],
            "managed assembly changed during test build")
    print("PASS prepared real managed PhoneLink and native plug-in plus synthetic test drivers. No listener yet.",flush=True)
    return work/"native", [sdk,binary/"Bridge.dll"],env


def simulate(path, app, output, native, bridge, env, args):
    output.mkdir()
    (path/"Evidence").mkdir()
    (path/"Evidence/Phone").symlink_to(output, target_is_directory=True)
    env["SERIES"]="app"
    print("SIM same-host only. Swift gravity, then headless Chromium gestures, then injected faults.",flush=True)
    # Preserve each first failure. Never include browser error output: it can
    # contain the invitation. BridgeCheck sends pairing pixels only by pipe.
    errors=[]
    captures=[]
    for mode,cmd in [("motion",[*bridge, *(["--stream"] if args.stream else [])]),
                     ("early",[*bridge,"--early-pedal"]),
                     ("touch",[*bridge,"--touch"]),
                     ("native",[native,"--multi","--soak" if args.soak else "--pairings"])]:
        log=output/(mode+".log")
        with log.open("x") as file:
            run_env=env.copy()
            if mode=="early":
                run_env.pop("SERIES")
            code=subprocess.run(cmd,cwd=path,env=run_env,stdout=file,stderr=subprocess.DEVNULL).returncode
        if code==0 and mode!="early":
            captures.append(output/("app-native-synthetic.csv" if mode=="native" else
                            "app-bridge-"+mode+"-synthetic/phone.csv"))
        elif code!=0:
            errors.append((mode,code))
        print("PASS" if code==0 else "FAIL",mode,"exit",code,log.relative_to(ROOT),flush=True)
    for file in captures:
        check_trace(file)
        with file.open("rb") as data:
            subprocess.run([path/".work/Phone/replay"],stdin=data,cwd=path,check=True)
    if args.soak and (output/"app-native-synthetic.csv") in captures:
        subprocess.run([sys.executable,"-B",FIXTURE/"SoakAudit.py",output/"native.log",
                        output/"app-native-synthetic.csv"],cwd=ROOT,check=True)
    require(not errors,"synthetic fixture failures "+str(errors))
    print("PASS same-Mac synthetic client tests for",app.relative_to(ROOT),". No device, game or display verdict.")


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--app",type=Path,required=True,help="Builds/x.y.z/ALTITUDE.app")
    p.add_argument("--revision",help="fixed matching source commit for Swift and CSV writer")
    mode=p.add_mutually_exclusive_group()
    mode.add_argument("--prepare",action="store_true",help="compile package fixture only")
    mode.add_argument("--plan",type=slot,metavar="LABEL",help="print only a manual session command")
    mode.add_argument("--same-host",type=slot,metavar="LABEL",help="opt into synthetic local connections")
    p.add_argument("--stream",action="store_true",help="include 120 s .NET steering run")
    p.add_argument("--soak",action="store_true",help="include 30 min Swift run")
    a=p.parse_args()
    if (a.stream or a.soak) and not a.same_host:
        p.error("--stream and --soak require --same-host LABEL")
    app=a.app.resolve()
    hashes=verify(app,a.revision)
    check(app/BUNDLE,source("Tools/Phone/Web/Controller.html",a.revision),
          source("Assets/Altitude/Phone/PhoneLink.cs",a.revision).decode(),
          source("Tools/Phone/Mac/NativeBridge.swift",a.revision).decode())
    if a.plan:
        handoff(app,a.plan)
    if a.same_host or a.prepare:
        output=PROOF/((a.same_host or "prepare")+"-mac-"+app.parent.name)
        require(not a.same_host or not output.exists(),"choose a new evidence label")
        WORK.mkdir(parents=True,exist_ok=True)
        with tempfile.TemporaryDirectory(dir=WORK) as name:
            path=Path(name)
            native,bridge,env=stage(path,app,hashes,a.revision)
            if a.same_host:
                simulate(path,app,output,native,bridge,env,a)
        require(verify(app,a.revision)==hashes,"package changed during run")


if __name__=="__main__":
    try:
        main()
    except (OSError,ValueError,subprocess.CalledProcessError) as error:
        print("FAIL",str(error) if isinstance(error,ValueError) else type(error).__name__)
        raise SystemExit(2)
