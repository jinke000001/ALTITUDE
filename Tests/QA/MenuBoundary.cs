// Driven by record_boundary.py, not included in the game. Feed the actual
// MenuEdges delegate through an in-memory map. OS and Input System delivery
// must still be checked in a real standalone app.
using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace UnityEngine.InputSystem {
    public enum InputActionType { Button }
    public sealed class InputAction {
        public event Action<int> performed;
        public void Press()=>performed?.Invoke(0);
    }
    public sealed class InputActionMap {
        readonly Dictionary<string,InputAction> keys=new();
        public static InputActionMap current;
        public InputActionMap(string name){}
        public InputAction AddAction(string name,InputActionType type,string binding){
            var entry=new InputAction();
            keys.Add(binding,entry);
            return entry;
        }
        public void Down(string key)=>keys["<Keyboard>/"+key].Press();
        public void Enable()=>current=this;
        public void Disable(){if(current==this)current=null;}
        public void Dispose()=>keys.Clear();
    }
}

namespace Altitude {
    partial class AltitudeGame {
        static AltitudeGame WithMenu(int id=Rally,bool withPhone=false){
            Keyboard.current=new Keyboard();
            var g=new AltitudeGame{routeIndex=Array.IndexOf(Routes,id),testProfile=true};
            g.Select();
            g.AttachTestMenu();
            if(withPhone){
                g.phone.MenuGate=g.phoneActive=g.wasConnected=g.phone.Connected=g.phone.Calibrated=true;
            }
            return g;
        }
        static void Key(AltitudeGame g,Keyboard.Key k){
            k.wasPressedThisFrame=true;g.Controls();k.wasPressedThisFrame=false;
        }
        static void MenuCases(){
            int count=checkedCount, saves=PlayerPrefs.Saves;
            var g=WithMenu();
            var input=InputActionMap.current;
            for(int i=0;i<4;i++)input.Down("rightArrow");
            for(int i=1;i<=4;i++){
                g.Controls();
                Check(g.sport==Routes[i]&&g.state==ScreenState.Menu,"four short taps, move "+i);
            }
            g.Controls();
            Check(g.sport==Wing,"extra short tap");
            Key(g,Keyboard.current.tabKey);
            Check(g.atlasOpen&&g.sport==Wing,"Tab did not open atlas");
            for(int i=1;i<=5;i++){
                input.Down(i.ToString());g.Controls();
                Check(g.atlasOpen&&g.sport==Routes[i-1]&&g.firstRace,"atlas instant jump "+i);
            }
            Key(g,Keyboard.current.tabKey);
            Check(!g.atlasOpen&&g.sport==Wing,"Tab did not close atlas");
            Key(g,Keyboard.current.enterKey);
            Check(g.state==ScreenState.Countdown,"fresh enter after selection");
            foreach(string key in new[]{"1","2","3","4","5","a","d","leftArrow","rightArrow"})input.Down(key);
            Key(g,Keyboard.current.tabKey);
            g.Controls();g.Controls();
            Check(g.atlasOpen&&g.state==ScreenState.Menu&&g.sport==Wing,"queued gameplay controls reached menu");
            g.navigation.Dispose();
            foreach(string boundary in new[]{"focus","tab","keyboard","touch","motion"}){
                g=WithMenu(Rally,true);
                input=InputActionMap.current;
                input.Down("rightArrow");input.Down("rightArrow");
                var k=Keyboard.current;
                if(boundary=="focus"){g.OnApplicationFocus(false);g.OnApplicationFocus(true);}
                else Key(g,boundary=="tab"?k.tabKey:boundary=="touch"?k.tKey:boundary=="motion"?k.mKey:k.kKey);
                if(g.showCode)Key(g,k.kKey);
                g.Controls();g.Controls();
                Check(g.state==ScreenState.Menu&&g.sport==Rally,"stale menu tap across "+boundary);
                g.navigation.Dispose();
            }
            foreach(int id in new[]{Rally,Ski,Bike,Air,Wing}){
                foreach(string key in new[]{"rightArrow","a","1","2","3","4","5"}){
                    g=WithMenu(id,true);
                    InputActionMap.current.Down(key);
                    g.phone.Actions.Enqueue("ok");
                    g.Controls();g.Controls();g.Controls();
                    Check(g.state==ScreenState.Menu&&g.firstRace,"stale phone confirmation from "+id+" after "+key);
                    g.navigation.Dispose();
                }
                g=WithMenu(id,true);
                g.phone.Actions.Enqueue("ok");Key(g,Keyboard.current.tabKey);
                g.Controls();g.Controls();
                Check(g.atlasOpen&&g.state==ScreenState.Menu&&g.firstRace&&g.sport==id,
                      "phone confirmation carried through Tab from "+id);
                g.navigation.Dispose();
            }
            foreach(bool conflict in new[]{false,true}){
                g=WithMenu(Ski,true);
                g.Restart(false);g.tick=7200;g.elapsed=60;
                g.FinishRun();
                if(conflict)g.phone.Actions.Enqueue("ok");
                Key(g,Keyboard.current.rightArrowKey);
                Check(g.state==ScreenState.Menu&&g.sport==Bike&&!g.atlasOpen&&g.log.Run==1&&!g.phone.Calibrated,
                      "ski finish connection conflict="+conflict);
                g.Controls();
                Check(g.state==ScreenState.Menu,"unrequested bike start conflict="+conflict);
                g.navigation.Dispose();
            }
            foreach(int id in new[]{Rally,Ski,Bike,Air,Wing}){
                g=WithMenu(id,true);g.Restart(false);
                g.tick=5400;g.elapsed=45;
                var p=g.phone;
                p.Lost=true;p.Calibrated=false;g.Controls();
                p.Actions.Enqueue("retry");g.Controls();
                Check(g.state==ScreenState.Lost&&g.tick==5400,"uncalibrated retry "+id);
                p.Lost=false;p.Calibrated=true;p.RawForTest();g.Controls();
                Check(g.state==ScreenState.Lost&&g.tick==5400,"auto-resume after centering "+id);
                p.Actions.Enqueue("retry");g.Controls();
                Check(g.state==ScreenState.Countdown&&g.tick==0&&g.log.Run==2&&g.requireNeutral,"centered retry "+id);
                g.Change(ScreenState.Play);
                Check(Neutral(g.ReadAxes()),"held input after centered retry "+id);
                g.navigation.Dispose();
            }
            Check(PlayerPrefs.Saves==saves,"menu probes wrote guest preferences");
            Console.WriteLine($"Menu and calibrated retry: {checkedCount-count} assertions, synthetic button callbacks");
        }
    }
}
