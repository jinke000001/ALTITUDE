"""QA fixture restricted to a fresh unlinked isolated copy. Never launches a player."""
from pathlib import Path
import sys
import argparse
import shutil
import subprocess
import hashlib
import plistlib
import re
import json
import shlex

src=Path(__file__).resolve().parent
root=src.parents[2]
assert Path.cwd()==root
assert src==root/"Tests/Phone/Player"
if not __debug__:raise SystemExit("Do not disable source and safety checks")
sys.path.insert(0,str(root/"Tests/Phone/Offline"))
from package_hook import verify,source as read,require,MANAGED,NATIVE

parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument("--revision",required=True)
parser.add_argument("--app",required=True,type=Path)
parser.add_argument("--mask",type=int,choices=range(1,32),default=1)
parser.add_argument("--manual-focus",action="store_true")
parser.add_argument("--build",help="unique tag suffix; without this option only verify the pinned files")
parser.add_argument("--manifest",help="full local app.sha256 digest, mandatory to build")
parser.add_argument("--managed",help="full Assembly-CSharp.dll digest, mandatory to build")
cfg=parser.parse_args()
assert re.fullmatch("[0-9a-f]{7,40}",cfg.revision)
revision=subprocess.check_output(["git","rev-parse","--verify",cfg.revision+"^{commit}"],text=True).strip()
assert revision.startswith(cfg.revision)
build=cfg.app.absolute()
assert build.resolve(strict=True)==build
version=build.parent.name
assert re.fullmatch(r"0\.1\.[0-9]{2,3}",version) and int(version.split(".")[-1])>=34
assert build==root/"Builds"/version/"ALTITUDE.app"
tag="player-"+(cfg.build or "plan")
assert re.fullmatch("player-[0-9a-zA-Z-]{1,30}",tag)
stage=root/".work/Phone"/tag
dest=stage/"ALTITUDE.app"
proof=root/"Evidence/Phone"/(tag+"-synthetic")
assert stage.resolve()==stage and proof.resolve()==proof and not stage.exists() and not proof.exists()

def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

def inventory(app):
    out={}
    for f in app.rglob("*"):
        assert not f.is_symlink()
        if f.is_file():out[str(f.relative_to(app))]=sha(f)
    return out

def signature(app):
    subprocess.run(["codesign","--verify","--strict","--deep",app],check=True)
    result=subprocess.check_output(["codesign","-dv","--verbose=4",app],stderr=subprocess.STDOUT,text=True)
    selected=[line for line in result.splitlines() if line.startswith(("Identifier=","Signature=","CDHash=","TeamIdentifier="))]
    assert "Signature=adhoc" in selected
    print("PASS strict",str(app.relative_to(root))," ".join(selected),flush=True)

manifest=sha(root/"Evidence"/version/"app.sha256")
expected=verify(build,revision)
plugins={
    "b7f1e252bbd97eca987ff69aca2efa0032af3570bcae51802c9132cd095a1278":
       ["05-length","06-pending","07-wing","08-routes","09-confirmed","10-metrics","11-first-use","11c-camera"],
}
assert "phone.SetState(Phase,sport,Full)" in read("Assets/Altitude/Core/AltitudeGame.cs",revision).decode().replace(" ","")
assert expected[NATIVE] in plugins
assert read("Assets/Altitude/Phone/Plugins/AltitudePhone.bundle/Contents/MacOS/AltitudePhone",revision)==(build/NATIVE).read_bytes()
production={}
for patch in plugins[expected[NATIVE]]:
    for row in (root/"Tests/Phone/Mode"/(patch+".sha256")).read_text().splitlines()[1:]:
        before,after,name=row.split()
        if name.startswith("Tests/"):continue
        if name in production:assert production[name]==before
        production[name]=after
for name,digest in production.items():
    assert hashlib.sha256(read(name,revision)).hexdigest()==digest,name
assert "phone.RouteMask=RouteMask" in read("Assets/Altitude/Core/AltitudeGame.cs",revision).decode()
print("Pinned",version,revision,"manifest",manifest,"managed",expected[MANAGED],flush=True)
if cfg.build:
    assert cfg.manifest==manifest and cfg.managed==expected[MANAGED]
signature(build)
assert inventory(build)==expected
print("PASS source manifest",len(expected),flush=True)
for line in (src/"sources.sha256").read_text().splitlines():
    digest,relative=line.split("  ")
    assert sha(src/relative)==digest
print("PASS fixed QA helper sources. No live game sources used.",flush=True)
if not cfg.build:
    print("Checked source only, no new QA app or Player process.")
    raise SystemExit(0)
stage.mkdir()
gate=stage/"InputGate.swift"
gate.write_bytes(read("Tools/Phone/Mac/InputGate.swift",revision))
body=read("Tools/Phone/Mac/NativeBridge.swift",revision).decode()
assert body.count("        let next = PhoneServer(")==1
body=body.replace('        let next = PhoneServer(','''        guard QAHost.permitted(motion,screen) else {host=nil;trace=nil;return}
        let next = QAHost(''').replace('host: PhoneServer?', 'host: QAHost?').replace('next.start(on: LocalAddress.choose())','next.start()')
# Record in-process consumption before the menu reacts, and slow the scripted
# controller while terrain loading stalls the main thread. No new ABI symbols.
old="    receiver.sync { Int32(host?.gate.take(PadClock.now) ?? 0) }"
assert body.count(old)==1
body=body.replace(old,"""    receiver.sync {
        guard let host else {return 0}
        let now=PadClock.now
        let code=host.gate.take(now)
        if code != 0 {host.consumed(code,at:now)}
        return Int32(code)
    }""")
assert body.count("        let gate = host.gate")==1
body=body.replace("        let gate = host.gate","        host.polled(PadClock.now)\n        let gate = host.gate")
a=body.index('    receiver.sync {',body.index('public func az_qr'))
b=body.index('\n}',a)
body=body[:a]+"    return 0"+body[b:]
assert "LocalAddress" not in body and "PhoneServer" not in body and "host?.qr" not in body
bridge=stage/"NativeBridge.swift"
bridge.write_text(body)
output=stage/"PadQA"
subprocess.run(["swiftc","-swift-version","5","-parse-as-library","-target","arm64-apple-macos13.0","-O","-whole-module-optimization",
                "-module-name","AltitudeLocalPadQA",bridge,gate,src/"QAHost.swift","-Xlinker","-bundle","-o",output],check=True)
deps=subprocess.check_output(["otool","-L",output],text=True)
assert all(k not in deps for k in ["Network.framework","AVFoundation","AppKit","ScreenCaptureKit","CoreMotion","Security.framework"])
symbols=subprocess.check_output(["nm","-gU",output],text=True)
exports=set(re.findall(r'\b_az_[a-z]+\b',symbols))
assert exports==set("_az_"+k for k in "open close state poll take qr capture samples".split())
print("PASS no Network.framework, camera, window or input injection frameworks. Standard eight entry points only.",flush=True)
shutil.copytree(build,dest)
assert inventory(dest)==expected
assert all(not (dest/f).samefile(build/f) for f in expected)
signature(dest)
print("PASS isolated copy pre-signature",flush=True)
plugin=dest/"Contents/PlugIns/AltitudePhone.bundle"
shutil.copyfile(output,dest/NATIVE)
plist=dest/"Contents/Info.plist"
info=plistlib.loads(plist.read_bytes())
info["CFBundleIdentifier"]="local.zheyun.altitude.padqa"
info["CFBundleDisplayName"]="ALTITUDE · QA"
plist.write_bytes(plistlib.dumps(info))
for app in (plugin,dest):
    assert app.resolve().is_relative_to(stage)
    subprocess.run(["codesign","--force","--sign","-","--timestamp=none",app],check=True)
    signature(app)
after=inventory(dest)
changed={f for f in set(after)|set(expected) if expected.get(f)!=after.get(f)}
allowed={NATIVE,"Contents/MacOS/ALTITUDE","Contents/Info.plist","Contents/_CodeSignature/CodeResources",
         "Contents/PlugIns/AltitudePhone.bundle/Contents/_CodeSignature/CodeResources"}
print("Changed in QA copy only",sorted(changed),flush=True)
assert changed<=allowed and after[MANAGED]==expected[MANAGED] and after[NATIVE]!=expected[NATIVE]
assert inventory(build)==expected
signature(build)
(stage/"pinned.json").write_text(json.dumps(dict(source=expected,qa=after,version=version,revision=revision,manifest=manifest,routeMask=cfg.mask,manualFocus=cfg.manual_focus),indent=2))
proof.mkdir()
args=["open","-n",str(dest.relative_to(root)),"--args","-altGuest","1","-altRecord","1","-altPadQA","1","-altTell","1","-altPadRouteMask",str(cfg.mask),
      "-altOut",str(proof),"-altQuality","native","-logFile",str(proof/"player.log")]
print("PASS source remained unchanged. No Player launch, no external symbols or signals, helper requires a manual M from the main menu.")
if cfg.manual_focus:args.append("-altPadManualFocus")
print("MANUAL",shlex.join(args))
print("M in foreground. On unexpected focus loss, return to this game and press Return to resume.")
if cfg.manual_focus:print("Manual focus test selected. Change focus after the first countdown, then return and press Return.")
