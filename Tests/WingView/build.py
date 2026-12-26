from pathlib import Path
import sys,os,hashlib,subprocess,re,json
here=Path(__file__).resolve().parent
base=here.parents[1]
os.chdir(base)
tag=sys.argv[1]
if not re.fullmatch('[A-Za-z0-9_-]+',tag):raise ValueError('tag')
work=base/'.work/WingView'/tag
out=base/'Evidence/WingView'/tag
for p in (work,out):p.mkdir(parents=True,exist_ok=False)
sdk=Path('/Users/Shared/Epic Games/UE_5.9/Engine/Binaries/ThirdParty/DotNet/10.0/mac-arm64')
unity=Path('/Applications/Unity/Hub/Editor/6000.7.1f1/Unity.app/Contents/Resources/Scripting/Managed/UnityEngine')
env=dict(os.environ,DOTNET_ROOT=str(sdk),DOTNET_CLI_HOME=str(work/'home'),TMPDIR=str(work),DOTNET_NOLOGO='1',DOTNET_CLI_TELEMETRY_OPTOUT='1')
def run(cmd,log):
    ret=subprocess.run([sdk/'dotnet',*cmd],text=True,cwd=work,env=env,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
    (out/log).write_text(ret.stdout)
    print(ret.stdout)
    ret.check_returncode()
flags=[sdk/'sdk/10.0.203/Roslyn/bincore/csc.dll','-noconfig','-nostdlib','-nologo','-optimize+',*['-r:'+str(f) for f in (sdk/'packs/Microsoft.NETCore.App.Ref/10.0.7/ref/net10.0').glob('*.dll')]]
flavor=sys.argv[3] if len(sys.argv)>3 else 'Candidate'
assert flavor in ('Candidate','Revision','Release')
baseFiles=[here/flavor/'WingView.cs',base/'Tests/Wing/Revision/WingMotion.cs',base/'Tests/Wing/Candidate/WingPilot.cs',base/'Assets/Altitude/Adapted/WingsuitPhysics.cs']
rigFile=base/'Assets/Altitude/Motion/Discipline.cs'
rig=rigFile.read_text().split('    public sealed class SportRig',1)[1]
(work/'Rig.cs').write_text('using System; using UnityEngine; namespace Altitude { public sealed class SportRig'+rig)
(work/'Services.cs').write_text('''using UnityEngine;
namespace Altitude {
public sealed class Studio{public Camera Cam;}
public static class Geometry{public static Transform Node(Transform p,string s)=>null;}
public static class CarModel{public static Transform Import(Studio studio,Transform parent,string file)=>null;}
}''')
for f in baseFiles:(work/f.name).write_bytes(f.read_bytes())
sources=[f.name for f in baseFiles]
run([*flags,'-target:library','-langversion:9','-out:behavior.dll','-r:'+str(unity/'UnityEngine.CoreModule.dll'),'-r:'+str(unity/'UnityEngine.PhysicsModule.dll'),*sources,'Rig.cs','Services.cs'],'bindings.log')
print('Unity reference compilation OK')
files=[*baseFiles,rigFile,here/'build.py',here/'geometry.py',here/'windows.py',here/'preview.py',here/'Shim.cs',here/'Probe.cs',base/'Tests/Reuse/Mountain/MathShim.cs',base/'Models/Gliders/Chute.json',base/'Models/Gliders/Swift.json',base/'Assets/Altitude/Resources/Gliders/Swift.fbx',base/'Assets/Altitude/Resources/Gliders/Chute.fbx']
(out/'sha256.txt').write_text(''.join(hashlib.sha256(f.read_bytes()).hexdigest()+'  '+str(f.relative_to(base))+'\n' for f in files))
if len(sys.argv)>2 and sys.argv[2]=='probe':
    shim=(base/'Tests/Reuse/Mountain/MathShim.cs').read_text().split('    public readonly struct Quaternion',1)[0]+'}\n'
    (work/'Math.cs').write_text(shim.replace('public struct Vector3','public partial struct Vector3').replace('public static class Mathf','public static partial class Mathf'))
    run([*flags,'-out:test.dll',*sources,'Rig.cs','Math.cs',here/'Shim.cs',here/'Probe.cs'],'build.log')
    (work/'test.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net10.0','framework':{'name':'Microsoft.NETCore.App','version':'10.0.7'}}}))
    run([work/'test.dll',work.parent/'mesh',out,flavor],'run.log')
