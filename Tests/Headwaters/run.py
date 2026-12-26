#!/usr/bin/env python3
"""Compile pure gameplay files under .NET, with Unity's managed math assembly only."""
from pathlib import Path
import hashlib,sys,os,json,re,subprocess,shutil
here=Path(__file__).resolve().parent
root=here.parents[1];src=root/'Assets/Altitude'
tag=sys.argv[1]
if not re.fullmatch('[A-Za-z0-9_-]+',tag):raise ValueError("tag")
work=root/'.work/Headwaters'/tag
out=root/'Evidence/Headwaters'/tag
for f in (work,out):f.mkdir(parents=True,exist_ok=False)
sdk=Path('/Users/Shared/Epic Games/UE_5.9/Engine/Binaries/ThirdParty/DotNet/10.0/mac-arm64')
unity=Path('/Applications/Unity/Hub/Editor/6000.7.1f1/Unity.app/Contents/Resources/Scripting/Managed/UnityEngine/UnityEngine.CoreModule.dll')
env=dict(os.environ,DOTNET_ROOT=str(sdk),DOTNET_CLI_HOME=str(work/'home'),TMPDIR=str(work),DOTNET_NOLOGO='1',DOTNET_CLI_TELEMETRY_OPTOUT='1')
def run(cmd,log):
    ret=subprocess.run([sdk/'dotnet',*cmd],text=True,cwd=work,env=env,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
    (out/log).write_text(ret.stdout);print(ret.stdout);ret.check_returncode()
flags=[sdk/'sdk/10.0.203/Roslyn/bincore/csc.dll','-noconfig','-nostdlib','-nologo','-optimize+','-r:'+str(unity),*['-r:'+str(f) for f in (sdk/'packs/Microsoft.NETCore.App.Ref/10.0.7/ref/net10.0').glob('*.dll')]]
core=[src/'Motion/AirTrack.cs',src/'Motion/AirPilot.cs',src/'Motion/ValleyFlight.cs',*sorted(here.glob('Headwater*.cs'))]
files=[*core,*sorted(f for f in here.glob('*.cs') if f not in core)]
val=src/'World/Valley.cs';lake=src/'World/LakeShore.cs';flight=src/'World/FlightSurface.cs'
survey=root/'Evidence/0.1.23/through'
inputs=[survey/name for name in ('surface.bin','obstacles.bin','fly.csv')]
allfiles=[*files,*inputs,val,lake,flight,*sorted(here.glob('*.py')),*sorted(here.glob('*.swift'))]
(out/'sha256.txt').write_text(''.join(hashlib.sha256(f.read_bytes()).hexdigest()+'  '+str(f.relative_to(root))+'\n' for f in allfiles))
for f in files:(work/f.name).write_bytes(f.read_bytes())
shutil.copy2(unity,work/unity.name)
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
run([*flags,'-target:library','-langversion:9','-out:course.dll',*[f.name for f in core],'LakeShore.cs'],'bindings.log')
run([*flags,'-out:test.dll',*[f.name for f in files],'LakeShore.cs'],'build.log')
(work/'test.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net10.0','framework':{'name':'Microsoft.NETCore.App','version':'10.0.7'}}}))
run([work/'test.dll',out,survey,*sys.argv[2:]],'run.log')
