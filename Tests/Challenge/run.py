#!/usr/bin/env python3
"""Compile pure gameplay files under .NET, with Unity's managed math assembly only."""
from pathlib import Path
import hashlib,sys,os,json,re,subprocess,shutil
here=Path(__file__).resolve().parent
root=here.parents[1];src=root/'Assets/Altitude'
tag=sys.argv[1]
if not re.fullmatch('[A-Za-z0-9_-]+',tag):raise ValueError("tag")
work=root/'.work/Challenge'/tag
out=root/'Evidence/Challenge'/tag
for f in (work,out):f.mkdir(parents=True,exist_ok=False)
sdk=Path('/Users/Shared/Epic Games/UE_5.9/Engine/Binaries/ThirdParty/DotNet/10.0/mac-arm64')
unity=Path('/Applications/Unity/Hub/Editor/6000.7.1f1/Unity.app/Contents/Resources/Scripting/Managed/UnityEngine/UnityEngine.CoreModule.dll')
env=dict(os.environ,DOTNET_PROCESSOR_COUNT="1",DOTNET_ROOT=str(sdk),DOTNET_CLI_HOME=str(work/'home'),TMPDIR=str(work),DOTNET_NOLOGO='1',DOTNET_CLI_TELEMETRY_OPTOUT='1')
(out/'command.txt').write_text('python3 Tests/Challenge/run.py '+' '.join(sys.argv[1:])+'\n')
def run(cmd,log):
    ret=subprocess.run([sdk/'dotnet',*cmd],text=True,cwd=work,env=env,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
    (out/log).write_text(ret.stdout);print(ret.stdout);ret.check_returncode()
flags=[sdk/'sdk/10.0.203/Roslyn/bincore/csc.dll','-noconfig','-nostdlib','-nologo','-optimize+','-r:'+str(unity),*['-r:'+str(f) for f in (sdk/'packs/Microsoft.NETCore.App.Ref/10.0.7/ref/net10.0').glob('*.dll')]]

def many(path,names):return [path/(name+'.cs') for name in names.split()]
# Pin the first moraine build. "live" is explicit for later regression runs.
if 'live' not in sys.argv[2:]:
    src=work/'snapshot'
    revision='68d64fed265368e9dfe492130b542b83b4e1b66e'
    for section,names in {
        'World':'LakeShore Valley CourseLine WestSlope MountainPath PassSurface FlightSurface HeadwaterLine HeadwaterPanels HeadwaterValley',
        'Slalom':'NorthRace NorthPiste NorthPilot SnowBowl SkiRun Skiing',
        'Motion':'AirPilot ValleyFlight HeadwaterTrack HeadwaterPilot RiderRig Discipline AeroSport FieldAudio',
        'Core':'EchoRoute RiverProof',
        'Interface':'AviationUI Cockpit',
        'Driving':'RallyCar EchoPilot EastDriver EastPath EastSigns EastRoute',
        'Adapted':'SurfaceServo'}.items():
        for file in many(src/section,names):
            file.parent.mkdir(exist_ok=True,parents=True)
            path=file.relative_to(src)
            file.write_bytes(subprocess.check_output(['git','show',revision+':Assets/Altitude/'+str(path)],cwd=root))
hw=root/'Tests/Headwaters';mt=root/'Tests/WestRide'
val=src/'World/Valley.cs';lake=src/'World/LakeShore.cs'
survey=root/'Evidence/0.1.32/weaving'
river='river' in sys.argv[2:]
if river:survey=root/('Evidence/0.1.42/banks' if 'banks' in sys.argv[2:] else 'Evidence/0.1.41/source')
if 'moraine' in sys.argv[2:]:
    if not river:raise ValueError('moraine requires river')
    survey=root/'Evidence/0.1.43/moraine'
inputs=[survey/name for name in ('surface.bin','obstacles.bin')]
if river:inputs+=[survey/'river-triangles.bin',src/'World/FlightSurface.cs',src/'Core/RiverProof.cs']
if 'trace' in sys.argv[2:]:
    if not river:raise ValueError("trace requires river survey")
    inputs+=[survey/f for f in ['axes.csv','fly.csv','events.tsv']]
if 'upstream' in sys.argv[2:]:inputs+=[src/'Interface/AviationUI.cs',src/'Interface/Cockpit.cs']
sys.dont_write_bytecode=True
from customize import baseline
motion=src/'Motion';seed=baseline()
files=[*many(motion,'AirPilot ValleyFlight HeadwaterTrack HeadwaterPilot'),seed/'AirTrack.cs',*many(src/'World','CourseLine WestSlope MountainPath PassSurface'),
    *many(src/'World','HeadwaterLine HeadwaterPanels HeadwaterValley'),hw/'Survey.cs',
    *many(src/'Slalom','NorthRace NorthPiste NorthPilot'),*many(src/'Slalom','SnowBowl SkiRun'),
    *many(mt,'WestRide'),*many(mt/'Integration','BikeMotion BikePilot'),
    *many(src/'Driving','RallyCar EchoPilot EastDriver EastPath EastSigns EastRoute'),src/'Core/EchoRoute.cs',
    *sorted(here.glob('*.cs'))]
old=many(seed,'BikeMotion BikePilot')
oldmap=root/'Evidence/0.1.20/coast'
road=root/'Evidence/0.1.35'
skiTape=root/'Evidence/0.1.40/wind'
if 'snow' in sys.argv[2:]:inputs+=[skiTape/'axes.csv',skiTape/'events.tsv',src/'Slalom/Skiing.cs']
if 'old' in sys.argv[2:]:inputs+=[oldmap/'surface.bin',oldmap/'obstacles.bin']
if 'tape' in sys.argv[2:]:inputs+=[road/'frost/axes.csv',road/'roots/axes.csv']
allfiles=[*files,*inputs,*old,val,lake,*many(seed,'Scout Downhill'),mt/'Integration/Downhill.cs',*many(motion,'RiderRig Discipline AeroSport FieldAudio'),src/'Adapted/SurfaceServo.cs',here/'Bindings/Stubs.cs',*sorted((here/'Integration').glob('*.patch')),here/'run.py',here/'customize.py']
(out/'sha256.txt').write_text(''.join(hashlib.sha256(f.read_bytes()).hexdigest()+'  '+str(f.relative_to(root))+'\n' for f in allfiles))
for f in files:(work/f.name).write_bytes(f.read_bytes())
for f in old:(work/('Short'+f.name)).write_text(f.read_text().replace('BikeMotion','ShortBikeMotion').replace('BikePilot','ShortBikePilot'))
for mod in [unity,unity.with_name('UnityEngine.ManagedKernelModule.dll')]:
    shutil.copy2(mod,work/mod.name)
    if mod!=unity:flags.append('-r:'+str(mod))
def part(source,name):
    data=source.read_text()
    a=data.index(name)
    i=data.index('{',a)
    if ';' in data[a:i]:return data[a:data.index(';',a)+1]
    d=1;i+=1
    while d:
        d+=(data[i]=='{')-(data[i]=='}');i+=1
    return data[a:i]
(work/'LakeShore.cs').write_text('using UnityEngine; namespace Altitude { public static class Valley {\n'+part(val,'static float Smooth')+'\n'+part(val,'public static float Cascade')+'\n} public static class LakeShore {\n'+part(lake,'public static float Surface')+'\n}}')
(work/'South.cs').write_text('using UnityEngine; namespace Altitude { sealed partial class RiverSurvey {\n'+part(val,'public float Triangle')+'\n}}')
if 'candidate' in sys.argv[2:]:
    sys.dont_write_bytecode=True
    from customize import candidates,verify
    candidates(work,out,sys.argv[2:])
    if 'cap=' not in ' '.join(sys.argv[2:]):verify(work,src,run,flags,unity,sys.argv[2:])
run([*flags,'-langversion:9','-out:test.dll',*sorted(p.name for p in work.glob('*.cs'))],'build.log')
(work/'test.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net10.0','framework':{'name':'Microsoft.NETCore.App','version':'10.0.7'}}}))
run([work/'test.dll',out,survey,oldmap,road,skiTape,*sys.argv[2:]],'run.log')
