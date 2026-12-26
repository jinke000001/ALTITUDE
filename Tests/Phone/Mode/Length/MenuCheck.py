"""Exercise the current or fixed menu and Mac source without network or preferences."""
from pathlib import Path
import sys
ROOT=Path(__file__).resolve().parents[4]
sys.path.insert(0,str(ROOT/'Tests/Phone/Mode'))
activation_key="--activation-key" in sys.argv
if activation_key:sys.argv.remove("--activation-key")
sys.argv.extend(['--relay','--project'])
import Menu
watch_window=False
wing=False
confirmed=False
if '--candidate' in sys.argv or '--app' in sys.argv and '--revision' not in sys.argv:
    raise SystemExit("For a fixed package, supply --app Builds/x.y.z/ALTITUDE.app --revision <commit>")
def selected(name):
    global watch_window,wing,confirmed
    text=Menu.selected(name)
    if str(name).endswith('AltitudeGame.cs'):
        confirmed='phone.SetState(Phase,sport,Full)' in text.replace(' ','')
        watch_window='if(!window.CanPlay)' in text
    if str(name).endswith('InputGate.swift'):
        wing='wing: Bool = false' in text
    if str(name).endswith('Transport.swift'):
        assert text.count("gate.attach(now,negotiated:true)")==1
        text=text.replace('gate.attach(now,negotiated:true)','gate.attach(now,negotiated:true,length:true'+(',wing:true)' if wing else ')'))
        if confirmed:
            assert wing and text.count("length:true,wing:true)")==1
            text=text.replace("length:true,wing:true)","length:true,wing:true,route:true)")
            text+="""
@_cdecl("sim_route") public func sim_route() -> Int32 {
    guard let g=current, let selection=g.selectedRoutes else { return -1 }
    return Int32(g.sport>=5 ? 0 : selection & (1 << g.sport) == 0 ? 1 : 2)
}
"""
    if str(name).endswith('MenuFlow.cs.in'):
        if confirmed:
            marker='        [DllImport("AltitudePhone")] static extern int sim_input'
            probe='                Expect(sim_connection()==1 && p.Transport=="native"'
            assert text.count(marker)==1 and text.count(probe)==1
            text=text.replace(marker,'        [DllImport("AltitudePhone")] static extern int sim_route();\n'+marker)
            text=text.replace(probe,'                Expect(sim_route()==(g.sport>=5?0:g.Full?2:1),"game-confirmed route");\n'+probe)
            print("Checking the reported route against every menu frame.")
        text=text.replace('            Key(k.mKey);\n            Frame(-1);\n            foreach(int id in Routes)', '''            int available=0;
            for(int sportID=0;sportID<5;sportID++)if(g.HasLongRoute(sportID))available |= 1<<sportID;
            p.RouteMask=available;
            Console.WriteLine("Testing length choices on source mask "+available);
            Key(k.mKey);
            Frame(-1);
            foreach(int id in Routes)''')
        text=text.replace('                Expect(g.state==ScreenState.Menu,"menu preserved");','''                Expect(g.state==ScreenState.Menu,"menu preserved");
                // Returning from a different sport may already show the atlas.
                if(g.atlasOpen){
                    Tap(7);
                    Expect(!g.atlasOpen && p.Calibrated,"preserve center closing inherited atlas");
                }
                bool old=g.Full, timed=g.IsTimed;
                string key=g.ScoreID;
                Tap(11);
                if(g.HasLongRoute(id)){
                    Expect(g.Full!=old&&g.IsTimed==timed&&g.ScoreID!=key,"route changed without mode or score collision");
                    Expect(!p.Calibrated&&g.state==ScreenState.Menu&&Neutral(),"changing length disarmed");
                    Tap(3);
                    Expect(g.state==ScreenState.Menu,"no early start on new length");
                    Tap(8);
                    Tap(7);Expect(g.atlasOpen,"open atlas");
                    Tap(11);
                    Expect(g.atlasOpen&&g.Full==old&&g.IsTimed==timed&&g.ScoreID==key&&!p.Calibrated,"restore from atlas");
                    Tap(8);Tap(7);
                    Expect(!g.atlasOpen&&p.Calibrated,"close atlas");
                }else Expect(g.Full==old&&g.IsTimed==timed&&g.ScoreID==key&&p.Calibrated,"unavailable ignored");
                Console.WriteLine($"PASS Length menu {id} offered={g.HasLongRoute(id)} motion={motion}");''')
        if watch_window:
            trigger='                Frame(4,3,.65,.45);'
            assert text.count(trigger)==1
            probe=(Path(__file__).resolve().parent/'MenuFocus.in').read_text()
            if activation_key:
                # A Return edge can reach the first foreground Update along
                # with the queued phone request. Both must be discarded.
                assert probe.count('                Frame(3);')==2
                probe=probe.replace('                Frame(3);','''                k.enterKey.wasPressedThisFrame=true;
                Frame(3);
                k.enterKey.wasPressedThisFrame=false;''')
            text=text.replace(trigger,probe)
        elif activation_key:raise ValueError('this game revision predates window blocking')
        assert 'Testing length choices' in text and 'Length menu' in text
    return text
Menu.base.read=selected
Menu.base.main()
