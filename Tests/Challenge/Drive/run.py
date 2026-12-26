#!/usr/bin/env python3
"""All generated car source, binaries and logs remain in Challenge only."""
from pathlib import Path
import hashlib,sys,os,json,re,subprocess,shutil,difflib
sys.dont_write_bytecode=True
here=Path(__file__).resolve().parent
root=here.parents[2];src=root/'Assets/Altitude'
tag=sys.argv[1]
if not re.fullmatch('[A-Za-z0-9_-]+',tag):raise ValueError("tag")
work=root/'.work/Challenge/Drive'/tag
out=root/'Evidence/Challenge/Drive'/tag
for f in (work,out):f.mkdir(parents=True,exist_ok=False)
sdk=Path('/Users/Shared/Epic Games/UE_5.9/Engine/Binaries/ThirdParty/DotNet/10.0/mac-arm64')
unity=Path('/Applications/Unity/Hub/Editor/6000.7.1f1/Unity.app/Contents/Resources/Scripting/Managed/UnityEngine/UnityEngine.CoreModule.dll')
env=dict(os.environ,DOTNET_PROCESSOR_COUNT="1",DOTNET_ROOT=str(sdk),DOTNET_CLI_HOME=str(work/'home'),TMPDIR=str(work),DOTNET_NOLOGO='1',DOTNET_CLI_TELEMETRY_OPTOUT='1')
(out/'command.txt').write_text('python3 Tests/Challenge/Drive/run.py '+' '.join(sys.argv[1:])+'\n')
def invoke(cmd,folder,log):
    ret=subprocess.run([sdk/'dotnet',*cmd],text=True,cwd=folder,env=env,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
    log.write_text(ret.stdout);print(ret.stdout[-570:]);ret.check_returncode()
mods=[unity,unity.with_name('UnityEngine.ManagedKernelModule.dll')]
flags=[sdk/'sdk/10.0.203/Roslyn/bincore/csc.dll','-noconfig','-nostdlib','-nologo','-optimize+','-langversion:9',*['-r:'+str(f) for f in mods],*['-r:'+str(f) for f in (sdk/'packs/Microsoft.NETCore.App.Ref/10.0.7/ref/net10.0').glob('*.dll')]]
def many(path,names):return [path/(name+'.cs') for name in names.split()]
car=src/'Driving/RallyCar.cs'
# Keep the unchanged reference usable after integrating a tuned car.
pin='d742a67486bf1df88830cf33a5d5e86a949ae570'
baseline=subprocess.check_output(['git','show',pin+':'+str(car.relative_to(root))],cwd=root)
if hashlib.sha256(baseline).hexdigest()!='e66cf8b06d57aef3e91f810488176da20d7f4b49e83b7a9c0bcbf719233214b2':raise ValueError('incorrect r24 reference')
(out/'reference.txt').write_text(pin+' '+hashlib.sha256(baseline).hexdigest()+'\n')
files=[src/'World/MountainPath.cs',src/'Core/EchoRoute.cs',*many(src/'Driving','EastDriver EastPath EastSigns EastRoute EchoPilot'),*sorted(here.glob('*.cs'))]
regression=sorted((root/'Tests/Driving').glob('*.cs'))
comparison=[root/'Tests/Reuse/Vehicle'/k for k in ['ArcadeProbe.cs','Probe.cs','SOURCES.md','ArcadeVehicle-LICENSE.txt']]+[root/'Evidence/Reuse/Vehicle'/k for k in ['summary-04.csv','report-04.txt']]
legacy=root/'Tests/Driving/Keys/KeyBench.cs'
allfiles=[car,legacy,*files,*regression,*comparison,*sorted(here.glob('*.py'))]
(out/'sha256.txt').write_text(''.join(hashlib.sha256(f.read_bytes()).hexdigest()+'  '+str(f.relative_to(root))+'\n' for f in allfiles))
from tune import tune
def test(name):
    if not re.fullmatch('[a-zA-Z0-9_-]+',name):raise ValueError(name)
    dest=work/name;logs=out/name
    dest.mkdir();logs.mkdir()
    original=baseline.decode()
    a=car.read_text() if name=='current' else tune(original,name)
    for lib in mods:shutil.copy2(lib,dest/lib.name)
    (dest/'RallyCar.cs').write_text(a)
    if a!=original:
        f=str(car.relative_to(root))
        patch=''.join(difflib.unified_diff(original.splitlines(True),a.splitlines(True),'a/'+f,'b/'+f))
        (logs/'candidate.patch').write_text(patch)
    invoke([*flags,'-out:test.dll','RallyCar.cs',*files],dest,logs/'compile.log')
    cfg=json.dumps({'runtimeOptions':{'tfm':'net10.0','framework':{'name':'Microsoft.NETCore.App','version':'10.0.7'}}})
    (dest/'test.runtimeconfig.json').write_text(cfg)
    print(name)
    invoke([dest/'test.dll',logs,*sys.argv[2:]],dest,logs/'results.log')
    if 'keys' in sys.argv[2:]:
        (dest/'keys.runtimeconfig.json').write_text(cfg)
        (dest/'hold.runtimeconfig.json').write_text(cfg)
        invoke([*flags,'-out:keys.dll','-define:KEY_BENCH','RallyCar.cs',src/'Core/EchoRoute.cs',legacy],dest,logs/'keys-build.log')
        invoke([dest/'keys.dll',logs/'fixed','fixed'],dest,logs/'keys-fixed.log')
        invoke([dest/'keys.dll',logs/'jitter','jitter'],dest,logs/'keys-jitter.log')
        # Reserve another 96 seed streams independent of previous r24 tests.
        (dest/'hold.cs').write_text(legacy.read_text().replace('93000+i','173000+i'))
        invoke([*flags,'-out:hold.dll','-define:KEY_BENCH','RallyCar.cs',src/'Core/EchoRoute.cs','hold.cs'],dest,logs/'hold-build.log')
        invoke([dest/'hold.dll',logs/'hold','jitter'],dest,logs/'keys-hold.log')
    if 'regress' in sys.argv[2:]:
        (dest/'check.runtimeconfig.json').write_text(cfg)
        invoke([*flags,'-out:check.dll','RallyCar.cs',src/'Core/EchoRoute.cs',src/'Driving/EchoPilot.cs',*regression],dest,logs/'checks-build.log')
        invoke([dest/'check.dll'],dest,logs/'checks.log')
        if 'stress' in sys.argv[2:]:invoke([dest/'check.dll','--stress','2048'],dest,logs/'stress.log')
for name in sys.argv[2].split(','):test(name)
