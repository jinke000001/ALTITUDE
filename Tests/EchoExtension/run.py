#!/usr/bin/env python3
"""Standalone geometry and physics checks. Never invoke the Editor."""
from pathlib import Path
import hashlib,sys,os,json,re,subprocess
here=Path(__file__).resolve().parent
root=here.parents[1]
src=root/'Assets/Altitude'
tag=sys.argv[1]
if not re.fullmatch('[A-Za-z0-9_-]+',tag):raise ValueError("tag")
work=root/'.work/EchoExtension'/tag
out=root/'Evidence/EchoExtension'/tag
for f in (work,out):f.mkdir(parents=True,exist_ok=False)
sdk=Path('/Users/Shared/Epic Games/UE_5.9/Engine/Binaries/ThirdParty/DotNet/10.0/mac-arm64')
env=dict(os.environ,DOTNET_ROOT=str(sdk),DOTNET_CLI_HOME=str(work/'home'),TMPDIR=str(work),DOTNET_NOLOGO='1',DOTNET_CLI_TELEMETRY_OPTOUT='1')
def run(cmd,log):
    ret=subprocess.run([sdk/'dotnet',*cmd],text=True,cwd=work,env=env,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
    (out/log).write_text(ret.stdout);print(ret.stdout);ret.check_returncode()
flags=[sdk/'sdk/10.0.203/Roslyn/bincore/csc.dll','-noconfig','-nostdlib','-nologo','-optimize+',*['-r:'+str(f) for f in (sdk/'packs/Microsoft.NETCore.App.Ref/10.0.7/ref/net10.0').glob('*.dll')]]
files=[src/'Core/EchoRoute.cs',src/'World/MountainPath.cs',src/'Driving/RallyCar.cs',src/'Driving/EchoPilot.cs',*sorted(here.glob('*.cs'))]
keys=root/'Tests/Driving/Keys/KeyBench.cs'
shim=root/'Tests/Reuse/Mountain/MathShim.cs'
adapt=shim.read_text().replace('public struct Vector3(float x,float y,float z) {','''public struct Vector3(float x,float y,float z) {
        public static Vector3 forward=>new(0,0,1);
        public static Vector3 LerpUnclamped(Vector3 a,Vector3 b,float t)=>a+(b-a)*t;
        public static Vector3 operator *(float f,Vector3 a)=>a*f;
        public static float Distance(Vector3 a,Vector3 b)=>(a-b).magnitude;''').replace('public static class Mathf {','''public static class Mathf {
        public static int Min(int a,int b)=>Math.Min(a,b);
        public static float LerpUnclamped(float a,float b,float t)=>a+(b-a)*t;''').replace('readonly float r=radians;', '''public static Quaternion Euler(float a,float b,float c)=>throw new NotSupportedException("mesh rotation only");
        readonly float r=radians;''')
(work/'Shim.cs').write_text(adapt)
(out/'sha256.txt').write_text(''.join(hashlib.sha256(f.read_bytes()).hexdigest()+'  '+str(f.relative_to(root))+'\n' for f in [*files,keys,shim,*sorted(here.glob('*.py')),*sorted(here.glob('*.swift'))]))
for f in files:(work/f.name).write_bytes(f.read_bytes())
# Validate the two exportable files against the installed Unity assembly without
# opening Unity. The separate managed test below exercises the same source.
unity=Path('/Applications/Unity/Hub/Editor/6000.7.1f1/Unity.app/Contents/Resources/Scripting/Managed/UnityEngine')
run([*flags,'-target:library','-langversion:9','-out:road.dll','-r:'+str(unity/'UnityEngine.CoreModule.dll'),
     'EastPath.cs','EastRoute.cs','EchoRoute.cs','MountainPath.cs'],'bindings.log')
print('Route C# 9 UnityEngine.CoreModule reference compilation passed.')
# Test-only substitutions: retain the QA policies exactly, point observations at the selected road.
pilot=(src/'Driving/EchoPilot.cs').read_text().replace('class EchoPilot','class EastPilot').replace('EchoRoute.', 'EastRoute.')
(work/'EastPilot.cs').write_text(pilot)
head=keys.read_text().split('    sealed class Lap')[0].replace('#if KEY_BENCH','')
head=head.replace('EchoRoute.Curvature(', 'Curvature(')
head+='''    static bool longRoad;
    static float Curvature(float s)=>longRoad?EastRoute.Curvature(s):EchoRoute.Curvature(s);
    public sealed class Delayed {
        readonly Sight[] buffer;
        public Delayed(int ticks) {buffer=new Sight[ticks+1];}
        public void Observe(RallyCar c,int tick) {buffer[tick%buffer.Length]=new Sight(c);}
        public void Read(int tick, bool extended, int mode, double preview, double band, double bias,
                         out float x,out float w,out float brake) {
            longRoad=extended;
            var view=buffer[Max(0,tick-buffer.Length+1)%buffer.Length];
            var input=Decide(view,(Style)mode,preview,band,bias);
            x=input.X; w=input.W; brake=input.S;
        }
    }
    public static void Read(RallyCar c, bool extended, int mode, double preview, double band, double bias,
                            out float x,out float w,out float brake){
        longRoad=extended;
        var input=Decide(new Sight(c),(Style)mode,preview,band,bias);
        x=input.X; w=input.W; brake=input.S;
    }
}
'''
(work/'Observer.cs').write_text(head)
run([*flags,'-out:test.dll',*[f.name for f in files],'Shim.cs','Observer.cs','EastPilot.cs'],'build.log')

(work/'test.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net10.0','framework':{'name':'Microsoft.NETCore.App','version':'10.0.7'}}}))
run([work/'test.dll',out,*sys.argv[2:]],'run.log')

if 'windows' in sys.argv[2:] and 'map' in sys.argv[2:]:
    cache=work/'swift-cache'
    cache.mkdir()
    swiftEnv=dict(env,SWIFT_MODULECACHE_PATH=str(cache),CLANG_MODULE_CACHE_PATH=str(cache),
                  TMPDIR=str(work.relative_to(root)))
    ret=subprocess.run(['swift',here/'Map.swift',out],text=True,cwd=root,env=swiftEnv,
                       stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
    (out/'draw.log').write_text(ret.stdout); print(ret.stdout);ret.check_returncode()
