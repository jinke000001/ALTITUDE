#!/usr/bin/env python3
"""Compile pure gameplay files under .NET, with Unity's managed math assembly only."""
from pathlib import Path
import hashlib,sys,os,json,re,subprocess,shutil
here=Path(__file__).resolve().parent
root=here.parents[1];src=root/'Assets/Altitude'
tag='ski-'+sys.argv[1]
if not re.fullmatch('[A-Za-z0-9_-]+',tag):raise ValueError("tag")
work=root/'.work/Headwaters'/tag
out=root/'Evidence/Headwaters'/tag
for f in (work,out):f.mkdir(parents=True,exist_ok=False)
sdk=Path('/Users/Shared/Epic Games/UE_5.9/Engine/Binaries/ThirdParty/DotNet/10.0/mac-arm64')
unity=Path('/Applications/Unity/Hub/Editor/6000.7.1f1/Unity.app/Contents/Resources/Scripting/Managed/UnityEngine/UnityEngine.CoreModule.dll')
env=dict(os.environ,DOTNET_ROOT=str(sdk),DOTNET_CLI_HOME=str(work/'home'),TMPDIR=str(work),DOTNET_NOLOGO='1',DOTNET_CLI_TELEMETRY_OPTOUT='1')
def run(cmd,log):
    ret=subprocess.run([sdk/'dotnet',*cmd],text=True,cwd=work,env=env,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
    (out/log).write_text(ret.stdout);print(ret.stdout,flush=True)
    if ret.returncode:raise SystemExit(ret.returncode)
flags=[sdk/'sdk/10.0.203/Roslyn/bincore/csc.dll','-noconfig','-nostdlib','-nologo','-optimize+','-r:'+str(unity),*['-r:'+str(f) for f in (sdk/'packs/Microsoft.NETCore.App.Ref/10.0.7/ref/net10.0').glob('*.dll')]]

modules=[unity.with_name('UnityEngine.'+name+'Module.dll') for name in ('Audio','Physics','ManagedKernel')]
for mod in modules:flags.append('-r:'+str(mod))
piste=root/'Tests/Piste'
core=[src/'World/Geometry.cs',src/'Slalom/Skiing.cs',src/'Slalom/SnowBowl.cs',src/'Slalom/SkiRun.cs',*sorted(here.glob('North*.cs'))]
files=[*core,*sorted(f for f in here.glob('*.cs') if f not in core)]
survey=root/os.environ.get('NORTH_SURVEY','Evidence/0.1.32/saddle')
inputs=[survey/'surface.bin']
allfiles=[*sorted(here.rglob('*.cs')),*sorted(here.glob('*.py')),*sorted(here.glob('*.swift')),*inputs,piste/'Binding.cs',piste/'Bowl.cs',src/'World/Geometry.cs',src/'World/Talus.cs',src/'Motion/Discipline.cs',src/'Motion/FieldAudio.cs',*sorted((src/'Slalom').glob('*.cs')),src/'World/Valley.cs']
(out/'sha256.txt').write_text(''.join(hashlib.sha256(f.read_bytes()).hexdigest()+'  '+str(f.relative_to(root))+'\n' for f in allfiles))
for f in files:(work/f.name).write_bytes(f.read_bytes())
for mod in (unity,*modules):shutil.copy2(mod,work/mod.name)
stubs=(piste/'Bowl.cs').read_text().split('    static class Bowl {')[0]
binding=(piste/'Binding.cs').read_text()
if 'IRoadLine' in (src/'World/Geometry.cs').read_text() and 'interface IRoadLine' not in binding:
    binding=binding.replace('    public class MountainPath','    public interface IRoadLine { float EchoStart {get;} Vector3 Point(float s,float x,float lift); }\n    public class MountainPath')
(work/'Binding.cs').write_text(binding)
studio=binding[binding.index('public class Studio'):binding.index('    public class Highlands')]
stubs=stubs.replace('public class Studio {}',studio).replace('public static string Branch;', 'public static bool Keys; public static string Branch;').replace('?Branch??fallback:fallback;', '?Branch??fallback:name=="-altKeys"&&Keys?"1":fallback;')
stubs=stubs.replace('public static int strikes,lands;', 'public static int strikes,lands; public SkiView(Studio s,object actor,NorthPiste piste){}')
adapter=(here/'Integration/Skiing.cs').read_text()
(work/'NorthSkiing.cs').write_text(adapter.replace('class Skiing','class NorthSkiing').replace('public Skiing(','public NorthSkiing('))
(work/'SkiView.cs').write_text((src/'Slalom/SkiView.cs').read_text().replace('SnowBowl piste','NorthPiste piste'))
(work/'BowlStub.cs').write_text(stubs+' public sealed partial class SnowBowl {public void MoveLift(float dt) {}} }')

# Check real rendering signatures as well as the independent motion test.
bind=[src/'World/Talus.cs',src/'Motion/Discipline.cs',src/'Motion/FieldAudio.cs','Binding.cs',src/'Slalom/SkiWake.cs','SkiView.cs',src/'Slalom/SnowWorks.cs']
run([*flags,'-target:library','-langversion:9','-out:full.dll',*[f.name for f in core if f.name!='Skiing.cs'],here/'Integration/Skiing.cs',*bind],'full.log')
snow=(src/'Slalom/SnowWorks.cs').read_text()
strip=snow[snow.index('static readonly float[] groom'):snow.index('        const int Towers')]
capture=snow[snow.index('        void SnowPatch'):snow.index('        static void Pennant')]
capture=capture.replace('void SnowPatch(Material snow,Valley land,Transform root,','public Geometry Capture(System.Func<float,float,float> land,').replace('land.Height(','land(')
capture=capture[:capture.index('mesh.Spawn(')]+'return mesh;}'
(work/'Capture.cs').write_text('using UnityEngine; namespace Altitude {public sealed partial class SnowBowl {'+strip+capture+'}}')
run([*flags,'-target:library','-langversion:9','-out:course.dll',*[f.name for f in core],'BowlStub.cs'],'bindings.log')
run([*flags,'-out:test.dll',*[f.name for f in files],'BowlStub.cs','Capture.cs','NorthSkiing.cs'],'build.log')
(work/'test.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net10.0','framework':{'name':'Microsoft.NETCore.App','version':'10.0.7'}}}))
run([work/'test.dll',out,survey,*sys.argv[2:]],'run.log')
