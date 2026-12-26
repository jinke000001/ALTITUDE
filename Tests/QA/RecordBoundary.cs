// No actual preferences, device, graphics, storage, UI or transport. The selected
// original methods come from one fixed commit. Course progression is scripted.
using System;
using System.Globalization;
using System.Collections.Generic;
namespace Altitude {
#if !QA_MENU_EDGES
    // Legacy and phone-only tests have no keyboard action queue.
    interface MenuEdges { int Take(); void Clear(); }
#endif
    class Keyboard {
        public static Keyboard current=new();
        public class Key { public bool isPressed,wasPressedThisFrame; }
        public Key kKey=new(),mKey=new(),tKey=new(),rKey=new(),enterKey=new(),backspaceKey=new(),
            tabKey=new(),pKey=new(),escapeKey=new(),f2Key=new(),upArrowKey=new(),downArrowKey=new(),
            leftArrowKey=new(),rightArrowKey=new(),spaceKey=new(),wKey=new(),aKey=new(),sKey=new(),dKey=new();
    }
    class Phone {
        public int RouteMask;
        public bool Calibrated,Lost,Motion=true,Connected;
        string transport;
        public string Transport=>transport??(Connected?(Motion?"native":"web"):"none");
        public float Steer,Pitch,Throttle,Brake;
        public class Code { public static implicit operator bool(Code value)=>value!=null; }
        public Code QR;
        public readonly Queue<string> Actions=new();
        public bool MenuGate;
        string screen;
        int sport;
        public bool Full {get;private set;}
        public string Screen=>screen;
        public int Sport=>sport;
        public int Announcements {get;private set;}
        public void SetState(string s,int id,bool full){
            SetState(s,id);Full=full;Announcements++;
        }
        public void SetState(string s,int id){
            // Model InputGate's queue invalidation on a REAL state change
            // only in menu probes. Other tests inject arbitrary stale inputs.
            if(MenuGate&&(s!=screen||id!=sport)){
                if(id!=sport)Calibrated=false;
                if(screen!="countdown"||s!="play"||id!=sport)Actions.Clear();
            }
            screen=s;sport=id;
        }
        public void Poll(){}
        public string TakeAction()=>Actions.TryDequeue(out var action)?action:null;
        public void Open(bool m){Close();Motion=m;transport=m?"native":"web";}
        public void Close(){transport=null;Connected=Calibrated=Lost=false;Steer=Pitch=Throttle=Brake=0;Actions.Clear();}
    }
    class Pad { public void Begin(Phone p){} public void Drain(Phone p){} }
    class Window {
        public bool CanPlay {get;set;}=true;
        public void Active(bool b){}
    }
    static class PlayerPrefs {
        public static readonly Dictionary<string,float> F=new();
        public static readonly Dictionary<string,int> I=new();
        public static readonly Dictionary<string,string> S=new();
        public static int Saves;
        public static Action<string,bool> OnScoreAccess;
        public static void SetFloat(string k,float v){OnScoreAccess?.Invoke(k,true);F[k]=v;}
        public static float GetFloat(string k,float fallback){OnScoreAccess?.Invoke(k,false);return F.GetValueOrDefault(k,fallback);}
        public static void SetInt(string k,int v)=>I[k]=v;
        public static int GetInt(string k,int fallback)=>I.GetValueOrDefault(k,fallback);
        public static string GetString(string k,string fallback){OnScoreAccess?.Invoke(k,false);return S.GetValueOrDefault(k,fallback);}
        public static void SetString(string k,string v){OnScoreAccess?.Invoke(k,true);S[k]=v;}
        public static void Save()=>Saves++;
    }
    static class Debug { public static void Log(string s){} public static void LogException(Exception e){} }
    static class Time { public static double realtimeSinceStartupAsDouble; public static int frameCount=>0; }
    static class Application {
        public static bool isEditor=>false;
        public static bool isFocused=true;
        public static void Quit(int status=0)=>throw new Exception("unexpected auto-exit "+status);
    }
    static class Shader { public static void SetGlobalFloat(string k,float v){} }
    static class Mathf {
        public static float Abs(float x)=>MathF.Abs(x);
        public static float Max(float x,float y)=>MathF.Max(x,y);
        public static float Min(float x,float y)=>MathF.Min(x,y);
        public static int RoundToInt(float x)=>(int)MathF.Round(x);
        public static int FloorToInt(float x)=>(int)MathF.Floor(x);
    }
    class Report {
        public bool Auto;
        public bool StudioRun=>false;
        public string Command="";
        public int Run=1,Checks,Loops=1;
        public readonly List<string> Events=new();
        public readonly List<int> EventRuns=new();
        public void Event(string name,string value){ Events.Add(name+" "+value);EventRuns.Add(Run); }
        public void Checkpoint()=>Checks++;
        public void Sample(params object[] ignored){}
    }
    class Car {
        public float S,Offset,Speed,AppliedSteer;
        public void Reset(float at=0){S=at;Offset=Speed=AppliedSteer=0;}
        public void ClearInput()=>AppliedSteer=0;
    }
    static class EchoPilot {
        public static void Read(Car car,out float turn,out float gas,out float brake){turn=gas=brake=0;}
    }
    class Course {
        public bool Tour,Finished;
        public int Next,Sector;
        public float Speed,Distance,Metric,Hit,Offset,Applied;
        public string Notice;
        public virtual void Reset(bool rescue){if(!rescue)Next=Sector=0;Hit=Speed=Applied=0;}
        public void Clear(){Applied=0;}
        public void ClearNotice(){Notice=null;}
        public string SplitName(int n)=>"gate"+n;
        public void Step(float dt,Axes a,int tick){Sector=Next;}
        public Axes Assist()=>default;
    }
    partial class Skiing:Course { public int Misses,Posts; }
    class AeroSport : Course {
        public bool Timed;
        public int Misses;
        public string Failure;
        public string Counts=>" misses="+Misses;
        public float Penalty=>1.5f*Misses;
        public override void Reset(bool rescue){base.Reset(rescue);Failure=null;if(!rescue)Misses=0;}
    }
    partial class AltitudeGame {
#if QA_LENGTH
        int inspectSeconds;
        static class RunEvidence {
            public static readonly Dictionary<string,string> Options=new();
            public static string Arg(string key)=>Options.GetValueOrDefault(key,"");
        }
        // EchoRoute.Length=1790 with EastRoute.Prefix=12610 and Join=-160.
        static class EastRoute { public const float Length=14560; }
        // Only retain the selected stage's identity. The real vehicle and
        // the EastRoute driver are covered by the separate driving tests.
        sealed class TestStage {
            public TestDriver Driver;
        }
        // The fixture tests normal controls only and cannot request the
        // diagnostic driver. Closed-loop probes run inside the Mac Player.
        sealed class DriveProbe {
            public static DriveProbe Begin(Report report,object line)=>null;
            public Axes Demand(int tick,Car car)=>throw new InvalidOperationException();
        }
        DriveProbe exercise;
        object path=>null;
        sealed class TestDriver {
            public int Resets,Reads;
            public void Reset()=>Resets++;
            public void Read(Car c,out float turn,out float gas,out float brake){
                Reads++;turn=brake=0;gas=.5f;
            }
        }
        bool loadedFull;
        int stageLoads;
        TestStage current;
        void SetTestStage(){
            stageLoads++;
            loadedFull=LongRoute(sport);
            current=new TestStage{Driver=loadedFull?new TestDriver():null};
        }
#endif
        bool enabled=true;
        bool switching=false;
        bool windowBlocked;
        bool atlasOpen;
        MenuEdges navigation;
        void CheckSwitch()=>throw new InvalidOperationException("unrequested automated switch");
        readonly Phone phone=new();
        readonly Pad pad=new();
        readonly Window window=new();
        readonly Car car=new();
        readonly Report log=new();
        Course course;
        object tape,studio;
        int routeIndex,sport,tick,resets,hitCount,latestPadStatus;
        string source="keys",notice;
        bool snap,playingForTime=true,testProfile,phoneActive,pausedStart,showCode,wasConnected,menuDemo,
             firstRace=true,diagnostics,requireNeutral,transition,trapTaken,previewed,clearAxes;
        float clockInState,elapsed,trap,splitA,splitB,oldBest,priorA,priorB,priorExit,noticeLife,accumulator,lastImpact;
        ScreenState state;
        Axes axes;
        double lastUpdate;
        // Only the dynamics are replaced here. Update, state, storage and axis reads are original.
        void Step(){
            axes=ReadAxes();axes.Clear=clearAxes;clearAxes=false;
            elapsed=(++tick)/120f;
        }
        static string Clock(float t)=>t.ToString("F2");
        void LoadSport(int id){
            studio=new();sport=id;course=id==Ski?new Skiing():id==Air||id==Wing?new AeroSport():new();
#if QA_LENGTH
            SetTestStage();
#endif
        }
        void LoadRally(bool lab){
            studio=new();sport=lab?CarLab:Rally;course=null;
#if QA_LENGTH
            SetTestStage();
#endif
        }
        static int failures,checkedCount;
        static void Check(bool ok,string message){
            checkedCount++;if(ok)return;
            failures++;Console.WriteLine("FAIL "+message);
        }
        static void Records(){
            PlayerPrefs.F.Clear();
            PlayerPrefs.F["best.2.1"]=1;
            for(int id=0;id<7;id++){
                var g=new AltitudeGame{sport=id};
                foreach(string variant in new[]{"free","guest","pilot","replay","first","tie","slower","faster"}){
                    g.playingForTime=variant!="free";g.log.Auto=variant=="pilot";g.testProfile=variant=="guest";
                    g.tape=variant=="replay"?new object():null;g.LoadBest();
                    if(variant=="first")Check(g.oldBest==0,"unexpected old record for "+id);
                    g.elapsed=(variant=="faster"?55:variant=="slower"?85:65)+id;
                    g.tick=(int)g.elapsed*120;
                    g.splitA=g.elapsed/3;g.splitB=2*g.splitA;g.trap=id*7;
                    bool eligible=id<5&&(variant=="first"||variant=="faster");
                    int saved=PlayerPrefs.Saves;
                    bool wrote=g.SaveBest();
                    Check(wrote==eligible&&PlayerPrefs.Saves==saved+(eligible?1:0),"incorrect write "+variant+" "+id);
                }
                var another=new AltitudeGame{sport=id};
                another.LoadBest();
                Check((id>=5?another.oldBest==0:another.oldBest==55+id&&another.priorB==2*another.priorA&&another.priorExit==id*7),"readback "+id);
                another.log.Auto=true;another.LoadBest();
                Check(another.oldBest==0&&another.priorA==0&&another.priorExit==0,"auto sees record "+id);
            }
            Check(PlayerPrefs.F["best.2.1"]==1,"legacy ski record changed");
            Console.WriteLine($"storage 7 disciplines x 8 modes, saves={PlayerPrefs.Saves}, memory entries={PlayerPrefs.F.Count}");
        }
        static void EquivalentScores(){
            foreach(int id in new[]{Rally,Ski}){
                var g=new AltitudeGame{sport=id};
                int baseTick=id==Rally?8790:6144;
                int durationCost=id==Rally?120:180;
                PlayerPrefs.F.Clear();
                g.tick=baseTick;g.elapsed=g.tick*Dt;
                Check(g.SaveBest(),"could not establish comparison record");
                g.LoadBest();
                g.tick=baseTick-durationCost;g.elapsed=g.tick*Dt;
                if(id==Rally)g.hitCount=1;else g.course=new Skiing{Misses=1};
                var before=g.oldBest;
                bool newTag=g.NewRecord, saved=g.SaveBest();
                Console.WriteLine($"tie sport={id} base_ticks={baseTick} other_ticks={g.tick} penalty={g.Penalty:R} old={before:R} new={g.Score:R} best_label={newTag} saved={saved}");
                Check(!newTag&&!saved,"equal total ticks counted as improvement "+id);
                g.tick--;g.elapsed=g.tick*Dt;
                Check(g.NewRecord&&g.SaveBest(),"one tick improvement ignored "+id);
            }
        }
        static void ScoringGrid(){
            int equal=0,different=0,rounding=0,total=0;
            var ski=new Skiing();
            var g=new AltitudeGame{sport=Ski,course=ski};
            for(int i=3600;i<=36000;i++){
                // Read a 0.1.16 score and replay its exact tick count with different penalties.
                g.oldBest=i*Dt;
                if(Cs(g.oldBest)!=(int)decimal.Round(i*100m/120,0,MidpointRounding.AwayFromZero))rounding++;
                for(int misses=0;misses<=15;misses++){
                    ski.Misses=misses;
                    g.tick=i-180*misses;g.elapsed=g.tick*Dt;
                    if(g.NewRecord)equal++;
                    g.tick--;g.elapsed=g.tick*Dt;
                    if(!g.NewRecord)different++;
                    total++;
                }
            }
            Console.WriteLine($"score candidates={total} legacy clock rounding issues={rounding}, ties promoted={equal}, one-tick gains missed={different}");
            Check(rounding==0&&equal==0&&different==0,"grid comparison or clock");
            Console.WriteLine("gap preview "+Delta(50f,50f)+" / "+Delta(50f+Dt,50f)+" / "+Delta(50f-Dt,50f));
            Check(Delta(50f,50f)=="持平"&&Delta(50f-Dt,50f).Contains("-0.008"),"same display but different time");
        }
        static bool Neutral(Axes a)=>a.Gas==0&&a.Brake==0&&a.Turn==0&&a.Pitch==0;
        static void Routing(){
            for(int id=0;id<5;id++){
                var g=new AltitudeGame{sport=id,phoneActive=true,wasConnected=true};
                if(id>0)g.LoadSport(id);else g.LoadRally(false);
                var p=g.phone;p.Connected=p.Calibrated=true;
                g.Restart();
                g.tick=37;g.elapsed=37*Dt;
                p.RawForTest();
                p.Lost=true;
                g.Controls();
                Check(g.state==ScreenState.Lost&&g.pausedStart,"loss during countdown "+id);
                p.Actions.Enqueue("ok");g.Controls();
                Check(g.state==ScreenState.Lost,"uncentered resumed "+id);
                p.Lost=false;p.Actions.Enqueue("ok");g.Controls();
                Check(g.state==ScreenState.Countdown&&g.requireNeutral,"countdown not restored "+id);
                g.Change(ScreenState.Play);
                Check(Neutral(g.ReadAxes()),"old held input entered play "+id);
                p.Steer=p.Pitch=p.Throttle=p.Brake=0;
                g.ReadAxes();p.Throttle=1;p.Steer=-1;
                g.axes=g.ReadAxes();Check(g.axes.Turn==-1&&g.axes.Gas==1,"fresh hand ignored "+id);
                p.Connected=false;g.Controls();
                Check(g.state==ScreenState.Lost&&Neutral(g.axes)&&g.clearAxes,"disconnect left controls "+id);
                p.Connected=true;p.Calibrated=false;p.Actions.Enqueue("retry");g.Controls();
                Check(g.state==ScreenState.Lost&&g.tick==37,"retry while lost "+id);
                p.Calibrated=true;p.Actions.Enqueue("ok");g.Controls();
                Check(g.state==ScreenState.Play&&Neutral(g.ReadAxes())&&g.tick==37,"resume altered clock or held axes "+id);
                p.Lost=true;g.Controls();
                var pedal=id==Wing?Keyboard.current.spaceKey:Keyboard.current.wKey;
                Keyboard.current.kKey.wasPressedThisFrame=pedal.isPressed=true;
                g.Controls();Keyboard.current.kKey.wasPressedThisFrame=false;
                Check(g.state==ScreenState.Pause&&!g.phoneActive,"no keyboard fallback "+id);
                g.AcceptInput("ok");
                Check(g.state==ScreenState.Play&&Neutral(g.ReadAxes()),"held fallback throttle "+id);
                pedal.isPressed=false;g.ReadAxes();
                pedal.isPressed=true;
                Check(g.ReadAxes().Gas==1,"fresh fallback throttle "+id);
                pedal.isPressed=false;
                g.AcceptInput("retry");
                Check(g.tick==0&&g.state==ScreenState.Countdown&&g.log.Run==2,"retry state "+id);
            }
            var h=new AltitudeGame{testProfile=true};
            h.Select();
            int index=0;
            foreach(int expected in Routes){
                Check(h.sport==expected&&h.state==ScreenState.Menu,"menu mismatch "+expected);
                h.AcceptInput("mode");h.AcceptInput("ok");
                Check(!h.IsTimed&&h.log.Run==++index,"free mode or run serial "+expected);
                h.AcceptInput("next");h.AcceptInput("mode");
                Check(h.sport==expected&&!h.IsTimed,"selection changed during play "+expected);
                h.AcceptInput("menu");
                h.AcceptInput("mode");h.AcceptInput("next");
            }
            Check(h.sport==Routes[0],"route cycle");
            Console.WriteLine("phone-loss and control routing: 5 scripted sports. Menu ids="+string.Join(",",Routes));
        }
        static void Sections(){
            foreach(bool timed in new[]{true,false}){
                var course=new Skiing();
                var g=new AltitudeGame{course=course,sport=Ski,playingForTime=timed,testProfile=true};
                g.Restart();g.Change(ScreenState.Play);
                course.Next=1;course.Misses=course.Posts=1;course.Hit=.5f;
                g.tick=599;g.SportStep();
                Check(MathF.Round(g.splitA*120)==(timed?780:600),"split 1 penalty wrong");
                course.Next=2;course.Posts=2;g.tick=1199;g.SportStep();
                Check(MathF.Round(g.splitB*120)==(timed?1380:1200),"post-only added penalty");
                g.ResetCar();
                course.Finished=true;g.tick=1799;g.SportStep();
                Check(MathF.Abs(g.Score-(timed?16.5f:15))<.0001f&&g.hitCount==2&&g.resets==1,"ski penalty or reset");
                Console.WriteLine($"mode={(timed?"timed":"free")} "+g.log.Events[^1]);
            }
        }
        static void Handoffs(){
            int lost=0,swaps=0,pauses=0,frames=0;
            for(int id=0;id<5;id++){
                var g=new AltitudeGame{sport=id,phoneActive=true,wasConnected=true};
                if(id>0)g.LoadSport(id);else g.LoadRally(false);
                var k=Keyboard.current=new Keyboard();
                var pedal=id==Wing?k.spaceKey:k.wKey;
                var p=g.phone;p.Connected=p.Calibrated=true;
                Time.realtimeSinceStartupAsDouble=100;
                g.Restart(false);g.Update();
                g.splitA=10;g.splitB=20;g.trap=87;g.hitCount=2;g.resets=1;
                g.tick=3600;g.elapsed=30;
                int oldSaves=PlayerPrefs.Saves;
                int framesHere=0;
                void Frame(Keyboard.Key tap=null){
                    if(tap!=null)tap.wasPressedThisFrame=true;
                    Time.realtimeSinceStartupAsDouble+=1.0/60;
                    g.Update();
                    if(tap!=null)tap.wasPressedThisFrame=false;
                    frames++;framesHere++;
                }
                void Wait(int n){while(n-->0)Frame();}
                void Expect(ScreenState s,int tick,string where){
                    Check(g.state==s&&g.tick==tick&&Neutral(g.axes)&&g.splitA==10&&g.splitB==20&&g.trap==87&&
                          g.hitCount==2&&g.resets==1&&g.log.Run==1&&g.sport==id&&PlayerPrefs.Saves==oldSaves,
                          $"handoff {where} sport={id} state={g.state} tick={g.tick} expected={tick}");
                }
                void SupplyPhone(bool motion){
                    p.Connected=p.Calibrated=true;
                    p.Steer=p.Pitch=p.Throttle=p.Brake=0;
                    Wait(2);p.RawForTest();Wait(2);
                    Check(g.state==ScreenState.Play&&g.axes.Turn==1&&g.source==(motion?"motion":"touch"),"phone did not re-arm "+id);
                }
                SupplyPhone(true);
                for(int cycle=1;cycle<=10;cycle++){
                    int t=g.tick;
                    p.Connected=p.Calibrated=false;p.Lost=true;Frame();Wait(60);
                    Frame(k.enterKey);Frame(k.rKey);Expect(ScreenState.Lost,t,"disconnect");lost++;
                    pedal.isPressed=true;Frame(k.kKey);Wait(60);Expect(ScreenState.Pause,t,"keyboard");
                    Frame(k.enterKey);Expect(ScreenState.Play,t,"resume keyboard");
                    Wait(60);
                    Check(g.tick>t&&Neutral(g.axes)&&g.requireNeutral,"stale keyboard input "+id);
                    pedal.isPressed=false;Wait(2);pedal.isPressed=true;Wait(2);
                    Check(g.source=="keys"&&g.axes.Gas==1,"fresh keyboard input "+id);swaps++;
                    foreach(bool motion in new[]{false,true}){
                        t=g.tick;Frame(motion?k.mKey:k.tKey);
                        pedal.isPressed=false;Frame(k.enterKey);Frame(k.rKey);Wait(60);
                        Expect(ScreenState.Pause,t,"pairing");
                        p.Connected=true;p.Calibrated=false;p.Lost=true;Frame();Frame(k.enterKey);
                        Expect(ScreenState.Lost,t,"pending center");lost++;
                        p.Calibrated=true;p.Lost=false;p.RawForTest();Frame();
                        p.Actions.Enqueue("ok");Frame();Expect(ScreenState.Play,t,"resume phone");
                        Wait(60);
                        Check(g.tick>t&&Neutral(g.axes)&&g.requireNeutral,"stale phone input "+id);
                        SupplyPhone(motion);swaps++;
                    }
                    t=g.tick;g.OnApplicationFocus(false);Wait(60);g.OnApplicationFocus(true);Wait(60);
                    Expect(ScreenState.Pause,t,"refocus");pauses++;
                    p.Actions.Enqueue("ok");Frame();SupplyPhone(true);
                    Wait(cycle*10800-framesHere);
                }
                Check(framesHere==108000&&g.state==ScreenState.Play&&g.tick>200000&&PlayerPrefs.Saves==oldSaves,"long session incomplete "+id);
            }
            Console.WriteLine($"synthetic Update 5 ids x 30 minutes at 60 Hz, {frames} calls, {swaps} input changes, {lost} lost/uncentered holds, {pauses} focus holds");
        }
        static void IndividualCommands(){
            for(int id=0;id<5;id++){
                var k=Keyboard.current=new Keyboard();
                var g=new AltitudeGame{sport=id};
                if(id>0)g.LoadSport(id);else g.LoadRally(false);
                var p=g.phone;g.Restart(false);g.tick=5400;g.elapsed=45;
                k.rKey.wasPressedThisFrame=true;g.Controls();k.rKey.wasPressedThisFrame=false;
                Check(g.tick==0&&g.state==ScreenState.Countdown&&g.log.Run==2,"standalone keyboard retry "+id);
                g.Change(ScreenState.Play);g.tick=5400;g.elapsed=45;
                k.backspaceKey.wasPressedThisFrame=true;g.Controls();k.backspaceKey.wasPressedThisFrame=false;
                Check(g.tick==5400&&g.resets==1&&g.state==ScreenState.Play,"standalone keyboard reset "+id);
                k.pKey.wasPressedThisFrame=true;g.Controls();k.pKey.wasPressedThisFrame=false;
                Check(g.tick==5400&&g.state==ScreenState.Pause,"standalone keyboard pause "+id);
                k.enterKey.wasPressedThisFrame=true;g.Controls();k.enterKey.wasPressedThisFrame=false;
                Check(g.tick==5400&&g.state==ScreenState.Play,"standalone keyboard resume "+id);
                g.phoneActive=g.wasConnected=p.Connected=p.Calibrated=true;
                Keyboard.current=null;
                p.Actions.Enqueue("pause");g.Controls();
                Check(g.tick==5400&&g.state==ScreenState.Pause,"phone-only pause "+id);
                p.Actions.Enqueue("ok");g.Controls();
                Check(g.tick==5400&&g.state==ScreenState.Play,"phone-only resume "+id);
                p.Actions.Enqueue("reset");g.Controls();
                Check(g.tick==5400&&g.resets==2&&g.state==ScreenState.Play,"phone-only reset "+id);
                p.Actions.Enqueue("retry");g.Controls();g.Controls();
                Check(g.tick==0&&g.resets==0&&g.log.Run==3&&g.state==ScreenState.Countdown,"phone-only retry "+id);
                p.Actions.Enqueue("menu");g.Controls();
                Check(g.state==ScreenState.Menu,"phone-only menu "+id);
                p.Actions.Enqueue("mode");g.Controls();
                Check(!g.IsTimed&&g.state==ScreenState.Menu,"phone-only mode "+id);
                p.Actions.Enqueue("ok");g.Controls();
                Check(!g.IsTimed&&!g.CanSave&&g.log.Run==4&&g.state==ScreenState.Countdown,"phone-only start "+id);
            }
            Keyboard.current=new Keyboard();
            Console.WriteLine("standalone keyboard and phone commands with no attached keyboard: 55 assertions");
        }
        static void CompetingCommands(){
            PlayerPrefs.F.Clear();
            var initial=new AltitudeGame{sport=Rally,tick=10800,elapsed=90};
            Check(initial.SaveBest(),"establish 90s");
            var a=new AltitudeGame{sport=Rally,tick=7200,elapsed=60,splitA=20,splitB=40,trap=101};
            var b=new AltitudeGame{sport=Rally,tick=8400,elapsed=70,splitA=23,splitB=47,trap=93};
            a.LoadBest();b.LoadBest();
            Check(a.SaveBest(),"save 60s");
            bool slowerSaved=b.SaveBest();
            initial.LoadBest();
            Console.WriteLine($"competing memory snapshots: 90 -> 60 -> 70 attempted, saved={slowerSaved}, stored={initial.oldBest}, A={initial.priorA}, B={initial.priorB}, exit={initial.priorExit}");
            Check(!slowerSaved&&initial.oldBest==60&&initial.priorA==20&&initial.priorB==40&&initial.priorExit==101,"stale writer replaced newer PB");
            var g=new AltitudeGame{sport=Rally};g.Select();
            var kb=Keyboard.current=new Keyboard();
            kb.spaceKey.wasPressedThisFrame=kb.enterKey.wasPressedThisFrame=true;
            g.Controls();
            Console.WriteLine($"simultaneous mode and start: {g.state} timed={g.IsTimed} eligible={g.CanSave}");
            Check(g.state==ScreenState.Menu||!g.CanSave,"mode request ignored, started record-eligible run");
            var h=new AltitudeGame{sport=Ski,phoneActive=true,wasConnected=true};
            kb=Keyboard.current=new Keyboard();h.LoadSport(Ski);
            h.phone.Connected=h.phone.Calibrated=true;
            h.Restart(false);h.tick=5400;h.elapsed=45;
            h.phone.Actions.Enqueue("retry");kb.kKey.wasPressedThisFrame=true;
            h.Controls();
            Console.WriteLine($"simultaneous phone retry and keyboard takeover at 45s: {h.state} tick={h.tick} run={h.log.Run}");
            Check(h.tick==5400&&h.log.Run==1,"outgoing phone command won before keyboard takeover");
            foreach(string device in new[]{"keyboard","motion","touch"}){
                foreach(string old in new[]{"menu","retry","reset","pause"}){
                    kb=Keyboard.current=new Keyboard();
                    h=new AltitudeGame{sport=Ski,phoneActive=true,wasConnected=true};
                    h.LoadSport(Ski);h.phone.Connected=h.phone.Calibrated=true;
                    h.Restart(false);h.tick=5400;h.elapsed=45;h.splitA=17;h.splitB=33;
                    h.phone.Actions.Enqueue(old);
                    var press=device=="motion"?kb.mKey:device=="touch"?kb.tKey:kb.kKey;
                    press.wasPressedThisFrame=true;h.Controls();press.wasPressedThisFrame=false;
                    h.Controls();h.Controls();
                    var expected=device=="keyboard"?ScreenState.Play:ScreenState.Pause;
                    Check(h.tick==5400&&h.log.Run==1&&h.resets==0&&h.state==expected&&h.sport==Ski&&
                          h.splitA==17&&h.splitB==33&&h.phone.Actions.Count==0,"queued "+old+" across switch to "+device);
                }
            }
            foreach(bool onPhone in new[]{true,false}){
                foreach(string choice in new[]{"mode","next","prev"}){
                    kb=Keyboard.current=new Keyboard();h=new AltitudeGame{sport=Rally,phoneActive=true,wasConnected=true};
                    h.phone.Connected=h.phone.Calibrated=true;
                    h.Select();
                    var selector=choice=="next"?kb.dKey:choice=="prev"?kb.aKey:kb.spaceKey;
                    h.phone.Actions.Enqueue(onPhone?choice:"ok");
                    var press=onPhone?kb.enterKey:selector;
                    press.wasPressedThisFrame=true;h.Controls();press.wasPressedThisFrame=false;
                    h.Controls();h.Controls();
                    bool chosen=choice=="next"?h.sport==Routes[1]:choice=="prev"?h.sport==Routes[^1]:!h.IsTimed;
                    Check(h.state==ScreenState.Menu&&chosen&&h.firstRace,"delayed start after "+choice+" phone="+onPhone);
                    h.phone.Calibrated=true;h.phone.Actions.Enqueue("ok");h.Controls();
                    Check(h.state!=ScreenState.Menu&&!h.firstRace,"fresh confirmation after "+choice+" phone="+onPhone);
                }
            }
            Console.WriteLine("same-frame and two following frames: 12 old-command/device pairs and 6 selector/confirmation pairs");
        }
        public static int Main(string[] args){
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            Console.WriteLine("Memory-only QA: scripted inputs, stations and events. No live phone, Unity, disk preferences, actual play or rendering.");
            Records();Routing();Sections();EquivalentScores();ScoringGrid();Handoffs();IndividualCommands();
            if(Array.IndexOf(args,"--probe")>=0)CompetingCommands();
#if QA_MENU_EDGES
            MenuCases();
            if(Array.IndexOf(args,"--focus")>=0)FocusCases(Array.IndexOf(args,"--activation")>=0);
#endif
#if QA_LENGTH
            LengthCases();
#endif
#if QA_PURSUIT
            PursuitCases();
#endif
            Console.WriteLine($"checks={checkedCount} issues={failures}");
            return failures==0?0:1;
        }
    }
    static class FakePose {
        public static void RawForTest(this Phone p){p.Steer=1;p.Pitch=-1;p.Brake=1;p.Throttle=1;}
    }
}
