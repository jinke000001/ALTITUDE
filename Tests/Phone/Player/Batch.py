#!/usr/bin/python3
"""Use a throw-away virtual keyboard inside a pinned QA-only copy."""
from pathlib import Path
import hashlib, json, os, re, subprocess, sys

here=Path(__file__).resolve().parent
root=here.parents[2]
sys.path.insert(0,str(root/"Tests/Phone/Offline"))
from package_hook import verify,require,MANAGED,NATIVE

def sha(f):
    require(f.is_file() and f.resolve()==f,"redirected or missing file")
    return hashlib.sha256(f.read_bytes()).hexdigest()

def contents(app):
    return {str(f.relative_to(app)):sha(f) for f in app.rglob("*") if f.is_file()}

def execute(*cmd,**kw):
    return subprocess.run(cmd,check=True,timeout=60,**kw)

def sign_check(app):
    execute("codesign","--verify","--strict","--deep",app)
    sig=subprocess.check_output(["codesign","-dv","--verbose=4",app],stderr=subprocess.STDOUT,text=True)
    require("Identifier=local.zheyun.altitude.padqa\n" in sig and "Signature=adhoc\n" in sig,"unexpected identifier")

def run(suffix,keys=False):
    require(re.fullmatch("[a-zA-Z0-9-]{1,30}",suffix) is not None,"invalid suffix")
    tag="player-"+suffix
    box=root/".work/Phone"/tag
    dest=box/"ALTITUDE.app"
    proof=root/"Evidence/Phone"/(tag+"-synthetic")
    for d in (box,dest,proof):
        require(d.resolve()==d and d.is_dir(),"invalid isolated path")
    require(not list(proof.iterdir()),"use a fresh evidence folder")
    meta=box/"pinned.json"
    sha(meta)
    manifest=json.loads(meta.read_text())
    require("batch" not in manifest and not manifest["manualFocus"] and manifest["routeMask"]==31,"requires clean five-sport fixture")
    src=root/"Builds"/manifest["version"]/"ALTITUDE.app"
    source=manifest["source"]
    before=manifest["qa"]
    require(verify(src,manifest["revision"])==source==contents(src),"original build changed")
    require(contents(dest)==before and before[MANAGED]==source[MANAGED],"unverified test player")
    require(all(not (src/f).samefile(dest/f) for f in source),"linked file")
    # Embedding signs the same code with a bundle identifier. Verify code and linkage
    # against the unsigned-source build, plus the full file against its post-sign pin.
    require(before[NATIVE]!=source[NATIVE] and before[NATIVE]==sha(dest/NATIVE),"not the in-memory receiver")
    sha(box/"PadQA")
    for opts in (["-s","__TEXT","__text"],["-L"]):
        def dump(f):
            return subprocess.check_output(["otool",*opts,f]).splitlines()[1:]
        original=dump(box/"PadQA")
        require(original and original==dump(dest/NATIVE),"different receiver code or dependencies")
    require(all(f not in b" ".join(original) for f in (b"Network.framework",b"AppKit",b"AVFoundation",b"CoreMotion")),"unexpected dependency")
    sign_check(dest)
    for line in (here/"sources.sha256").read_text().splitlines():
        digest,name=line.split("  ")
        require(sha(here/name)==digest,"QA helper changed: "+name)
    # Bind this test component to a single known receiver and a single empty evidence folder.
    data=dest/"Contents/Resources/Data"
    game=data/"Managed/AltitudeBatchTest.dll"
    assembly=data/"ScriptingAssemblies.json"
    init=data/"RuntimeInitializeOnLoads.json"
    require(not game.exists() and not game.is_symlink() and game.resolve()==game,"stale test harness")
    code=box/"StartPad.cs"
    rsp=box/"driver.rsp"
    for f in (code,rsp):
        require(not f.exists() and not f.is_symlink(),"dirty stage")
    template=here/("StartKeys.cs.in" if keys else "StartPad.cs.in")
    code.write_text(template.read_text().replace("PROOF_DIR",str(proof).replace('"','""'))
                                                     .replace("TEST_DATA",str(game).replace('"','""')))
    ver=re.search('m_EditorVersion: ([^\\s]+)',(root/"ProjectSettings/ProjectVersion.txt").read_text())[1]
    sdk=Path("/Applications/Unity/Hub/Editor")/ver/"Unity.app/Contents/Resources/Scripting/DotNetSdk"
    # Use the tested Player's own reference assemblies including the installed Input System.
    references=["mscorlib","System","System.Core","netstandard","UnityEngine.CoreModule","UnityEngine.ManagedKernelModule","UnityEngine.ScriptingModule","Unity.InputSystem","Unity.Scripting"]
    if keys:references.append('Assembly-CSharp')
    rsp.write_text("\n".join('-r:"'+str(game.parent/(r+'.dll'))+'"' for r in references))
    env=dict(PATH="/usr/bin:/bin",HOME=str(box),DOTNET_CLI_HOME=str(box),DOTNET_NOLOGO="1",
             DOTNET_SKIP_FIRST_TIME_EXPERIENCE="1",DOTNET_CLI_TELEMETRY_OPTOUT="1")
    exe=next(sdk.glob("sdk/*/Roslyn/bincore/csc.dll"))
    execute(sdk/"dotnet",exe,"-nologo","-noconfig","-nostdlib+","-target:library","-langversion:9",
            "@"+str(rsp),"-out:"+str(game),code,cwd=box,env=env)
    files=json.loads(assembly.read_text())
    require(len(files["names"])==len(files["types"]) and game.name not in files["names"],"unexpected Unity registry")
    files["names"].append(game.name)
    files["types"].append(files["types"][files["names"].index('Assembly-CSharp.dll')])
    assembly.write_text(json.dumps(files,separators=(",",":")))
    startups=json.loads(init.read_text())
    startups["root"].append(dict(assemblyName=game.stem,nameSpace="AltitudeTests",className="StartPad",
                                 methodName="Ready",loadTypes=0,isUnityClass=False))
    init.write_text(json.dumps(startups,separators=(",",":")))
    execute("codesign","--force","--sign","-","--timestamp=none",dest)
    sign_check(dest)
    after=contents(dest)
    allowed={str(f.relative_to(dest)) for f in (game,assembly,init)} | {"Contents/MacOS/ALTITUDE","Contents/_CodeSignature/CodeResources"}
    changed={n for n in set(before)|set(after) if before.get(n)!=after.get(n)}
    require(changed<=allowed and before[MANAGED]==after[MANAGED] and before[NATIVE]==after[NATIVE],"unexpected file changed")
    (box/"before-batch.json").write_bytes(meta.read_bytes())
    manifest.update(batch=True,qa=after,driver=sha(code),driverTemplate=sha(template))
    meta.write_text(json.dumps(manifest,indent=2))
    channel="Unity virtual keyboard" if keys else "Virtual M key, in-process simulated receiver"
    (proof/"BATCH_ONLY.txt").write_text(channel+". No network, device, display, latency or performance validation.\n")
    print("PASS original managed DLL untouched. Test-only changes:",sorted(changed),flush=True)
    require(contents(src)==source and contents(dest)==after,"post-copy mismatch")
    args=[dest/"Contents/MacOS/ALTITUDE","-batchmode","-altGuest","1","-altPadQA","1","-altRecord","1",
          "-altPadRouteMask","31","-altTell","0","-altPace","software","-altSilent","1","-altOut",proof,
          "-altQuality","native","-logFile",proof/"player.log"]
    try:
        with (proof/"stdio.log").open("xb") as out:
            execute_player=subprocess.run(args,cwd=box,stdout=out,stderr=subprocess.STDOUT,timeout=185)
    finally:
        if (proof/"frames.csv").is_file():
            (proof/"frames.csv").rename(proof/"controller-ticks.csv")
        require(contents(src)==source and contents(dest)==after,"unexpected post-run change")
    require(execute_player.returncode==0,"Player failed, see player.log")
    log=(proof/"player.log").read_text()
    require(log.count("ALT synthetic path ended")==1 and "Exception:" not in log and "Error:" not in log and "Failed to capture" not in log and not list(proof.glob("*.png")),"termination or runtime error")
    execute(sys.executable,"-B",here/("KeysReview.py" if keys else "Review.py"),proof)
    print("PASS isolated test. Screen and iPhone not tested.")

if __name__=="__main__":
    require(len(sys.argv)==2 or len(sys.argv)==3 and sys.argv[2]=="--keys","usage: Batch.py <fresh-isolated-copy-suffix> [--keys]")
    run(sys.argv[1],len(sys.argv)==3)
