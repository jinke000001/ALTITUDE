#!/usr/bin/env python3
"""Read a standalone flight survey. Generate only an offline .NET test."""
from pathlib import Path
import hashlib,re,os,subprocess,sys,json
here=Path(__file__).resolve().parent
base=here.parents[1]
src=base/'Assets/Altitude'
motion=src/'Motion'
envsrc=src/'World'
tag='wing-'+sys.argv[1]
if not re.fullmatch('[A-Za-z0-9_-]+',tag):raise ValueError('tag')
evidence=(base/'Evidence'/sys.argv[2]).resolve()
assert (base/'Evidence').resolve() in evidence.parents
inputs=[evidence/'surface.bin',evidence/'obstacles.bin']
for f in inputs:assert f.stat().st_size>100
group="Challenge" if os.environ.get("ALT_CHALLENGE")=="1" else "Headwaters"
work=base/'.work'/group/tag
out=base/'Evidence'/group/tag
for f in (work,out):f.mkdir(parents=True,exist_ok=False)
sdk=Path('/Users/Shared/Epic Games/UE_5.9/Engine/Binaries/ThirdParty/DotNet/10.0/mac-arm64')
env=dict(os.environ,DOTNET_PROCESSOR_COUNT="1",DOTNET_ROOT=str(sdk),DOTNET_CLI_HOME=str(work/'home'),TMPDIR=str(work),DOTNET_NOLOGO='1',DOTNET_CLI_TELEMETRY_OPTOUT='1')
def run(cmd,log):
    ret=subprocess.run([sdk/'dotnet',*cmd],text=True,cwd=work,env=env,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
    (out/log).write_text(ret.stdout);print(ret.stdout);ret.check_returncode()
flags=[sdk/'sdk/10.0.203/Roslyn/bincore/csc.dll','-noconfig','-nostdlib','-nologo','-optimize+',*['-r:'+str(f) for f in (sdk/'packs/Microsoft.NETCore.App.Ref/10.0.7/ref/net10.0').glob('*.dll')]]
files=[motion/'WingMotion.cs',motion/'WingPilot.cs',motion/'StoneLine.cs',src/'Adapted/WingsuitPhysics.cs',motion/'Wingsuit.cs',motion/'AeroSport.cs',here/'Integration/RidgeWingsuit.cs',*sorted(here.glob('*.cs'))]
def block(path,name):
    s=path.read_text()
    start=s.index(name)
    i=s.index('{',start);depth=1;i+=1
    while depth:
        depth+=(s[i]=='{')-(s[i]=='}')
        i+=1
    return s[start:i]
def line(path,name):
    s=path.read_text()
    start=s.index(name)
    return s[start:s.index(';',start)+1]
def source(f):
    return f.read_text()
air=motion/'AirTrack.cs';val=envsrc/'Valley.cs';lake=envsrc/'LakeShore.cs';flight=here/'SouthSurvey.txt'
shim=base/'Tests/Reuse/Mountain/MathShim.cs'
bind=[motion/'Discipline.cs',motion/'FieldAudio.cs',motion/'WingView.cs']
extra=[air,val,lake,flight,shim,*bind,here/'run.py',*inputs,*here.glob('*.md')]
baseclass=source(bind[0])
core=baseclass[baseclass.index('    public abstract class Discipline'):baseclass.index('        protected Discipline(')]
ease=line(bind[0],'protected static float Ease')
(work/'Host.cs').write_text('using UnityEngine;namespace Altitude {'+core.replace('Transform','object')+
    '''        protected Discipline(Studio s,Highlands h,RunEvidence log,bool tour){stage=s;world=h;proof=log;Tour=tour;actor=null;}
        protected void SetCamera(Vector3 eye,Vector3 target,float fov,float roll){}
    ''' + ease + '}}')

old=base/'Tests/WingDetour/Trial.cs'
extra.append(old)
# Reuse the old pilot and gate checks. Only the wind differs from the previous survey.
assert '9f*Ease(before.z,1170,1140)*Ease(before.z,870,1030)' in source(motion/'Wingsuit.cs')
legacy=source(old).replace('static string output;','')
legacy=legacy[:legacy.index('        static void Main')]+"""} }"""
legacy=legacy.replace('static class Trial','static class Legacy').replace('static FlightSurface field;','public static FlightSurface field;')
legacy=legacy.replace('readonly record struct','public readonly record struct').replace('static Result Fly','public static Result Fly')
legacy=legacy.replace('Vector3.up*(1.5f*Smooth(old.z,1160,1090)*Smooth(old.z,730,810))','RidgeCourse.Wind(old)')
(work/'Legacy.cs').write_text(legacy)

adapt=source(shim).replace('public struct Vector3(float x,float y,float z) {','''public struct Vector3(float x,float y,float z) {
        public static Vector3 Lerp(Vector3 a,Vector3 b,float t)=>a+(b-a)*Mathf.Clamp01(t);
        public static Vector3 forward=>new(0,0,1);
        public static Vector3 back=>new(0,0,-1);
        public static Vector3 LerpUnclamped(Vector3 a,Vector3 b,float t)=>a+(b-a)*t;
        public static Vector3 operator *(float f,Vector3 a)=>a*f;
        public static float Distance(Vector3 a,Vector3 b)=>(a-b).magnitude;''').replace('public static class Mathf {','''public static class Mathf {
        public static float Exp(float x)=>MathF.Exp(x);
        public static float Tan(float x)=>MathF.Tan(x);
        public static float Atan2(float y,float x)=>MathF.Atan2(y,x);
        public static float LerpAngle(float x,float y,float t){
            float d=y-x;d-=360*MathF.Floor(d/360);return x+Clamp01(t)*(d>180?d-360:d);
        }
        public static int RoundToInt(float x)=>(int)MathF.Round(x);''')
(work/'Shim.cs').write_text(adapt)
# Exact camera headings and distance functions, without the native actor render calls.
view=source(bind[2])
camera=view[view.index('        public void Render('):view.index('            float dive=')]+view[view.index('            float down='):]
camera=camera.replace('camera.aspect','aspect').replace('var view=Axis(heading,Vector3.up)*Axis(look,Vector3.right);','Vector3 View(Vector3 v)=>Axis(heading,Vector3.up)*(Axis(look,Vector3.right)*v);')
camera=camera.replace('view*new Vector3(horizontal*diameter,up*diameter,0)','View(new Vector3(horizontal*diameter,up*diameter,0))').replace('view*Vector3.forward','View(Vector3.forward)')
protect=block(motion/'AeroSport.cs','protected Vector3 Protect').replace('protected Vector3','static Vector3').replace('world.Flight','field')
(work/'Optics.cs').write_text('''using UnityEngine;
using static UnityEngine.Mathf;
namespace Altitude {
static partial class Probe { '''+protect+''' }
sealed class Optics {
public float aspect;
float heading,look,rollView,spread,brakes,steer,pull;
bool cold=true,leaping;
''' + line(bind[2],'static Quaternion Axis')+line(bind[2],'static float Ease')+camera)
reader='''using System;using System.IO;using UnityEngine;using static UnityEngine.Mathf;
namespace Altitude {
'''+block(air,'public readonly struct SkyGate')+'''
public static class AirTrack {
'''+block(air,'public static float BridgeMargin')+'''
}
public static class LakeShore {
'''+block(lake,'public static float Surface')+'''
}
public class Valley {
    readonly int X0,Z0,N,Depth,Step;
    readonly float[] heights;
    public Valley(string folder){
        using var r=new BinaryReader(File.OpenRead(Path.Combine(folder,"surface.bin")));
        X0=r.ReadInt32();Z0=r.ReadInt32();N=r.ReadInt32();Depth=r.ReadInt32();Step=r.ReadInt32();
        if(N<=0||Depth<=0||Step<=0||r.BaseStream.Length!=20L+4L*N*Depth)throw new Exception("bad surface");
        heights=new float[N*Depth];for(int i=0;i<heights.Length;i++)heights[i]=r.ReadSingle();
    }
    static float Land(float x,float z)=>throw new Exception("outside exported terrain");
'''+line(val,'static float Smooth')+'\n'+line(val,'public static float Cascade')+'\n'+block(val,'public float Triangle')+'''
}
public class FlightSurface {
    readonly int West,South,Width,Rows;
    readonly float Step;
    readonly float[] surface;
    readonly Valley land;
    public FlightSurface(string folder){
        land=new Valley(folder);
        using var r=new BinaryReader(File.OpenRead(Path.Combine(folder,"obstacles.bin")));
        West=r.ReadInt32();South=r.ReadInt32();Width=r.ReadInt32();Rows=r.ReadInt32();Step=r.ReadSingle();
        if(Width<=0||Rows<=0||Step<=0||r.BaseStream.Length!=20L+4L*Width*Rows)throw new Exception("bad obstacles");
        surface=new float[Width*Rows];for(int i=0;i<surface.Length;i++)surface[i]=r.ReadSingle();
    }
'''+block(flight,'public float Height')+'''
}
}'''
(work/'Terrain.cs').write_text(reader)
(out/'sha256.txt').write_text(''.join(hashlib.sha256(f.read_bytes()).hexdigest()+'  '+str(f.relative_to(base))+'\n' for f in [*files,*extra]))
for f in files:(work/f.name).write_bytes(f.read_bytes())
unity=Path('/Applications/Unity/Hub/Editor/6000.7.1f1/Unity.app/Contents/Resources/Scripting/Managed/UnityEngine')
managed=['-r:'+str(unity/('UnityEngine.'+n+'Module.dll')) for n in ('Core','Physics','ManagedKernel','Audio')]
real=[f for f in files if f.name=='TestHost.cs' or f.name.startswith('Ridge') or f.parent!=here]
run([*flags,*managed,'-langversion:9','-target:library','-out:bind.dll','-define:REAL',*bind,*[f.name for f in real],'Terrain.cs'],'bindings.log')
run([*flags,'-out:test.dll' ,'Optics.cs','Host.cs','Legacy.cs',*[f.name for f in files],'Terrain.cs','Shim.cs'],'build.log')
(work/'test.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net10.0','framework':{'name':'Microsoft.NETCore.App','version':'10.0.7'}}}))
run([work/'test.dll',evidence,out,*sys.argv[3:]],'run.log')
