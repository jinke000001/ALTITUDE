#!/usr/bin/env python3
"""All generated bike source, binaries and logs remain in Challenge only."""
from pathlib import Path
import hashlib,sys,os,json,re,subprocess,shutil,difflib
sys.dont_write_bytecode=True
here=Path(__file__).resolve().parent
root=here.parents[2];src=root/'Assets/Altitude'
tag=sys.argv[1]
if not re.fullmatch('[A-Za-z0-9_-]+',tag):raise ValueError("tag")
work=root/'.work/Challenge/Climb'/tag
out=root/'Evidence/Challenge/Climb'/tag
for f in (work,out):f.mkdir(parents=True,exist_ok=False)
sdk=Path('/Users/Shared/Epic Games/UE_5.9/Engine/Binaries/ThirdParty/DotNet/10.0/mac-arm64')
unity=Path('/Applications/Unity/Hub/Editor/6000.7.1f1/Unity.app/Contents/Resources/Scripting/Managed/UnityEngine/UnityEngine.CoreModule.dll')
env=dict(os.environ,DOTNET_PROCESSOR_COUNT="1",DOTNET_ROOT=str(sdk),DOTNET_CLI_HOME=str(work/'home'),TMPDIR=str(work),DOTNET_NOLOGO='1',DOTNET_CLI_TELEMETRY_OPTOUT='1')
(out/'command.txt').write_text('python3 Tests/Challenge/Climb/run.py '+' '.join(sys.argv[1:])+'\n')
def invoke(cmd,folder,log):
    ret=subprocess.run([sdk/'dotnet',*cmd],text=True,cwd=folder,env=env,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
    log.write_text(ret.stdout);print(ret.stdout[-570:]);ret.check_returncode()
mods=[unity,unity.with_name('UnityEngine.ManagedKernelModule.dll')]
flags=[sdk/'sdk/10.0.203/Roslyn/bincore/csc.dll','-noconfig','-nostdlib','-nologo','-optimize+','-langversion:9',*['-r:'+str(f) for f in mods],*['-r:'+str(f) for f in (sdk/'packs/Microsoft.NETCore.App.Ref/10.0.7/ref/net10.0').glob('*.dll')]]
pin='15462cabe7a625cae0c8381066d416b1a8e9a9aa'
names='World/CourseLine World/WestSlope World/WestRide Motion/BikeMotion Motion/BikePilot'.split()
def at(name):return src/(name+'.cs')
frozen={f:subprocess.check_output(['git','show',pin+':'+str(at(f).relative_to(root))],cwd=root).decode() for f in names}
survey=root/'Evidence/0.1.32/saddle/surface.bin'
def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()+'  '+str(path.relative_to(root))+'\n'
(out/'inputs.sha256').write_text(''.join(sha(f) for f in [survey,*sorted(here.glob('*.py')),*sorted(here.glob('*.cs'))]))
(out/'reference.txt').write_text(pin+'\n')
from tune import plan
for name in sys.argv[2].split(','):
    if not re.fullmatch('[a-zA-Z0-9_-]+',name):raise ValueError(name)
    dest=work/name;logs=out/name
    dest.mkdir();logs.mkdir()
    for lib in mods:shutil.copy2(lib,dest/lib.name)
    current={f:at(f).read_text() for f in names} if name=='current' else plan(frozen.copy(),name)
    patch=''
    for path,value in current.items():
        f=str(at(path).relative_to(root))
        patch+=''.join(difflib.unified_diff(frozen[path].splitlines(True),value.splitlines(True),'a/'+f,'b/'+f))
        (dest/at(path).name).write_text(value)
    (logs/'candidate.patch').write_text(patch)
    files=[*sorted(dest.glob('*.cs')),*sorted(here.glob('*.cs'))]
    (logs/'sha256.txt').write_text(''.join(sha(f) for f in files))
    print(name,flush=True)
    invoke([*flags,'-out:test.dll',*files],dest,logs/'compile.log')
    cfg=json.dumps({'runtimeOptions':{'tfm':'net10.0','framework':{'name':'Microsoft.NETCore.App','version':'10.0.7'}}})
    (dest/'test.runtimeconfig.json').write_text(cfg)
    invoke([dest/'test.dll',logs,survey,*sys.argv[3:]],dest,logs/'results.log')
