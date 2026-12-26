// No actual UnityEngine, preferences or networking. The other part of the class
// is copied directly from the pinned commit by world_review.py.
using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
namespace Altitude {
    public class Keyboard {
        public static Keyboard current=new();
        public class Key{public bool isPressed;}
        public Key aKey=new(),dKey=new(),wKey=new(),sKey=new(),upArrowKey=new(),downArrowKey=new(),
           leftArrowKey=new(),rightArrowKey=new(),spaceKey=new();
    }
    class Phone {
        public bool Motion=true;
        public float Steer,Throttle,Brake,Pitch;
    }
    public static class PlayerPrefs {
        public static Dictionary<string,float> Records=new();
        public static int Saves;
        public static void SetFloat(string k,float v)=>Records[k]=v;
        public static float GetFloat(string k,float fallback)=>Records.GetValueOrDefault(k,fallback);
        public static void Save()=>Saves++;
    }
    public class Report {
        public bool Auto=false;
        public int Hits,Resets,Run=1;
        public void Event(string k,string v){ if(k=="hit")Hits++; if(k=="reset")Resets++; }
        public void Sample(params object[] args){}
    }
    class MountainPath {
        public const float Half=EchoRoute.Width;
        public float Curvature(float s)=>EchoRoute.Curvature(s);
        public float Grade(float s)=>EchoRoute.Grade(s);
        public float Bank(float s)=>EchoRoute.Bank(s);
    }
    class Tape {
        public int Count=>0;
        public Axes Next(int tick,out int returns)=>throw new Exception();
        public void Verify(int tick,RallyCar c)=>throw new Exception();
        public void End(int tick)=>throw new Exception();
    }
    class Rear { public void Shock(float f){} }
    class MockCourse {
        public int Sector,Next;
        public bool Tour=false,Finished=false;
        public float Applied,Distance,Speed,Offset,Metric,Hit;
        public string Notice="";
        public void Reset(bool rescue){Sector=Next=0;}
        public void Step(float dt,Axes a,int tick){Sector=Next;}
        public string SplitName(int n)=>"gate-"+n;
        public void ClearNotice(){}
        public Axes Assist()=>default;
    }
    static class Mathf {
        public static float Abs(float f)=>MathF.Abs(f);
        public static float Max(float a,float b)=>MathF.Max(a,b);
    }
    static class Debug { public static void Log(string m){} }
    public sealed partial class AltitudeGame {
        readonly Report log=new();
        readonly RallyCar car=new();
        readonly MountainPath path=new();
        readonly Rear rear=new();
        readonly Phone phone=new();
        MockCourse course=null;
        Tape tape=null;
        int sport=0,tick,resets,hitCount;
        string source="";
        float splitA,splitB,trap,priorA,priorB,priorExit,elapsed,lastImpact,oldBest;
        bool playingForTime=true,snap,clearAxes,requireNeutral,phoneActive;
        Axes axes;
        public enum ScreenState{Play,Result,Countdown}
#if BRAKES
        bool trapTaken,pausedStart,firstRace=true;
        float accumulator,noticeLife;
#endif
        ScreenState state=ScreenState.Play;
        void Change(ScreenState s)=>state=s;
        readonly List<float> sectors=new();
        void Sector(string s,float at,float old)=>sectors.Add(at);
        void Alert(string msg,float life=1.9f){}
        static void Drive(AltitudeGame g,float until){
            g.phoneActive=true;
            while(g.state==ScreenState.Play && g.car.S<until && g.tick<24000){
                g.phone.Steer=g.phone.Throttle=g.phone.Brake=0;
                if(!g.requireNeutral)EchoPilot.Read(g.car,out g.phone.Steer,out g.phone.Throttle,out g.phone.Brake);
                g.Step();
            }
            if(g.tick>=24000)throw new Exception("did not finish");
        }
        static void Gates(){
            PlayerPrefs.Records.Clear();
            var g=new AltitudeGame();
            Drive(g,EchoRoute.FirstSplit);
            float a=g.splitA; g.ResetCar();
            float returned=g.car.S;
            Drive(g,EchoRoute.SecondSplit);
            float b=g.splitB; g.ResetCar();
            Drive(g,EchoRoute.ExitTrap);
            float trap=g.trap; g.ResetCar();
            Drive(g,EchoRoute.Length);
            Console.WriteLine($"rally actual sectors={g.sectors.Count} first_s={a:F4} recross_s={g.splitA:F4} second_s={b:F4} recross_s={g.splitB:F4} exit_kmh={trap:F2} recross_kmh={g.trap:F2} first_reset_m={returned:F3}");
            Console.WriteLine($"rally actual time_s={g.elapsed:F3} hits={g.hitCount} resets={g.resets} best_saved={PlayerPrefs.GetFloat(g.ScoreID,-1):F3} stored_first_s={PlayerPrefs.GetFloat(g.ScoreID+".a",-1):F4}");
            if(g.sectors.Count!=2||g.splitA!=a||g.splitB!=b)Console.WriteLine("OBSERVED after recovery the rally announces splits more than once and overwrites the initial sample");
#if BRAKES
            if(g.sectors.Count!=2||g.splitA!=a||g.splitB!=b||g.trap!=trap||!g.trapTaken)
                throw new Exception("duplicate gate after rescue");
            g.Restart(false);
            if(g.trapTaken||g.splitA!=0||g.splitB!=0||g.trap!=0||g.tick!=0||g.hitCount!=0)
                throw new Exception("retry did not clear gate state");
            g.elapsed=PlayerPrefs.GetFloat(g.ScoreID,-1);
#endif
            var next=new AltitudeGame();
            next.LoadBest();
            Drive(next,EchoRoute.Length);
            if(next.oldBest!=g.elapsed||next.elapsed>=g.elapsed||next.sectors.Count!=2||next.hitCount!=0||next.state!=ScreenState.Result)
                throw new Exception("fresh race lost record or failed to improve it");
            if(PlayerPrefs.GetFloat(next.ScoreID,-1)!=next.elapsed)throw new Exception("best not updated");
            Console.WriteLine($"rally actual clean retry time_s={next.elapsed:F3} hits={next.hitCount} resets={next.resets} sectors={next.sectors.Count}");
            var wall=new AltitudeGame();Keyboard.current.wKey.isPressed=Keyboard.current.dKey.isPressed=true;
            int sustained=0,streak=0;
            for(int n=0;n<8*120;n++){
                wall.Step();int recent=wall.car.Impact>.04?1:0;
                streak=recent==0?0:streak+1;sustained=Math.Max(sustained,streak);
            }
            if(wall.hitCount<=0||wall.hitCount!=wall.log.Hits)throw new Exception("impact logging mismatch");
            Console.WriteLine($"rally actual fixed right+gas 8s hits={wall.hitCount} longest_consecutive_hit_ticks={sustained} offset_m={wall.car.Offset:F3}");
            wall.ResetCar();
            if(wall.car.Offset!=0||wall.car.Speed!=0||wall.car.Impact!=0||!wall.requireNeutral)throw new Exception("reset not neutral");
            wall.Step();
            if(wall.axes.Gas!=0||wall.axes.Turn!=0)throw new Exception("stuck after reset");
        }
        static void Scores(){
            PlayerPrefs.Records.Clear();PlayerPrefs.Saves=0;
            for(int id=0;id<7;id++){
                var g=new AltitudeGame{sport=id};
                foreach(string mode in new[]{"free","auto","timed","worse","tie","better"}){
                    g.playingForTime=mode!="free";g.log.Auto=mode=="auto";g.LoadBest();
                    g.elapsed=mode switch{"worse"=>100+id,"better"=>55+id,_=>75+id};
                    g.splitA=g.elapsed/3;g.splitB=g.splitA*2;g.trap=id*9;
                    int before=PlayerPrefs.Saves;g.SaveBest();
                    bool expected=id<5&&(mode=="timed"||mode=="better");
                    if(PlayerPrefs.Saves-before!=(expected?1:0))throw new Exception("invalid score write "+id+mode);
                }
            }
            for(int id=0;id<7;id++){
                var g=new AltitudeGame{sport=id};g.LoadBest();
                if(id<5?(g.oldBest!=55+id||g.priorA!=g.oldBest/3||g.priorB!=g.priorA*2||g.priorExit!=id*9):g.oldBest!=0)throw new Exception("readback changed");
            }
            Console.WriteLine($"memory-only score boundary 7 IDs x 6 modes ok, saves={PlayerPrefs.Saves}, fields={PlayerPrefs.Records.Count}");
        }
        static void Synthetic(){
            var g=new AltitudeGame{sport=1,course=new MockCourse()};
            g.tick=119;
            foreach(int n in new[]{1,2,3,0}){
               g.tick+=120;g.course.Next=n;g.course.Hit=.25f;g.SportStep();
               Console.WriteLine($"mock course sector={n} split1={g.splitA:F4} split2={g.splitB:F4} cumulative_hits={g.hitCount}");
            }
#if BRAKES
            if(g.sectors.Count!=2||g.splitA!=2||MathF.Abs(g.splitB-3.008333f)>.00001f)
                throw new Exception("later mock gate clobbered times");
#endif
            Keyboard.current=new Keyboard();Keyboard.current.downArrowKey.isPressed=true;
            foreach(int id in new[]{1,2,3,4}){
                g.sport=id;var a=g.ReadAxes();
#if BRAKES
                if(a.Pitch!=1||a.Brake!=0||a.Gas!=0)throw new Exception("down triggered pedal");
#endif
                Console.WriteLine($"mock sport={id} key=down pitch={a.Pitch} brake={a.Brake} gas={a.Gas}");
            }
            Keyboard.current=new Keyboard();Keyboard.current.spaceKey.isPressed=true;
            g.sport=4;var space=g.ReadAxes();
            Console.WriteLine($"mock sport=4 key=space throttle={space.Gas} brake={space.Brake}");
#if BRAKES
            if(space.Gas!=1||space.Brake!=0)throw new Exception("wrong chute trigger");
            Keyboard.current=new Keyboard();Keyboard.current.wKey.isPressed=true;
            if(g.ReadAxes().Gas!=0)throw new Exception("W incorrectly deploys chute");
            Console.WriteLine("mock sport=4 key=W does not deploy chute");
#endif
        }
#if BRAKES
        static void Penalties(){
            PlayerPrefs.Records.Clear();PlayerPrefs.Records["best.2.0"]=60;
            var g=new AltitudeGame();
            g.LoadBest();
            if(g.oldBest!=0)throw new Exception("legacy score compared against penalised time");
            g.elapsed=70;g.hitCount=1;g.SaveBest();
            g.LoadBest();
            if(g.oldBest!=71)throw new Exception("penalty missing in best");
            g.elapsed=69;g.hitCount=3;
            if(g.NewRecord)throw new Exception("worse adjusted time won");
            g.SaveBest();g.LoadBest();
            if(g.oldBest!=71)throw new Exception("overwrote better adjusted time");
            g.elapsed=70.5f;g.hitCount=0;g.SaveBest();g.LoadBest();
            if(g.oldBest!=70.5f||PlayerPrefs.Records["best.2.0"]!=60)
                throw new Exception("preservation or clean result failed");
            for(int id=0;id<7;id++)
                foreach(bool timed in new[]{false,true}){
                    g.sport=id;g.playingForTime=timed;g.hitCount=4;
                    if(g.Penalty!=(id==0&&timed?4:0))throw new Exception("penalty leaked to other activity");
                }
            Console.WriteLine("memory-only adjusted rankings, free/time trial scope and retained original best.2.0 verified");
            var h=new AltitudeGame();
            Keyboard.current=new Keyboard();
            Keyboard.current.dKey.isPressed=true;Keyboard.current.wKey.isPressed=true;
            for(int i=0;i<8*120;i++)h.Step();
            if(h.hitCount!=1)throw new Exception("unexpected initial hit count");
            h.ResetCar();
            Drive(h,EchoRoute.FirstSplit);
            if(h.splitA!=h.elapsed+h.hitCount||h.splitA-h.elapsed<.9999f)
                throw new Exception("early hit missing from first split");
            float first=h.splitA;
            Drive(h,EchoRoute.SecondSplit);
            if(h.splitB!=h.elapsed+h.hitCount||h.splitA!=first)
                throw new Exception("incorrect penalty propagation");
            Console.WriteLine($"forced early impact raw_s={h.elapsed:F4} score_s={h.Score:F4} A_s={first:F4} B_s={h.splitB:F4} hits={h.hitCount}");
            h.Restart(false);
            if(h.Score!=0||h.Penalty!=0||h.resets!=0)throw new Exception("penalty carried into retry");
        }
        static void Wall(string file){
            PlayerPrefs.Records.Clear();
            foreach(int group in new[]{2,3,4}){
                var h=new AltitudeGame();
                h.LoadBest();
                Keyboard.current=new Keyboard();var k=Keyboard.current;
                int expectedHits=group==2?0:2;
                float maxDiff=0,maxX=0,maxV=0,maxA=0;
                foreach(string ln in File.ReadLines(file)){
                    if(!ln.StartsWith(group+",",StringComparison.Ordinal))continue;
                    var x=ln.Split(',');
                    if(h.tick!=int.Parse(x[1])||h.state!=ScreenState.Play)throw new Exception("early finish or missing tick");
                    k.aKey.isPressed=x[3]=="-1";k.dKey.isPressed=x[3]=="1";
                    k.wKey.isPressed=x[4]=="1";k.sKey.isPressed=x[5]=="1";
                    h.Step();
                    maxDiff=MathF.Max(maxDiff,MathF.Abs(h.car.S-float.Parse(x[8])));
                    maxX=MathF.Max(maxX,MathF.Abs(h.car.Offset-float.Parse(x[9])));
                    maxV=MathF.Max(maxV,MathF.Abs(h.car.Speed-float.Parse(x[10])));
                    maxA=MathF.Max(maxA,MathF.Abs(h.car.AppliedSteer-float.Parse(x[7])));
                    if(h.car.Impact>.04) Console.WriteLine($"keys {group} impact_tick={h.tick-1} s_m={h.car.S:F3} score_s={h.Score:F6}");
                }
                Console.WriteLine($"raw verification group={group} state={h.state} hits={h.hitCount} splits={h.splitA:R},{h.splitB:R} score={h.Score:R} expectedScore={h.elapsed+expectedHits:R} n={h.sectors.Count} maxDistanceError={maxDiff:R}");
                if(h.state!=ScreenState.Result||h.hitCount!=expectedHits||h.splitA!=3000*Dt||
                   h.splitB!=6462*Dt||maxX>.0005f||maxV>.0005f||maxA>.0001f||h.Score!=h.elapsed+expectedHits||h.sectors.Count!=2||maxDiff>.0005f)
                    throw new Exception("digital physics or timing mismatch");
                float best=PlayerPrefs.GetFloat(h.ScoreID,0);
                if(MathF.Abs(best-81.15f)>.0001f)throw new Exception("slower penalized run displaced clean best");
                Console.WriteLine($"keys {group} steps={h.tick} hits={h.hitCount} raw_s={h.elapsed:F6} score_s={h.Score:F6} A_s={h.splitA:F4} B_s={h.splitB:F4} best_s={best:F4} max_distance_error_m={maxDiff:F7} max_offset_m={maxX:F7} max_speed_mps={maxV:F7} max_axis={maxA:F7}");
            }
        }
#endif
        public static void Main(string[] args){
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            try {
            Gates();Scores();Synthetic();
#if BRAKES
            Penalties();
            if(args.Length!=0)Wall(args[0]);
#endif
            } catch(Exception e){ Console.WriteLine(e);Environment.ExitCode=1; }
        }
    }
}
