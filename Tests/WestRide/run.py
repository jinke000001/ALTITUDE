#!/usr/bin/env python3
"""Compile pure gameplay files under .NET, with Unity's managed math assembly only."""
from pathlib import Path
import hashlib,sys,os,json,re,subprocess,shutil
here=Path(__file__).resolve().parent
root=here.parents[1];src=root/'Assets/Altitude'
tag='ride-'+sys.argv[1]
if not re.fullmatch('[A-Za-z0-9_-]+',tag):raise ValueError("tag")
group="Challenge" if os.environ.get("ALT_CHALLENGE")=="1" else "Headwaters"
work=root/'.work'/group/tag
out=root/'Evidence'/group/tag
for f in (work,out):f.mkdir(parents=True,exist_ok=False)
sdk=Path('/Users/Shared/Epic Games/UE_5.9/Engine/Binaries/ThirdParty/DotNet/10.0/mac-arm64')
unity=Path('/Applications/Unity/Hub/Editor/6000.7.1f1/Unity.app/Contents/Resources/Scripting/Managed/UnityEngine/UnityEngine.CoreModule.dll')
env=dict(os.environ,DOTNET_PROCESSOR_COUNT='1',DOTNET_ROOT=str(sdk),DOTNET_CLI_HOME=str(work/'home'),TMPDIR=str(work),DOTNET_NOLOGO='1',DOTNET_CLI_TELEMETRY_OPTOUT='1')
def run(cmd,log):
    ret=subprocess.run([sdk/'dotnet',*cmd],text=True,cwd=work,env=env,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
    (out/log).write_text(ret.stdout);print(ret.stdout,flush=True)
    if ret.returncode:raise SystemExit(ret.returncode)
flags=[sdk/'sdk/10.0.203/Roslyn/bincore/csc.dll','-noconfig','-nostdlib','-nologo','-optimize+','-r:'+str(unity),*['-r:'+str(f) for f in (sdk/'packs/Microsoft.NETCore.App.Ref/10.0.7/ref/net10.0').glob('*.dll')]]


mods=[unity.with_name('UnityEngine.'+name+'Module.dll') for name in ('Audio','Physics','ManagedKernel')]
for mod in mods:
    flags.append('-r:'+str(mod))
    shutil.copy2(mod,work/mod.name)
core=[src/'World/Geometry.cs',here/'Stub.cs',src/'Slalom/SnowBowl.cs',src/'World/CourseLine.cs',src/'World/WestSlope.cs',*sorted((here/'Integration').glob('Bike*.cs')),*sorted(here.glob('West*.cs'))]
files=[*core,*sorted(f for f in here.glob('*.cs') if f not in core)]
survey=root/os.environ.get('WEST_SURVEY','Evidence/0.1.32/saddle')
bind=[src/'Motion/Discipline.cs',src/'Motion/RiderRig.cs',src/'Motion/FieldAudio.cs',here/'Integration/Downhill.cs']
details=[src/'World/Canopy.cs',src/'World/Talus.cs',src/'World/Fanions.cs']
# Only point at the current Unity files on explicit request. The historical
# baseline, including the original 900 m trail, remains reproducible.
live=os.environ.get('WEST_BUILD')=='live'
if live:
    includes={f.name:f for f in [src/'Motion/BikeMotion.cs', src/'Motion/BikePilot.cs',
                                 src/'World/WestRide.cs',src/'World/WestCut.cs',
                                 src/'World/WestMesh.cs',src/'World/WestWorks.cs']}
    for corner in (src/'World/WestJunction.cs',src/'World/WestHabitat.cs',src/'World/Talus.cs'):
        if not corner.is_file():continue
        if corner in details:details.remove(corner)
        core.append(corner)
        files.append(corner)
        includes[corner.name]=corner
    core=[includes.get(f.name,f) for f in core]
    files=[includes.get(f.name,f) for f in files]
    bind[-1]=src/'Motion/Downhill.cs'
# Compare to the exact pre-integration files, never to a live copy of
# BikeMotion that already implements a complete WestRide or the slower fork.
seed=work/'original';seed.mkdir()
revision='5ca054c3bb05f2dcea064f3666a45a0b2e847fb1'
for path in ('World/NeedleTrail.cs','Motion/BikeMotion.cs','Motion/BikePilot.cs'):
    (seed/Path(path).name).write_bytes(subprocess.check_output(['git','show',revision+':Assets/Altitude/'+path],cwd=root))
if live:
    # The pre-ring pilot used to cross a fork with completely neutral input.
    # Check the actual pre-climb steering, including the wait at a fork.
    fork='15462cabe7a625cae0c8381066d416b1a8e9a9aa'
    for key in ('BikeMotion.cs','BikePilot.cs'):
        (seed/key).write_bytes(subprocess.check_output(['git','show',fork+':Assets/Altitude/Motion/'+key],cwd=root))
legacy=seed/'NeedleTrail.cs'
patch=here/'Integration/NeedleTrail.patch'
allfiles=[here/"README.md",*details,legacy,patch,*bind[:3],*sorted(here.rglob('*.cs')),*sorted(here.glob('*.py')),*sorted(here.glob('*.swift')),survey/'surface.bin',src/'World/Geometry.cs',src/'Slalom/SnowBowl.cs',src/'World/CourseLine.cs',src/'World/WestSlope.cs',seed/'BikeMotion.cs',seed/'BikePilot.cs',src/'World/Valley.cs']
if live and 'WEST_TRIANGLES' in env:
    capture=(root/env['WEST_TRIANGLES']).resolve()
    env['WEST_TRIANGLES']=str(capture)
    allfiles.extend([capture/'west-triangles.bin',capture/'events.tsv'])
if live:allfiles.extend([*includes.values(),bind[-1],src/'World/NeedleTrail.cs'])
(out/'sha256.txt').write_text(''.join(hashlib.sha256(f.read_bytes()).hexdigest()+'  '+str(f.relative_to(root))+'\n' for f in allfiles))
for f in files:(work/f.name).write_bytes(f.read_bytes())
shutil.copy2(unity,work/unity.name)
# Apply only to the private scratch copy, never the Unity sources.
shutil.copy2(legacy,work/legacy.name)
subprocess.run(['patch','-f','-s','NeedleTrail.cs',str(patch)],cwd=work,env=env,check=True)
if live:shutil.copy2(src/'World/NeedleTrail.cs',work/'NeedleTrail.cs')
run([*flags,'-target:library','-langversion:9','-define:REAL_GRAPHICS','-out:bind.dll',*[f.name for f in core],*bind,*details,'NeedleTrail.cs'],'day.log')
data=(work/'NeedleTrail.cs').read_text()
snippet=data[data.index('        float BedHeight'):data.index('        void Deck()')]
snippet=snippet.replace('Mathf.PerlinNoise(117+p.x*.27f,p.z*.19f+8)','noiseLevel')
snippet=snippet.replace('void BuildBed','public Geometry BuildBed')
snippet=snippet[:snippet.index('if(!close)world.Flight?.Include(bed);')]+'return bed;}'
(work/'Capture.cs').write_text('''using UnityEngine;
using static Altitude.Geometry;
using static Altitude.WestSlope;
namespace Altitude { public class Capture {
    public WestSlope path;
    public Valley land;
    public float noiseLevel;
    public bool close=true;
'''+snippet+'}}')

run([*flags,'-target:library','-langversion:9','-out:course.dll',*[f.name for f in core]],'bindings.log')
for name in ['BikeMotion','BikePilot']:
    data=(seed/(name+'.cs')).read_text().replace('BikeMotion','LegacyBikeMotion').replace('BikePilot','LegacyBikePilot')
    (work/('Legacy'+name+'.cs')).write_text(data)
# Inspect actual foliage cards and trunks offline. Native Material and Spawn calls
# are bypassed at the final upload boundary.
canopy=(src/'World/Canopy.cs').read_text()
canopy=canopy[:canopy.index('        public void Flush')]+'''        public System.Action<Geometry,int> Collect;
        public void Flush(string label,bool cast=false){
            for(int i=0;i<batch.Length;i++){
                if(batch[i].Count>0)Collect(batch[i],i);
                batch[i]=new Geometry();
            }
            Collect(trunks,-1);trunks=new Geometry();
        }
    }
}
'''
(work/'CaptureCanopy.cs').write_text(canopy)
run([*flags,'-define:PLANTS,LIVE_FORK' if live else '-define:PLANTS','-out:test.dll','CaptureCanopy.cs','LegacyBikeMotion.cs','LegacyBikePilot.cs','Capture.cs',*[f.name for f in files]],'build.log')
(work/'test.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net10.0','framework':{'name':'Microsoft.NETCore.App','version':'10.0.7'}}}))
run([work/'test.dll',out,survey,*sys.argv[2:]],'run.log')
