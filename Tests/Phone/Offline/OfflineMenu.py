#!/usr/bin/env python3
"""Run Mac menu & actual input processing with in-memory gravity, buttons and preferences only."""
from pathlib import Path
import argparse
import hashlib
import subprocess
import sys
from package_hook import attach, dotnet, source, verify, version_key
import tempfile

fixture=Path(__file__).resolve().parent
root=fixture.parents[2]
sys.path.insert(0,str(root/"Tests/QA"))
from world_review import member

revision=None
def read(name):
    file=str(name)
    if revision and file.startswith(("Assets/Altitude/","Tools/Phone/")):
        body=source(file,revision).decode("utf-8")
    else:
        body=(root/name).read_text()
    print(hashlib.sha256(body.encode()).hexdigest(),name)
    return body

def code(path):
    return read("Assets/Altitude/"+path+".cs")

def main():
    print("Synthetic motion and touch. No Unity, device, radio, socket, QR, signed profile or actual preferences.")
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--early-pedal", action="store_true",help="press before the first pause sample, check for false centring")
    parser.add_argument("--candidate", type=Path,help="temporary folder inside .work/Phone containing InputGate.swift, NativeBridge.swift, PhoneLink.cs")
    parser.add_argument("--app",type=Path,help="use the actual managed PhoneLink from Builds/x.y.z/ALTITUDE.app")
    parser.add_argument("--revision",help="fixed game source commit that matches the app")
    args=parser.parse_args()
    global revision
    if args.candidate and (args.app or args.revision):
        parser.error("choose one revision, app or candidate controller")
    revision=version_key(args.revision)
    if args.app:
        hashes=verify(args.app,revision)
    if revision:
        print("Fixed menu/controller source",revision)
    def control(name,normal):
        if not args.candidate:
            return read(normal)
        candidate=(args.candidate/name).resolve()
        if not candidate.is_relative_to((root/".work/Phone").resolve()) or not candidate.is_file():
            raise ValueError("Expected a local, staged controller source")
        return read(candidate.relative_to(root))
    game=code("Core/AltitudeGame")
    portal=code("Core/Trailhead")
    evidence=code("Core/RunEvidence")
    ski=code("Slalom/Skiing")
    lines=[next(x for x in game.splitlines() if token in x) for token in
           ('public const float Dt=','public enum ScreenState','static readonly string[] Phases=','void Alert(string')]
    lines.extend(next(x for x in portal.splitlines() if token in x) for token in
                 ('const int Rally=','static readonly int[] Routes='))
    lines.extend(member(game,x) for x in ('float Penalty=>','float Score=>','string RunCounts=>',
        'int ScoreTicks=>','static int Ticks(float seconds)=>',
        'string Phase=>','float Velocity=>','float Metres=>','float Applied=>',
        'void Change(ScreenState','void Restart(bool','void ResetCar()','void Pause(bool',
        'void Resume()','void FinishRun()','void HandleAction(string action)=>','void Controls()','Axes ReadAxes()',
        'void Update()','void OnApplicationFocus(bool'))
    lines.extend(member(portal,x) for x in ('bool IsTimed=>','bool NewRecord=>','int ScoreRules=>',
        'string ScoreID=>','bool CanSave=>','bool NeedCenter=>','void LoadBest()','bool SaveBest()',
        'void LoadRoute(int','void Select(int','void BeginSelected()','void ToggleMode()','void AcceptInput(string'))
    has_length='full={Full}' in game
    if has_length:
        passes=code("Core/Passes")
        lines.append(next(x for x in passes.splitlines() if 'readonly bool[] fullLength=' in x))
        lines.extend(x for x in passes.splitlines() if 'const int RouteMask=' in x)
        lines.extend(member(passes,x) for x in ('bool HasLongRoute(int id)=>','bool LongRoute(int id)=>',
            'bool Full=>','void ToggleLength()','void ReadLength()'))
    axes='public struct Axes'+evidence.split('    public struct Axes',1)[1].split('\n}',1)[0]
    ski_values=[next(x for x in ski.splitlines() if token in x) for token in ('const float Extra=','string Counts=>')]
    body='using System;\nnamespace Altitude {\n'+axes+'\npartial class Skiing {\n'+'\n'.join(ski_values)+'\n}\n'
    body+='partial class AltitudeGame {\n'+'\n'.join(lines)+'\n}}'
    # Reuse the existing QA in-memory keyboard, world and frame loop. Replace
    # its simplified phone stub with the original C# and Swift ABI. The Swift
    # library contains no network code, only the test clock and input gate.
    qa=read("Tests/QA/RecordBoundary.cs")
    shim=(qa[:qa.index("    class Phone {")]+qa[qa.index("    class Pad {"):qa.index("        static int failures,checkedCount;")]+"    }\n}\n")
    if has_length:
        shim="#define QA_LENGTH\n"+shim
    shim=shim.replace("Phone p)","PhoneLink p)").replace("readonly Phone phone=new();","PhoneLink phone;")
    if "AeroSport" in game and "class AeroSport" not in shim:
        shim+="namespace Altitude { class AeroSport : Course { public bool Timed; public string Counts=>string.Empty; public float Penalty=>0; } }\n"
    if "enabled=false" in body and "bool enabled" not in shim:
        shim+="namespace Altitude { partial class AltitudeGame { bool enabled=true; } }\n"
    if "Application.Quit(5)" in body and "void Quit(int" not in shim:
        shim=shim.replace("public static void Quit()","public static void Quit(int status=0)")
    texture=read("Tests/Phone/BridgeCheck.cs")
    if not args.app:shim+=texture[texture.index("namespace UnityEngine"):texture.index("\nclass Check")]
    swift=control("InputGate.swift","Tools/Phone/Mac/InputGate.swift")
    bridge=control("NativeBridge.swift","Tools/Phone/Mac/NativeBridge.swift")
    files={"Game.cs":body,"Stubs.cs":shim,"PhoneLink.cs":control("PhoneLink.cs","Assets/Altitude/Phone/PhoneLink.cs"),
           "InputGate.swift":swift,"NativeBridge.swift":bridge}
    if "StartPursuit();" in game:
        pursuit=code("Core/Pursuit")
        # Compile timing persistence with the in-memory PlayerPrefs stub.
        # Leave the unrelated rendering methods in the Player only.
        files["Pursuit.cs"]=pursuit[pursuit.index("namespace Altitude"):pursuit.index("        void PaceLine()")]+"    }\n}\n"
        files["PassTimes.cs"]=code("Core/PassTimes")
    for name in ("MenuFlow.cs","Transport.swift"):
        source=name+".in" if name.endswith(".cs") else name
        files[name]=read((fixture/source).relative_to(root))
    files['OfflineMenu.csproj']='''<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>
  <NoWarn>CS0649;CS0414;CS0169</NoWarn><UseAppHost>false</UseAppHost>
  <RestoreSources>$(MSBuildThisFileDirectory)</RestoreSources></PropertyGroup>
</Project>'''
    tmp=root/".work/Phone"
    tmp.mkdir(exist_ok=True,parents=True)
    sdk,env=dotnet(tmp)
    with tempfile.TemporaryDirectory(dir=tmp) as name:
        path=Path(name)
        if args.app:files.pop("PhoneLink.cs")
        for fn,text in files.items():
            (path/fn).write_text(text)
        if args.app:
            attach(path,args.app.resolve(),fixture,hashes)
        print("Generated Mac methods",hashlib.sha256(body.encode()).hexdigest(),flush=True)
        lib=path/"libOfflineMenu.dylib"
        subprocess.run(["swiftc","-swift-version","5","-O","-whole-module-optimization","-emit-library",
                        "-o",lib,"InputGate.swift","NativeBridge.swift","Transport.swift"],check=True,cwd=path)
        switches=["--early-pedal"] if args.early_pedal else []
        subprocess.run([sdk,"run","-c","Release","--",lib,*switches],check=True,cwd=path,env=env)

if __name__=="__main__":
    try:
        main()
    except subprocess.CalledProcessError as e:
        raise SystemExit(e.returncode)
    except (ValueError,OSError) as e:
        print("FAIL",e)
        raise SystemExit(2)
