#!/usr/bin/python3
"""Use an independent bundle and profile, stock managed assembly and a local keyboard."""
import json,os,plistlib,re,shutil,subprocess,sys
from pathlib import Path
from Stage import ROOT,HERE,MANAGED,NATIVE,verify,sha,files,paths,require
STEPS="identity bronze gold defend free summit home".split()
def run(label):
    work,proof=paths(label)
    project=work/"Profile"
    spec=json.loads((proof/"identity.json").read_text())
    ver=spec["version"];stock=spec["source"];original=json.loads((proof/"qa.json").read_text())
    src=ROOT/"Builds"/ver/"ALTITUDE.app"
    app=project/"Builds"/ver/"ALTITUDE.app"
    box=work/"Isolated"
    dest=box/"ALTITUDE.app"
    for d in (src,app,proof):require(d.is_dir() and d.resolve()==d,"unexpected path")
    require(not box.exists() and box.resolve()==box,"fresh test directory required")
    require(verify(src,spec["revision"])==stock==files(src) and files(app)==original,"build drift")
    name=spec["product"];uid=spec["bundle"];org=spec["company"]
    require(org=="ZheyunQA" and name=="RidgeQA"+spec["guid"][:10] and re.fullmatch("RidgeQA[0-9a-f]{10}",name) and uid=="local.zheyun.ridgeqa.p"+name[7:],"unexpected identity")
    require((app/"Contents/Resources/Data/app.info").read_text().splitlines()==[org,name],"company mismatch")
    plist=plistlib.loads((app/"Contents/Info.plist").read_bytes())
    require(plist["CFBundleIdentifier"]==uid and plist["CFBundleExecutable"]==name,"unexpected bundle")
    def execute(*args,**kw):subprocess.run(args,cwd=box,timeout=60,check=True,**kw)
    box.mkdir()
    execute("codesign","--verify","--strict","--deep",app)
    shutil.copytree(app,dest)
    require(files(dest)==original,"copy mismatch")
    data=dest/"Contents/Resources/Data"
    game=dest/MANAGED
    # The clean build's debug records refer to the temporary project.
    # Use the shipped Assembly-CSharp verbatim after checking its dependency set.
    lib="Contents/Resources/Data/Managed/"
    require({n:v for n,v in original.items() if n.startswith(lib) and n!=MANAGED}==
            {n:v for n,v in stock.items() if n.startswith(lib) and n!=MANAGED},"different managed environment")
    shutil.copyfile(src/MANAGED,game)
    helper=game.with_name("ProfileTest.dll")
    cs=box/"Record.cs"
    code=(HERE/"Record.cs.in").read_text()
    for key,value in {"PROOF_DIR":str(proof),"BINARY_PATH":str(helper),"BUNDLE_ID":uid,"QA_PRODUCT":name,"QA_COMPANY":org}.items():
        require(code.count(key)==1 and '"' not in value,"template fields")
        code=code.replace(key,value)
    cs.write_text(code)
    version=re.search(r"m_EditorVersion: (\S+)",(project/"ProjectSettings/ProjectVersion.txt").read_text())[1]
    sdk=Path("/Applications/Unity/Hub/Editor")/version/"Unity.app/Contents/Resources/Scripting/DotNetSdk"
    csc=next(sdk.glob("sdk/*/Roslyn/bincore/csc.dll"))
    refs=["mscorlib","System","System.Core","netstandard","UnityEngine.CoreModule","UnityEngine.ManagedKernelModule","UnityEngine.ScriptingModule","Unity.InputSystem","Unity.Scripting","Assembly-CSharp"]
    env=dict(PATH="/usr/bin:/bin",HOME=str(box),DOTNET_CLI_HOME=str(box),DOTNET_NOLOGO="1",DOTNET_SKIP_FIRST_TIME_EXPERIENCE="1",DOTNET_CLI_TELEMETRY_OPTOUT="1")
    execute(sdk/"dotnet",csc,"-nologo","-noconfig","-nostdlib+","-target:library","-langversion:9",
        *["-r:"+str(game.parent/(r+".dll")) for r in refs],"-out:"+str(helper),cs,env=env)
    assemblies=data/"ScriptingAssemblies.json";start=data/"RuntimeInitializeOnLoads.json"
    active=json.loads(assemblies.read_text())
    require(len(active["names"])==len(active["types"]) and helper.name not in active["names"],"registration")
    active["types"].append(active["types"][active["names"].index(game.name)])
    active["names"].append(helper.name)
    assemblies.write_text(json.dumps(active,separators=(",",":")))
    launch=json.loads(start.read_text())
    launch["root"].append(dict(assemblyName=helper.stem,nameSpace="ProfileQA",className="Record",methodName="Ready",loadTypes=0,isUnityClass=False))
    start.write_text(json.dumps(launch,separators=(",",":")))
    exe=dest/"Contents/MacOS"/name
    execute("codesign","--force","--sign","-","--timestamp=none",dest)
    execute("codesign","--verify","--strict","--deep",dest)
    require("Identifier="+uid+"\n" in subprocess.check_output(["codesign","-dv",dest],stderr=subprocess.STDOUT,text=True),"signature")
    approved=files(dest)
    changed={n for n in set(approved)|set(original) if approved.get(n)!=original.get(n)}
    require(changed<={str(f.relative_to(dest)) for f in [game,helper,assemblies,start,exe,dest/"Contents/_CodeSignature/CodeResources"]},"other files changed")
    require(stock[MANAGED]==approved[MANAGED] and approved[NATIVE]==stock[NATIVE],"must use original managed and native code")
    manifest={"protected":approved,"template":sha(HERE/"Record.cs.in"),"helper":sha(cs),"runner":sha(Path(__file__).resolve()),"changes":sorted(changed)}
    (proof/"pinned.json").write_text(json.dumps(manifest,indent=2))
    print("Protected QA",uid,"using stock",stock[MANAGED],flush=True)
    def integrity():
        require(files(dest)==approved and files(src)==stock and files(app)==original,"unexpected app change")
    for step in STEPS:
        out=proof/step
        out.mkdir()
        args=[exe,"-batchmode","-qaStep",step,"-altGuest","1" if step=="identity" else "0","-altOut",out,"-altRecord","1","-altTell","0","-altSilent","1","-altPace","software","-altQuality","native","-logFile",out/"player.log"]
        integrity()
        try:
            with (out/"stdio.log").open("xb") as destlog:
                code=subprocess.run(args,stdout=destlog,stderr=subprocess.STDOUT,cwd=box,timeout=180).returncode
        finally:
            if (out/"frames.csv").is_file():(out/"frames.csv").rename(out/"test-ticks.csv")
            integrity()
        log=(out/"player.log").read_text(errors="replace")
        require(code==0 and log.count("ALT check complete "+uid+" "+step)==1 and "Exception:" not in log and "Error:" not in log,"failed "+step)
        report=(out/"scores.tsv").read_text().splitlines()[1:]
        require(report[0].startswith("menu\t"+uid+"\t") and report[-1].startswith("done\t"+uid+"\t"),"identity not confirmed")
        events=(out/"events.tsv").read_text().splitlines()
        require(not any("\tcontroller\tconnected=True" in line or "\tselectionFailed\t" in line for line in events),"unexpected action")
        print(step," / ".join(" ".join(x.split("\t")[4:9]) for x in [report[0],report[-1]]),[e.split("\t")[-1] for e in events if "\tfinish\t" in e],flush=True)
    print("Completed seven exits. Check scores independently. No real input or FPS test.")
if __name__=="__main__":run(sys.argv[1])
