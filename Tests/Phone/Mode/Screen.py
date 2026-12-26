#!/usr/bin/env python3
"""Compile actual C# label code for simulated menu, map, pause, result, and invitation states."""
from pathlib import Path
import argparse
import hashlib
import sys
import tempfile
import subprocess
HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[2]
WORK=ROOT/".work/Phone"
sys.path.insert(0,str(HERE.parent/"Offline"))
from package_hook import dotnet, source
sys.path.insert(0,str(ROOT/"Tests/QA"))
from world_review import member

def main():
    p=argparse.ArgumentParser(description=__doc__)
    g=p.add_mutually_exclusive_group()
    g.add_argument("--before",action="store_true",help="compiled 0.1.28 version")
    g.add_argument("--candidate",action="store_true",help="staged 04 candidate")
    g.add_argument("--revision",help="fixed source commit, independent of current Assets")
    args=p.parse_args()
    def body(name):
        f=Path("Assets/Altitude")/(name+".cs")
        data=((WORK/"copy-after"/f).read_bytes() if args.candidate
              else source(str(f),"d9197f7" if args.before else args.revision))
        print(f,hashlib.sha256(data).hexdigest(),flush=True)
        return data.decode()
    view=body("Interface/SummitUI")
    trail=body("Core/Trailhead")
    map_ui=body("Interface/MountainMap")
    phone=body("Phone/PhoneLink")
    hud=body("Interface/Cockpit")
    part=trail[trail.index("        const int Rally="):trail.index("        int routeIndex;")]
    part+="".join(member(trail,x) for x in ["bool IsTimed=>","string Hint=>","bool NeedCenter=>"])
    if "string PadWait" in view:part+=view[view.index("        string PadWait"):view.index("        void EnterMenu()")]
    part+="".join(member(view,x) for x in ["void EnterMenu()","void PauseCard()","void ResultCard()"])
    part+=member(hud,"void Pair()")
    footer=map_ui[map_ui.index("            float bottom=y+582;"):]
    part+="        void MapFooter(){float x=98,y=200;\n"+footer[:footer.index("\n        }")]+"\n        }"
    status=phone[phone.index("            if ((flags & 16)"):phone.index("\n        }\n\n        public string TakeAction()")]
    code=(HERE/"Screen.cs.in").read_text().replace("/*METHODS*/",part).replace("/*STATUS*/",status)
    WORK.mkdir(exist_ok=True,parents=True)
    sdk,env=dotnet(WORK)
    with tempfile.TemporaryDirectory(dir=WORK) as t:
        path=Path(t)
        (path/"Screen.cs").write_text(code)
        (path/"Screen.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>
        <OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>
        <UseAppHost>false</UseAppHost><NoWarn>CS0169;CS0649;CS0414</NoWarn>
        <RestoreSources>$(MSBuildThisFileDirectory)</RestoreSources>
        </PropertyGroup></Project>""")
        subprocess.run([sdk,"build","-c","Release","-v","quiet"],cwd=path,env=env,check=True)
        raise SystemExit(subprocess.run([sdk,"bin/Release/net10.0/Screen.dll"],cwd=path,env=env).returncode)

if __name__=="__main__":main()
