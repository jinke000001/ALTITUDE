#!/usr/bin/python3
"""Same Mac only. Guest Unity Player, temporary local listener and in-memory pairing.
Keep the shipping game assembly, native plug-in, client session and transport intact.
The host creates its normal expiring offer. No invitation in files, stdout or argv.
"""
import argparse,hashlib,json,os,plistlib,re,shutil,subprocess,sys
from pathlib import Path
HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[2]
sys.path.insert(0,str(HERE.parent/"Offline"))
from package_hook import verify,require,MANAGED,NATIVE

def sha(path):
    require(path.resolve()==path and path.is_file(),"unverified link")
    return hashlib.sha256(path.read_bytes()).hexdigest()
def inventory(path):
    return {str(f.relative_to(path)):sha(f) for f in path.rglob("*") if f.is_file()}
def stage(name):
    require(re.fullmatch("[a-z][a-z0-9-]{2,21}",name),"new label required")
    return ROOT/".work/Phone"/name,ROOT/"Evidence/Phone"/name
def gid(commit):
    require(re.fullmatch("[0-9a-f]{7,40}",commit),"use a fixed commit")
    return subprocess.check_output(["git","rev-parse","--verify",commit+"^{commit}"],cwd=ROOT,text=True).strip()
def source(rev,file):
    return subprocess.check_output(["git","show",rev+":"+file],cwd=ROOT)
def make_client(box,rev):
    control="Tools/Phone/iOS/AltitudePad/MotionSession.swift"
    wire="Tools/Phone/Shared/LinkTransport.swift"
    for file in [control,wire]:
        (box/Path(file).name).write_bytes(source(rev,file))
    key="Tests/Phone/FeedCheck.swift"
    text=source(rev,key).decode()
    # Reuse the QR decoder and sensor timer only. The only peer commands
    # accepted in the guest test are steering, buttons and native input mode.
    a=text.index("    static func apply");b=text.index("    static func main",a)
    text=text[:a]+text[b:]
    a=text.index('        if CommandLine.arguments.contains("--read-touch")')
    b=text.index("        guard let invite=",a)
    text=text[:a]+text[b:]
    text=text.replace('async{apply(command)}','async{drive(command)}').replace('async{apply("end")}','async{pad.stop();timer.cancel();exit(0)}')
    text=text.replace('guard sendSample else','sensorStep()\n        guard sendSample else')
    require("drive(command)" in text and "sensorStep()" in text and "read-touch" not in text,"unexpected test input")
    (box/"Companion.swift").write_text(text+"\n"+(HERE/"Hand.swift").read_text())
    subprocess.run(["/usr/bin/swiftc","-swift-version","5","-O","-whole-module-optimization","-o","Companion","LinkTransport.swift","MotionSession.swift","Companion.swift"],cwd=box,timeout=90,check=True)
    return {file:sha(box/Path(file).name) for file in [control,wire,"Companion.swift","Companion"]}

def attach(box,proof,dest,rev,send,two,base):
    data=dest/"Contents/Resources/Data"
    helper=data/"Managed/RaceQA.dll"
    code=box/"Pair.cs"
    tmpl=(HERE/"Pair.cs.in").read_text()
    for k,v in [("PROOF_DIR",str(proof)),("TEST_PATH",str(helper)),("PIPE_NO",str(send)),("ALLOW_SECOND","true" if two else "false")]:
        require(tmpl.count(k)==1 and '"' not in v,"template mismatch")
        tmpl=tmpl.replace(k,v)
    require(not helper.exists() and send>2,"helper or pipe")
    code.write_text(tmpl)
    version=re.search(r"m_EditorVersion: (\S+)",source(rev,"ProjectSettings/ProjectVersion.txt").decode())[1]
    sdk=Path("/Applications/Unity/Hub/Editor")/version/"Unity.app/Contents/Resources/Scripting/DotNetSdk"
    csc=next(sdk.glob("sdk/*/Roslyn/bincore/csc.dll"))
    refs=["mscorlib","System","System.Core","netstandard","UnityEngine.CoreModule","UnityEngine.ManagedKernelModule","UnityEngine.ScriptingModule","Unity.InputSystem","Unity.Scripting","Assembly-CSharp"]
    env=dict(PATH="/usr/bin:/bin",HOME=str(box),DOTNET_CLI_HOME=str(box),DOTNET_NOLOGO="1",DOTNET_SKIP_FIRST_TIME_EXPERIENCE="1",DOTNET_CLI_TELEMETRY_OPTOUT="1")
    subprocess.run([sdk/"dotnet",csc,"-nologo","-noconfig","-nostdlib+","-target:library","-langversion:9",
        *["-r:"+str(helper.parent/(r+".dll")) for r in refs],"-out:"+str(helper),code],cwd=box,env=env,timeout=60,check=True)
    assembly=data/"ScriptingAssemblies.json";init=data/"RuntimeInitializeOnLoads.json"
    plist=dest/"Contents/Info.plist"
    info=plistlib.loads(plist.read_bytes())
    info["CFBundleIdentifier"]="local.zheyun.altitude.raceqa"
    plist.write_bytes(plistlib.dumps(info))
    names=json.loads(assembly.read_text())
    require(len(names["names"])==len(names["types"]) and helper.name not in names["names"],"fresh assembly expected")
    names["types"].append(names["types"][names["names"].index("Assembly-CSharp.dll")])
    names["names"].append(helper.name)
    assembly.write_text(json.dumps(names,separators=(",",":")))
    boot=json.loads(init.read_text())
    boot["root"].append(dict(assemblyName=helper.stem,nameSpace="RaceLab",className="Pair",methodName="Ready",loadTypes=0,isUnityClass=False))
    init.write_text(json.dumps(boot,separators=(",",":")))
    subprocess.run(["codesign","--force","--sign","-","--timestamp=none",dest],check=True)
    subprocess.run(["codesign","--verify","--deep","--strict",dest],check=True)
    current=inventory(dest)
    changed={n for n in set(base)|set(current) if current.get(n)!=base.get(n)}
    allowed={str(f.relative_to(dest)) for f in [assembly,init,plist,helper]}|{"Contents/MacOS/ALTITUDE","Contents/_CodeSignature/CodeResources"}
    require(changed<=allowed and current[MANAGED]==base[MANAGED] and current[NATIVE]==base[NATIVE],"unexpected change")
    return current

def exercise(cfg):
    rev=gid(cfg.revision)
    version=re.search(r"^  bundleVersion: (\d+\.\d+\.\d+)$",source(rev,"ProjectSettings/ProjectSettings.asset").decode(),re.M)[1]
    src=ROOT/"Builds"/version/"ALTITUDE.app"
    box,proof=stage(cfg.label)
    for path in (box,proof):
        require(path.resolve()==path and not path.exists(),"use new case")
    base=verify(src,rev)
    require(base==inventory(src),"source drift")
    subprocess.run(["codesign","--verify","--deep","--strict",src],check=True)
    for p in (box,proof):p.mkdir(mode=0o700,parents=True)
    dest=box/"ALTITUDE.app"
    shutil.copytree(src,dest)
    require(inventory(dest)==base,"copy")
    client=make_client(box,rev)
    receive,send=os.pipe()
    after=attach(box,proof,dest,rev,send,cfg.both,base)
    native=box/"Companion"
    pins={"revision":rev,"version":version,"both":cfg.both,"source":base,"guest":after,"client":client,
        "tests":{n:sha(HERE/n) for n in ["Race.py","Hand.swift","Pair.cs.in"]},"driver":sha(box/"Pair.cs")}
    (box/"pinned.json").write_text(json.dumps(pins,indent=2))
    print("Pinned game, native and controller sources.",version,rev,cfg.both,flush=True)
    if not cfg.same_host:
        os.close(receive);os.close(send)
        print("Prepared only. No app, listener or peer launched.");return
    out=proof/"BATCH_ONLY.txt"
    out.write_text("Test-only Unity input with simulated Core Motion and presses. One local guest pair, no user data or actual device, camera, screen, latency or FPS result.\n")
    args=[dest/"Contents/MacOS/ALTITUDE","-batchmode","-altGuest","1","-altRecord","1","-altPairQA","1","-altOut",proof,"-altSilent","1","-altTell","0","-altPace","software","-altQuality","native","-logFile",proof/"player.log"]
    require(inventory(src)==base and inventory(dest)==after and sha(native)==client["Companion"],"preflight")
    with open(os.devnull,"wb") as silent:
        peer=subprocess.Popen([native],cwd=box,stdin=receive,stdout=silent,stderr=silent,close_fds=True)
        os.close(receive)
        try:
            player=subprocess.Popen(args,cwd=box,stdout=silent,stderr=silent,pass_fds=(send,))
            os.close(send)
            try:rc=player.wait(timeout=290 if cfg.both else 172)
            except subprocess.TimeoutExpired:
                player.terminate()
                try:player.wait(timeout=10)
                except subprocess.TimeoutExpired:player.kill();player.wait()
                raise
        finally:
            try:prc=peer.wait(timeout=8)
            except subprocess.TimeoutExpired:
                peer.terminate();prc=peer.wait(timeout=6)
            if (proof/"frames.csv").exists():(proof/"frames.csv").rename(proof/"test-ticks.csv")
            require(inventory(src)==base and inventory(dest)==after,"post-run change")
    print("Exit codes Player",rc,"peer",prc,flush=True)
    require(rc==prc==0,"test processes failed")
    text=(proof/"player.log").read_text(errors="replace")
    require(text.count("ALT paired race finished")==1 and "Exception:" not in text and "Error:" not in text and not list(proof.glob("*.png")),"unclean exit")
    print("Clean local exit. Check input trace and race results separately.")
if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("label");p.add_argument("revision")
    p.add_argument("--same-host",action="store_true",help="launch guest build with a short-lived local listener and synthetic peer")
    p.add_argument("--both",action="store_true",help="test motion, rematch on touch in same connection")
    exercise(p.parse_args())
