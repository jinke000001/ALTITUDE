#!/usr/bin/env python3
"""Offline sign and controller validation. No Unity scene or editor."""
from pathlib import Path
import hashlib,sys,os,json,re,subprocess
here=Path(__file__).resolve().parent
root=here.parents[1]
src=root/'Assets/Altitude'
tag='drive-'+sys.argv[1]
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
path=root/'Tests/EchoExtension'
files=[src/'Core/EchoRoute.cs',src/'World/MountainPath.cs',src/'Driving/RallyCar.cs',path/'EastPath.cs',path/'EastRoute.cs',here/'EastSigns.cs',here/'EastDriver.cs']
validation=[src/'Core/InputTape.cs',here/'Probe.cs',here/'Cues.cs']
evidence=src/'Core/RunEvidence.cs'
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
(out/'sha256.txt').write_text(''.join(hashlib.sha256(f.read_bytes()).hexdigest()+'  '+str(f.relative_to(root))+'\n' for f in [*files,*validation,evidence,shim,*sorted(here.glob('*.py')),*sorted(here.glob('*.swift'))]))
for f in [*files,*validation]:(work/f.name).write_bytes(f.read_bytes())
# Validate the two exportable files against the installed Unity assembly without
# opening Unity. The separate managed test below exercises the same source.
unity=Path('/Applications/Unity/Hub/Editor/6000.7.1f1/Unity.app/Contents/Resources/Scripting/Managed/UnityEngine')
run([*flags,'-target:library','-langversion:9','-out:road.dll','-r:'+str(unity/'UnityEngine.CoreModule.dll'),
     *[f.name for f in files]],'bindings.log')
print('Road, signs, driver C# 9 UnityEngine.CoreModule reference compilation passed.')
# Retain the actual tape parser and axis struct. Only the telemetry sink
# and command-line selector are stubbed, not the tape verification method.
axes=evidence.read_text().split('    public struct Axes',1)[1]
(work/'TapeLog.cs').write_text('''using System;
namespace UnityEngine { public static class Debug {public static void Log(string s)=>Console.WriteLine(s);} }
namespace Altitude {
    public sealed class RunEvidence {
        public static string File;
        public static string Arg(string key,string fallback="")=>key=="-altReplay"?File:fallback;
        public string Command="rally";
        public bool Auto=true;
        public bool Passed;
        public void Event(string kind,string detail){if(kind=="replay-check")Passed=detail.StartsWith("same=True");}
    }
    public struct Axes'''+axes)
run([*flags,'-out:test.dll',*[f.name for f in [*files,*validation]],'Shim.cs','TapeLog.cs'],'build.log')
(work/'test.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net10.0','framework':{'name':'Microsoft.NETCore.App','version':'10.0.7'}}}))
run([work/'test.dll',out,*sys.argv[2:]],'run.log')
