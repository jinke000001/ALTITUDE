#!/usr/bin/python3
"""Build an isolated identity from one revision, with untouched game code and no shared prefs."""
import hashlib, json, plistlib, re, subprocess, sys, uuid
from pathlib import Path
HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[2]
sys.path.insert(0,str(ROOT/"Tests/Phone/Offline"))
from package_hook import verify,require,MANAGED,NATIVE

def sha(file):
    require(file.is_file() and file.resolve()==file,"unexpected file "+str(file))
    return hashlib.sha256(file.read_bytes()).hexdigest()
def files(base):
    return {str(f.relative_to(base)):sha(f) for f in base.rglob("*") if f.is_file()}
def paths(label):
    require(re.fullmatch("[a-z][a-z0-9]{2,22}",label),"fresh label required")
    return ROOT/".work"/"Personal"/label,ROOT/"Evidence"/"Personal"/label
def run(label,rev):
    require(re.fullmatch("[a-f0-9]{7,40}",rev),"pin an immutable revision")
    def git(*argv):
        return subprocess.check_output(["git",*argv],cwd=ROOT)
    revision=git("rev-parse","--verify",rev+"^{commit}").decode().strip()
    settings="ProjectSettings/ProjectSettings.asset"
    yaml=git("show",revision+":"+settings).decode()
    v=re.search(r"^  bundleVersion: (\d+\.\d+\.\d+)$",yaml,re.M)[1]
    src=ROOT/"Builds"/v/"ALTITUDE.app"
    prior=verify(src,revision)
    work,proof=paths(label)
    for d in (work,proof):
        require(d.resolve()==d and not d.exists(),"do not reuse directory")
    project=work/"Profile"
    for d in (project,proof):d.mkdir(parents=True)
    # Unpack only tracked project inputs. No Library, user settings or run logs.
    dirs=["ProjectSettings","Assets","Packages"]
    entries=git("ls-tree","-r","--name-only","-z",revision,"--",*dirs).decode().split("\0")[:-1]
    require(entries and all(re.fullmatch(r"100(644|755)",s.split()[0]) for s in git("ls-tree","-r",revision,"--",*dirs).decode().splitlines()),"unexpected file mode")
    subprocess.run(["tar","-xf","-","-C",project],input=git("archive",revision,"--",*dirs),check=True)
    require(sorted(entries)==sorted(files(project)),"incomplete snapshot")
    key=uuid.uuid4().hex
    name="RidgeQA"+key[:10]
    bundle="local.zheyun.ridgeqa.p"+key[:10]
    spec={"version":v,"revision":revision,"product":name,"bundle":bundle,"company":"ZheyunQA","guid":key,"source":prior}
    (proof/"identity.json").write_text(json.dumps(spec,indent=2))
    # Do not use the default company, product, GUID, or bundle even for the probe.
    new=re.sub(r"^  productGUID: [0-9a-f]{32}$","  productGUID: "+key,yaml,flags=re.M)
    for orig,other in [("companyName: Zheyun","companyName: ZheyunQA"),("productName: ALTITUDE","productName: "+name),("Standalone: local.zheyun.altitude","Standalone: "+bundle)]:
        require(yaml.count(orig)==1 and other not in yaml,"settings changed")
        new=new.replace(orig+"\n",other+"\n")
    require(key in new and sum(a!=b for a,b in zip(yaml.splitlines(),new.splitlines()))==4,"identity mismatch")
    (project/settings).write_text(new)
    (project/".work").mkdir()
    (project/".work"/"build-id").write_text(v+"\n")
    before=files(project/"Assets")
    sdk=re.search(r"m_EditorVersion: (\S+)",(project/"ProjectSettings/ProjectVersion.txt").read_text())[1]
    editor=Path("/Applications/Unity/Hub/Editor")/sdk/"Unity.app/Contents/MacOS/Unity"
    print("Preparing test-only",v,revision,bundle,flush=True)
    with (proof/"stdout.log").open("xb") as stream:
        subprocess.run([editor,"-batchmode","-projectPath",project,"-logFile",proof/"build.log","-executeMethod","Altitude.Editor.SummitBuild.Mac","-quit"],stdout=stream,stderr=subprocess.STDOUT,cwd=project,timeout=600,check=True)
    require(before==files(project/"Assets"),"Unity reimport changed inputs")
    dest=project/"Builds"/v/"ALTITUDE.app"
    info=plistlib.loads((dest/"Contents/Info.plist").read_bytes())
    require(info["CFBundleIdentifier"]==bundle and info["CFBundleExecutable"]==name,"identity not used")
    ids=(dest/"Contents/Resources/Data/app.info").read_text().splitlines()
    require(ids==[spec["company"],name],"company or product drift")
    subprocess.run(["codesign","--verify","--deep","--strict",dest],check=True)
    inventory=files(dest)
    require(inventory[NATIVE]==prior[NATIVE] and files(src)==prior,"controller or retail app changed")
    print("Identical managed assembly",inventory[MANAGED]==prior[MANAGED],inventory[MANAGED])
    print("Controller confirmed, no source app changes. No Player launched.")
    (proof/"qa.json").write_text(json.dumps(inventory,indent=2))
if __name__=="__main__":run(*sys.argv[1:])
