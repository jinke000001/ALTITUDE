#!/usr/bin/env python3
"""Use the existing no-socket menu fixture with the candidate capability enabled."""
from pathlib import Path
import hashlib
import sys

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[2]
project="--project" in sys.argv
if project:sys.argv.remove("--project")
relay="--relay" in sys.argv
if relay:sys.argv.remove("--relay")
STAGE=ROOT/(".work/Phone/relay" if relay else ".work/Phone/dual")
if project:STAGE=ROOT
sys.path.insert(0,str(HERE.parent/"Offline"))
import OfflineMenu as base

read=base.read
def selected(name):
    name=str(name)
    if not project and name in ("Assets/Altitude/Phone/PhoneLink.cs","Tools/Phone/Mac/InputGate.swift","Tools/Phone/Mac/NativeBridge.swift"):
        body=(STAGE/name).read_text()
        print("Candidate",name,hashlib.sha256(body.encode()).hexdigest())
        return body
    body=read(name)
    if name.endswith("MenuFlow.cs.in"):
        dual=(HERE/"MenuFlow.cs.in").read_text()
        if relay:
            dual=dual.replace("                ChangeInput();\n                Expect(g.state==ScreenState.Menu",'''                bool was=g.atlasOpen;
                Tap(7);Expect(g.atlasOpen!=was,"map toggled");
                Tap(7);Expect(g.atlasOpen==was,"map restored");
                ChangeInput();
                Expect(g.state==ScreenState.Menu''')
            dual=dual.replace("                    Tap(6);Drive();",'''                    if(id==Ski){
                        Tap(2);
                        Expect(g.state==ScreenState.Menu&&g.sport==Bike&&!p.Calibrated&&Neutral()&&!g.atlasOpen,"snow relay disarmed to bike");
                        Tap(3);
                        Expect(g.state==ScreenState.Menu&&g.sport==Bike&&!p.Calibrated&&Neutral(),"relay needs fresh center");
                        Console.WriteLine("PASS authenticated map toggle, ski result to bike menu, no start before new center");
                        continue;
                    }
                    Tap(2);
                    Expect(g.state==ScreenState.Result,"no relay from other results");
                    Tap(6);Drive();''')
            dual=dual.replace("                Tap(3);\n                Expect(!p.Calibrated",'''                if(g.state==ScreenState.Result){
                    Tap(2);
                    Expect(g.state==ScreenState.Result,"discourage relay before fresh center");
                }
                Tap(3);
                Expect(!p.Calibrated''')
            assert all(k in dual for k in ["map toggled","ski result to bike menu","discourage relay before fresh center"])
        print("New mode simulations",hashlib.sha256(dual.encode()).hexdigest())
        body=body.replace("        static int Main(string[] args)",dual+"        static int Main(string[] args)")
        body=body.replace("foreach(int side in new[]{1,-1,0})Test(side);","foreach(int side in new[]{1,-1})DualRun(side);")
    if name.endswith("Transport.swift"):
        body=body.replace("gate.attach(now)","gate.attach(now,negotiated:true)")
        body+='''
@_cdecl("sim_connection") public func testConnection()->Int32 { Int32(current?.connection ?? -1) }
@_cdecl("sim_input") public func testInput(_ motion:Int32)->Int32 {
    guard let gate=current else{return -1}
    _=gate.heartbeat(now)
    return gate.selectInput(motion==1,challenge:gate.serial,now:now) ? 1:0
}
'''
    return body

if __name__=="__main__":
    flags={a.split("=",1)[0] for a in sys.argv[1:]}
    if "--candidate" in flags or ("--app" in flags and not (project and "--revision" in flags)):
        raise SystemExit("for a fixed package use --project --app Builds/x.y.z/ALTITUDE.app --revision <commit>")
    base.read=selected
    base.main()
