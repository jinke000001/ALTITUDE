#!/usr/bin/env python3
"""Compile the exact wing candidate twice. Unity bindings compile only; math shim runs offline."""
import argparse,hashlib,json,os,re,subprocess
from pathlib import Path
here=Path(__file__).resolve().parent
root=here.parents[1]
os.chdir(root)
ap=argparse.ArgumentParser()
ap.add_argument('tag')
ap.add_argument('--surface',type=Path, default=Path('Evidence/0.1.18/firn-b/surface.bin'))
ap.add_argument('--full',action='store_true')
selection=ap.add_mutually_exclusive_group()
selection.add_argument('--live',action='store_true')
selection.add_argument('--revision',action='store_true')
a=ap.parse_args()
if not re.fullmatch('[a-zA-Z0-9_-]+',a.tag):raise ValueError('invalid tag')
scratch=root/'.work/Wing'/a.tag
out=root/'Evidence/Wing'/a.tag
if scratch.exists() or out.exists():raise FileExistsError('new tag required')
for p in (scratch,out):p.mkdir(parents=True)
sdk=Path('/Users/Shared/Epic Games/UE_5.9/Engine/Binaries/ThirdParty/DotNet/10.0/mac-arm64')
unity=Path('/Applications/Unity/Hub/Editor/6000.7.1f1/Unity.app/Contents/Resources/Scripting/Managed/UnityEngine')
cs=sdk/'sdk/10.0.203/Roslyn/bincore/csc.dll'
libs=sorted((sdk/'packs/Microsoft.NETCore.App.Ref/10.0.7/ref/net10.0').glob('*.dll'))
env=dict(os.environ,DOTNET_ROOT=str(sdk),DOTNET_CLI_HOME=str(scratch/'home'),TMPDIR=str(scratch),
         DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',DOTNET_NOLOGO='1',
         DOTNET_GENERATE_ASPNET_CERTIFICATE='false')
def run(name,args):
    res=subprocess.run([str(sdk/'dotnet')]+list(map(str,args)),env=env,cwd=scratch,text=True,stderr=subprocess.STDOUT,stdout=subprocess.PIPE)
    (out/name).write_text(res.stdout)
    print(res.stdout,end='')
    res.check_returncode()
def checksum(p):return hashlib.sha256(p.read_bytes()).hexdigest()
upstream=root/'Assets/Altitude/Adapted/WingsuitPhysics.cs'
if checksum(upstream)!='dd09516a9751efd079a291d6045fc6b24e46c5745a0d0561a1a31e1b20c90f68':raise RuntimeError('upstream source changed')
shim=root/'Tests/Reuse/Mountain/MathShim.cs'
license=root/'Tests/Reuse/Mountain/Upstream/LICENSE'
candidate=root/'Assets/Altitude/Motion' if a.live else here/'Candidate'
source=[upstream, (here/'Revision' if a.revision else candidate)/'WingMotion.cs', candidate/'WingPilot.cs']
tests=[shim,*sorted(here.glob('*.cs'))]
fixture=root/'Evidence/Reuse/Mountain/05-fixed-b/flight.csv'
files=[*source,*tests,license,Path(__file__).resolve(),here/'verify.py',fixture]
if a.surface:files.append(a.surface.resolve())
for p in files:
    if p.suffix=='.cs':(scratch/p.name).write_bytes(p.read_bytes())
(scratch/'LICENSE').write_bytes(license.read_bytes())
(out/'sha256.txt').write_text(''.join(checksum(p)+'  '+str(p.relative_to(root))+'\n' for p in files))
common=[cs,'-noconfig','-nostdlib','-nologo','-optimize+',*['-r:'+str(x) for x in libs]]
run('bindings.log',[*common,'-langversion:9','-target:library','-out:wing.dll','-r:'+str(unity/'UnityEngine.CoreModule.dll'),'-r:'+str(unity/'UnityEngine.PhysicsModule.dll'),*[p.name for p in source]])
run('build.log',[*common,'-out:probe.dll',*[p.name for p in source+tests]])
(scratch/'probe.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net10.0','framework':{'name':'Microsoft.NETCore.App','version':'10.0.7'}}}))
run('run.log',[scratch/'probe.dll',out,a.surface.resolve() if a.surface else '', 'full' if a.full else 'quick',fixture])
