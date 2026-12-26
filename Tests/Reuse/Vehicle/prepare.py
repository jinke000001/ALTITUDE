"""Prepare a standalone, deliberately minimal Unity 6.7 project without launching Unity."""
from pathlib import Path
import sys, hashlib, json, os, re, shutil, subprocess
sys.dont_write_bytecode=True
here=Path(__file__).resolve().parent
sys.path.insert(0,str(here.parents[1]/'Driving/Keys'))
from variants import ROOT, ROUTE, DOT, select
work=ROOT/'.work/Reuse/Vehicle'
label=sys.argv[1] if len(sys.argv)>1 else 'Sandbox'
assert re.fullmatch(r'Sandbox[A-Za-z0-9_-]*',label)
project=work/label
assets=project/'Assets'
editor=assets/'Editor'
project.mkdir(exist_ok=False)
editor.mkdir(parents=True)
(project/'ProjectSettings').mkdir()
(project/'Packages').mkdir()
(assets/'Inputs').mkdir()
(project/'ALTITUDE-PROBE.txt').write_text('Offline isolated vehicle comparison. No original game project files are changed.\n')
version=(ROOT/'ProjectSettings/ProjectVersion.txt').read_text()
assert '6000.7.1f1' in version
(project/'ProjectSettings/ProjectVersion.txt').write_text(version)
(project/'Packages/manifest.json').write_text(json.dumps({'dependencies':{'com.unity.modules.'+s:'1.0.0' for s in ('physics','vehicles','imageconversion','animation')}},indent=2))
for f in ('ArcadeProbe.cs','TrialRoad.cs','Display.cs','Probe.cs','ArcadeVehicle-LICENSE.txt'):
    shutil.copyfile(here/f,editor/f)
for name in ['routeA','routeB','pairA','pairB']:
    shutil.copyfile(here/'Inputs'/(name+'.csv'),assets/'Inputs'/(name+'.csv'))
for name in ['ZY4.fbx','ZY4.fbx.meta']:
    shutil.copyfile(ROOT/'Assets/Altitude/Resources/Models'/name,assets/name)
shutil.copyfile(ROUTE,editor/'EchoRoute.cs')
world=ROOT/'Assets/Altitude/World'
shutil.copyfile(world/'MountainPath.cs',editor/'MountainPath.cs')
car=select('current')
(editor/'RallyCar.cs').write_text(car)
(editor/'RallyCar24.cs').write_text(select('r24').replace('public sealed class RallyCar','public sealed class RallyCar24'))
camera=(world/'RearCamera.cs').read_text()
camera=camera.replace('namespace Altitude\n','namespace Altitude.Reuse\n')
camera=camera.replace('public sealed class RearCamera','sealed class RearCamera').replace('MountainPath','TrialRoad')
camera=camera.replace('Studio studio','Camera activeCamera').replace('camera=studio.Cam','camera=activeCamera')
camera=camera.replace('RallyCar car','Pose car').replace('trail=RunEvidence.Arg("-altLens","trail")=="trail";','trail=true;')
camera='\n'.join(line for line in camera.splitlines() if 'Shader.SetGlobalVector(' not in line)+'\n'
assert all(needle not in camera for needle in ('RunEvidence','Studio','RallyCar'))
(editor/'RearCamera.cs').write_text(camera)
palette=(world/'CarModel.cs').read_text().split('static readonly Dictionary<string,int> colors=')[1].split('};')[0]
assert 'Ivory' in palette and 'Stripe' in palette and len(palette)<1600
(editor/'Palette.cs').write_text('using System.Collections.Generic;\nnamespace Altitude.Reuse { static class Palette { static readonly Dictionary<string,int> colors='+palette+'};public static int Get(string key)=>colors.TryGetValue(key,out int color)?color:0x334455;}}\n')
driver=(here.parents[1]/'Driving/Keys/KeyBench.cs').read_text()
sight=driver[driver.index('    enum Style'):driver.index('    readonly struct Keys')]
decision=driver[driver.index('    // Observe just'):driver.index('    sealed class Lap')]
sight=sight.replace('Sight(RallyCar c)','Sight(Pose c)')
observe='''using System;
using static System.Math;
namespace Altitude.Reuse
{
    sealed class Observer
    {
        readonly Sight[] history;
        readonly double look,band;
        readonly int period;
        readonly Style style;
        Keys held;
        public Observer(int period,int lag,double look,double band,bool quick){
            history=new Sight[lag+1];this.period=period;this.look=look;this.band=band;
            style=quick?Style.Quick:Style.Brake;
        }
        public Keys Read(Pose p,int tick){
            history[tick%history.Length]=new Sight(p);
            if(tick%period==0)
                held=Decide(history[Max(0,tick+1-history.Length)%history.Length],style,look,band,0);
            return held;
        }
'''+sight+decision+'    }\n}\n'
(editor/'Observer.cs').write_text(observe)
with (project/'input.sha256').open('w') as f:
    for item in sorted(project.rglob('*')):
        if item.is_file() and item.name!='input.sha256':
            print(hashlib.sha256(item.read_bytes()).hexdigest(),item.relative_to(project),sep='  ',file=f)
print('PROJECT',project,flush=True)
# C# compile check only. Unity assemblies are referenced from the installed Editor, never launched.
managed=Path('/Applications/Unity/Hub/Editor/6000.7.1f1/Unity.app/Contents/Resources/Scripting/Managed/UnityEngine')
refs=['UnityEngine.ManagedKernelModule','UnityEngine.CoreModule','UnityEditor.CoreModule','UnityEngine.PhysicsModule','UnityEngine.VehiclesModule','UnityEngine.ImageConversionModule','UnityEngine.AnimationModule']
compilePath=work/('compile-'+label)
compilePath.mkdir(exist_ok=True)
ref=managed.parents[1]/'NetStandard/ref/2.1.0/netstandard.dll'
sdk=subprocess.check_output([DOT,'--list-sdks'],text=True).strip().splitlines()[-1]
compiler=Path(sdk.split('[')[1].split(']')[0])/sdk.split()[0]/'Roslyn/bincore/csc.dll'
cmd=[DOT,str(compiler),'-nologo','-target:library','-nostdlib+','-langversion:9','-out:'+str(compilePath/'Probe.dll'),'-r:'+str(ref)]
cmd+=['-r:'+str(managed/(name+'.dll')) for name in refs]
cmd+=list(map(str,sorted(editor.glob('*.cs'))))
subprocess.run(cmd,check=True)
print('PASS C#9 compile-only against installed Unity 6000.7 assemblies')
