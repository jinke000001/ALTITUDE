// This fixture controls the in-memory window signal and dispatches commands
// through the captured game methods. It neither queries nor activates macOS.
using System;

namespace Altitude {
    partial class AltitudeGame {
#if QA_WINDOW_STATE
        // Test the real CanPlay property with synthetic macOS observation
        // bits. This deliberately does not load any native library.
        sealed class StateProbe {
            enum RuntimePlatform { OSXPlayer, Other }
            static class Application {
                public static RuntimePlatform platform=RuntimePlatform.OSXPlayer;
                public static bool isFocused;
            }
            bool limited;
            int state,observation;
            void Sample(bool immediate=false){if(immediate)state=observation;}
            /* CAN_PLAY_PROPERTY */
            public static void Run(){
                const int found=1<<28;
                foreach(bool focus in new[]{false,true}){
                    Application.isFocused=focus;
                    for(int bits=0;bits<32;bits++){
                        var probe=new StateProbe{
                            state=found|(bits==23?0:23),
                            observation=found|(120<<8)|bits
                        };
                        bool all=(bits&1)!=0&&(bits&2)!=0&&(bits&4)!=0&&(bits&8)==0&&(bits&16)!=0;
                        Check(probe.CanPlay==(focus&&all),"wrong visibility decision "+focus+" flags="+bits);
                    }
                    foreach(bool unavailable in new[]{false,true}){
                        var unknown=new StateProbe{state=-1,observation=unavailable?0:found,limited=!unavailable};
                        Check(unknown.CanPlay==focus,"native fallback disagrees with Unity focus");
                    }
                }
            }
        }
#endif
        static void FocusCases(bool activation){
            int count=checkedCount,priorFailures=failures;
            Console.WriteLine("Foreground checks use simulated window state and commands. They do not test NSWindow discovery.");
#if QA_WINDOW_STATE
            StateProbe.Run();
#endif
            foreach(string device in new[]{"keys","motion","touch"}){
                bool phoneInput=device!="keys";
                foreach(bool callback in new[]{true,false}){
                    string reason=callback?"lost focus":"occluded without focus callback";
                    string prefix=device+" "+reason+" ";
                    AltitudeGame NewGame(){
                        Application.isFocused=true;
                        Time.realtimeSinceStartupAsDouble=10;
                        var g=WithMenu(Rally,phoneInput);
                        g.phone.Motion=device=="motion";
                        g.testProfile=false;
                        return g;
                    }
                    void Frame(AltitudeGame g,string action=null,double dt=.02){
                        var kb=Keyboard.current;
                        if(action!=null){
                            if(phoneInput)g.phone.Actions.Enqueue(action);
                            else if(action=="ok")kb.enterKey.wasPressedThisFrame=true;
                            else if(action=="retry")kb.rKey.wasPressedThisFrame=true;
                            else if(action=="pause")kb.pKey.wasPressedThisFrame=true;
                            else throw new ArgumentException(action);
                        }
                        Time.realtimeSinceStartupAsDouble+=dt;
                        g.Update();
                        kb.enterKey.wasPressedThisFrame=kb.rKey.wasPressedThisFrame=kb.pKey.wasPressedThisFrame=false;
                    }
                    void View(AltitudeGame g,bool visible){
                        g.window.CanPlay=visible;
                        if(callback){
                            Application.isFocused=visible;
                            g.OnApplicationFocus(visible);
                        }
                    }
                    // Actions sent in the background must not start the clock,
                    // consume the next race number or persist a menu choice.
                    foreach(string route in new[]{"menu","countdown","pause","resume","lost","retry","result","resultRetry"}){
                        if(phoneInput&&route=="pause")continue; // A paused phone resumes via OK.
                        string label=prefix+route;
                        var g=NewGame();
                        if(route!="menu"){
                            g.Restart(route=="countdown");
                            Frame(g);Frame(g);
                            if(route=="lost"){
                                g.Pause(true);
                                if(phoneInput){
                                    g.phone.Lost=true;
                                    g.phone.Connected=g.phone.Calibrated=false;
                                }
                            }
                            else if(route.StartsWith("result"))g.Change(ScreenState.Result);
                            else if(route!="countdown")g.Pause();
                        }
                        int frozen=g.tick,number=g.log.Run,saves=PlayerPrefs.Saves;
                        int starts=g.log.Events.FindAll(e=>e.StartsWith("begin ")).Count;
                        string command=route=="pause"?"pause":route=="retry"||route=="resultRetry"?"retry":"ok";
                        View(g,false);
                        Frame(g);
                        if(route=="lost"&&phoneInput){
                            g.phone.Connected=g.phone.Calibrated=true;
                            g.phone.Lost=false;
                        }
                        Frame(g,command);
                        Frame(g);
                        bool blocked=g.state!=ScreenState.Play&&g.state!=ScreenState.Countdown;
                        Check(blocked&&g.tick==frozen&&g.log.Run==number,label+" ran without a visible focused window");
                        Check(PlayerPrefs.Saves==saves&&g.log.Events.FindAll(e=>e.StartsWith("begin ")).Count==starts,
                              label+" wrote preferences or began a hidden attempt");
                        View(g,true);
                        Frame(g);
                        Frame(g);
                        Check(g.state!=ScreenState.Play&&g.state!=ScreenState.Countdown&&g.tick==frozen,
                              label+" stale command ran after focus returned");
                        if(blocked){
                            Frame(g,command);
                            Check(g.state==ScreenState.Play||g.state==ScreenState.Countdown,
                                  label+" fresh command failed when visible");
                            if(route=="menu"||route=="result"||route=="resultRetry"||route=="retry")
                                Check(g.state==ScreenState.Countdown&&g.tick==0,label+" new start did not reset");
                            else
                                Check(g.tick==frozen,label+" resumed with extra simulation time");
                        }
                    }
                    if(callback&&phoneInput){
                        var menu=NewGame();
                        View(menu,false);
                        menu.phone.Actions.Enqueue("ok");
                        View(menu,true);
                        Frame(menu);Frame(menu);
                        Check(menu.state==ScreenState.Menu&&menu.firstRace&&menu.phone.Actions.Count==0,
                              prefix+" lost and regained focus between updates with queued menu start");
                        // Both callbacks can precede the next Update. The
                        // pause is delivered first, then the remote command.
                        foreach(string pending in new[]{"ok","retry"}){
                            var queued=NewGame();
                            queued.Restart(false);
                            Frame(queued);Frame(queued);
                            int cycle=queued.log.Run,at=queued.tick;
                            View(queued,false);
                            queued.phone.Actions.Enqueue(pending);
                            View(queued,true);
                            Frame(queued);Frame(queued);
                            Console.WriteLine($"No intervening update: {device} {pending} state={queued.state} ticks={at}->{queued.tick} run={cycle}->{queued.log.Run}");
                            Check(queued.state==ScreenState.Pause&&queued.log.Run==cycle&&
                                queued.tick==at&&queued.phone.Actions.Count==0,
                                prefix+" lost and regained focus between updates with queued "+pending);
                            if(queued.state==ScreenState.Pause){
                                Frame(queued,"ok");
                                Check(queued.state==ScreenState.Play&&queued.tick==at,
                                      prefix+" missed fresh continue after focus cycle");
                            }
                        }
                    }
                    if(activation){
                        foreach(string route in new[]{"play","countdown","pause","lost"})
                        foreach(string key in new[]{"Return","P","Escape","R"})
                        foreach(bool suspended in callback?new[]{false,true}:new[]{false}){
                            // Only a focus callback can signal an obstruction
                            // that started and ended between Updates.
                            var g=NewGame();
                            bool countdown=route=="countdown";
                            g.Restart(countdown);
                            Frame(g);Frame(g);
                            if(route=="pause")g.Pause();
                            if(route=="lost")g.Pause(true);
                            int tick=g.tick,run=g.log.Run,saves=PlayerPrefs.Saves;
                            View(g,false);
                            if(!suspended){Frame(g);Frame(g);}
                            View(g,true);
                            var kb=Keyboard.current;
                            var press=key=="Return"?kb.enterKey:key=="P"?kb.pKey:key=="Escape"?kb.escapeKey:kb.rKey;
                            string label=prefix+route+" restored with "+key+" suspended="+suspended;
                            if(phoneInput)g.phone.Actions.Enqueue("ok");
                            press.wasPressedThisFrame=true;
                            Frame(g);
                            press.wasPressedThisFrame=false;
                            Frame(g);
                            var hold=route=="lost"?ScreenState.Lost:ScreenState.Pause;
                            Check(g.state==hold&&g.tick==tick&&g.log.Run==run&&PlayerPrefs.Saves==saves&&
                                  g.phone.Actions.Count==0,label+" allowed a stale confirmation");
                            if(g.state==hold){
                                Frame(g,"ok");
                                Check(g.state==(countdown?ScreenState.Countdown:ScreenState.Play)&&
                                      g.tick==tick&&g.log.Run==run,label+" blocked the next deliberate action");
                            }
                        }
                    }
                    var returning=NewGame();
                    View(returning,false);
                    Frame(returning);
                    View(returning,true);
                    Frame(returning,"ok");
                    if(phoneInput){
                        Check(returning.state==ScreenState.Menu,prefix+" accepted first-frame remote command");
                        Frame(returning,"ok");
                    }
                    Check(returning.state==ScreenState.Countdown,prefix+" failed explicit visible start");
                    // Losing the visible display during manual play must also
                    // freeze the simulation when no button has been pressed.
                    var drive=NewGame();
                    drive.Restart(false);
                    Frame(drive);Frame(drive);
                    int stopped=drive.tick;
                    View(drive,false);
                    Frame(drive);Frame(drive);
                    Check(drive.state==ScreenState.Pause&&drive.tick==stopped,prefix+" failed to stop active race");
                    View(drive,true);Frame(drive);
                    Check(drive.state==ScreenState.Pause&&drive.tick==stopped,prefix+" resumed on activation alone");
                    if(drive.state==ScreenState.Pause){
                        Frame(drive,"ok");Frame(drive);
                        Check(drive.state==ScreenState.Play&&drive.tick>stopped,prefix+" explicit continue blocked");
                        Frame(drive,null,.65);
                        Check(drive.state==ScreenState.Pause,prefix+" manual 650 ms stall was not paused");
                    }
                    var auto=NewGame();
                    auto.log.Auto=true;
                    View(auto,false);
                    auto.Restart(false);
                    Frame(auto);Frame(auto);
                    Check(auto.state==ScreenState.Play&&auto.tick>0,prefix+" automatic run unexpectedly halted");
                    int before=auto.tick;
                    Frame(auto,null,.65);
                    Check(auto.state==ScreenState.Play&&auto.tick>before,prefix+" automatic catch-up halted");
                    View(auto,true);
                }
            }
            Application.isFocused=true;
            Console.WriteLine($"Foreground checks={checkedCount-count} issues={failures-priorFailures}");
        }
    }
}
