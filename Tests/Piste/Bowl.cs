// Exercise the actual controller at 120 Hz with a disabled renderer. No Unity,
// user, frame-presentation, physical-phone or device performance claim.
using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using static System.MathF;
using UnityEngine;

namespace Altitude
{
    public class Studio {}
    public class Highlands { public readonly Highlands land; public readonly SnowBowl Snow=new(); public Highlands(){land=this;} }
    public struct Axes {public float Turn,Pitch,Gas,Brake;public bool Keys,Clear;}
    public class RunEvidence {
        public static string Branch;
        public static string Arg(string name,string fallback)=>name=="-altBranch"?Branch??fallback:fallback;
        public List<string> events=new();
        public void Event(string tag,string text)=>events.Add(tag+" "+text);
    }
    public abstract class Discipline {
        protected object actor;
        protected RunEvidence proof;
        public float Distance,Offset,Speed,Applied,Metric,Hit;
        public bool Finished;
        public int Sector;
        public string Notice;
        protected Discipline(Studio s,Highlands h,RunEvidence log,bool survey){proof=log;}
        public virtual string MetricTitle=>null;
        public virtual string MetricText=>null;
        public virtual string FinalSection=>null;
        public virtual string Hint=>null;
        public virtual string MetricUnit=>null;
        public virtual string SplitName(int n)=>null;
        public abstract void Reset(bool rescue);
        public abstract void Clear();
        public abstract Axes Assist();
        public abstract void Step(float dt,Axes a,int tick);
        public abstract void Place(float dt,bool snap,float menu,float after,bool active);
        protected void SetCamera(Vector3 eye,Vector3 target,float fov,float roll){}
    }
    public class SkiView {
        public static int strikes,lands;
        public static float peak;
        public SkiView(Studio s,object parent,SnowBowl bowl){}
        public void Reset(){strikes=lands=0;peak=0;}
        public void Land(float hardness){lands++;}
        public void Strike(float amount,float sign){strikes++;}
        public void Render(SkiRun run,float dt,bool snap,float menu,float after,bool active,
                           out Vector3 eye,out Vector3 target,out float fov,out float roll) {
            peak=Max(peak,run.Lift);eye=target=default;fov=roll=0;
        }
    }
    static class Bowl {
        static int errors,checks;
        static readonly Highlands valley=new();
        static readonly SnowBowl p=valley.Snow;
        static string dst;
        static void Check(bool ok,string reason) {
            checks++;if(!ok)errors++;
            Console.WriteLine($"{(ok?"PASS":"FAIL")} {reason}");
        }
        static void Terrain(){
            var start=p.At(0);var end=p.At(p.Length);
            Check((start-new Vector3(-685,583,1765)).magnitude<.01f,"origin");
            Check((end-new Vector3(-501,262,666)).magnitude<.02f,$"finish {end.x:F2},{end.y:F2},{end.z:F2}");
            float plan=0,full=0,gradeMin=1,gradeMax=0,err=0,worst=0,minClear=500;
            int planted=0;
            var prev=p.At(0);
            using var path=new StreamWriter(Path.Combine(dst,"course.csv"));
            path.WriteLine("s,x,y,z,right_x,right_z,grade,track,gate");
            for(int n=0;n<=1150*4;n++) {
                float s=n*.25f;var v=p.At(s);var r=p.Right(s);
                var d=v-prev;prev=v;full+=d.magnitude;d.y=0;plan+=d.magnitude;
                gradeMin=Min(gradeMin,p.Grade(s));gradeMax=Max(gradeMax,p.Grade(s));
                if(n>0&&s<1150)
                    err=Max(err,Abs((p.At(s-.05f).y-p.At(s+.05f).y)*10-p.Grade(s)));
                if(n%4==0){
                    int gate=0;for(int g=0;g<p.GateCount;g++)if(s==p.Gate(g))gate=g+1;
                    path.WriteLine($"{s},{v.x:F5},{v.y:F5},{v.z:F5},{r.x:F6},{r.z:F6},{p.Grade(s):F5},{p.Track(s):F5},{gate}");
                }
                for(int k=-25;k<=25;k+=5){
                    var pos=p.At(s,k);
                    if(!p.OnPiste(pos.x,pos.z))planted++;
                    float h=p.Ground(pos.x,pos.z,644);
                    worst=Max(worst,Abs(h+1.06f-pos.y));
                    float x0=Floor(pos.x/5)*5,z0=Floor(pos.z/5)*5;
                    float at(float x,float z)=>p.Ground(x,z,644);
                    float y=Mathf.Lerp(Mathf.Lerp(at(x0,z0),at(x0+5,z0),(pos.x-x0)/5),
                                       Mathf.Lerp(at(x0,z0+5),at(x0+5,z0+5),(pos.x-x0)/5),(pos.z-z0)/5);
                    minClear=Min(minClear,pos.y-y);
                }
            }
            Check(Abs(plan-1150)<.05f,$"horizontal length {plan:F3}, surface centre line {full:F2}");
            Check(gradeMin>.14f&&gradeMax<.48f&&err<.003f,$"slope {gradeMin:F4}..{gradeMax:F4}, derivative max error {err:F6}");
            Check(worst<.01f&&planted==0,$"underlay projection error {worst:F5} m; unexpected tree cells {planted}");
            Check(minClear>.05f,$"minimum 5m bilinear bed clearance {minClear:F4} m");
            Check(p.Ground(-501,636,253)==253&&p.Ground(0,900,1)==1&&p.Ground(-765,120,344)==344,"station, road and valley outside snow cut");
        }
        static int Run(string mode,int delay=0) {
            RunEvidence.Branch=mode=="wide"?"wide":"groove";
            var log=new RunEvidence();
            var race=new Skiing(new Studio(),valley,log,false);
            race.Reset(false);
            var queue=new Axes[delay+1];
            float speed=0,maxX=0;
            bool rescued=false,resetOK=true;
            int tick=0,sector=0,hits=0;
            var traces=new StringBuilder();
            traces.AppendLine("tick,s,x,speed,steer,gas,brake,pitch,edge,inner,hit,sector");
            for(;tick<13200&&!race.Finished;tick++){
                if(mode=="rescue"&&!rescued&&race.Distance>534){
                    float last=race.Distance,tight=race.Metric;
                    int split=race.Sector;
                    race.Reset(true);rescued=true;
                    resetOK=race.Speed==0&&race.Applied==0&&race.Hit==0&&race.Metric==tight&&race.Sector==split
                      &&race.Distance<=last&&last-race.Distance<=11.01f;
                }
                var a=race.Assist();
                if(mode=="coast")a=default;
                if(mode=="tuck")a=new Axes{Gas=1};
                if(mode=="right")a=new Axes{Turn=tick<300?0:1,Gas=1};
                if(mode=="keys"){a.Turn=Abs(a.Turn)<.105f?0:Sign(a.Turn);a.Keys=true;}
                if(mode=="stop"&&tick>500&&tick<855)a=new Axes{Brake=1};
                queue[tick%queue.Length]=a;
                a=queue[(tick+1)%queue.Length];
                float from=race.Distance;
                race.Step(1f/120,a,tick);race.Place(1f/120,false,-1,0,true);
                if(!float.IsFinite(race.Distance+race.Speed+race.Applied+race.Offset+race.Metric)||
                   race.Distance<from||race.Speed<0||Abs(race.Offset)>25.001f)throw new InvalidDataException("nonfinite or illegal state");
                if(race.Hit>.04f)hits++;
                if(race.Sector!=sector){
                    Check(race.Sector==sector+1&&race.Distance>=p.Gate((sector+1)*5-1),$"{mode}:{delay} split {race.Sector} at {(tick+1)/120f:F3}s");
                    sector=race.Sector;
                }
                if(tick%6==0)traces.AppendLine($"{tick},{race.Distance:F4},{race.Offset:F4},{race.Speed:F3},{a.Turn:F4},{a.Gas},{a.Brake},{a.Pitch},{race.Applied:F4},{race.Metric},{race.Hit:F3},{race.Sector}");
                speed=Max(speed,race.Speed);maxX=Max(maxX,Abs(race.Offset));
            }
            string id=mode+"-"+delay;
            File.WriteAllText(Path.Combine(dst,id+".csv"),traces.ToString());
            File.WriteAllLines(Path.Combine(dst,id+".log"),log.events);
            var gates=log.events.FindAll(x=>x.StartsWith("ski-gate"));
            Console.WriteLine($"{id,-12} {tick/120f:F3}s, peak {speed*3.6f:F1}km/h maxOffset {maxX:F2} inner {race.Metric}/15 hits {hits} jumps {SkiView.lands} height {SkiView.peak:F2}m");
            Check(race.Finished&&gates.Count==15&&race.Sector==2&&race.Distance==p.Length&&resetOK,id+" finish, 15 crossings exactly once, splits and reset");
            int inside=gates.FindAll(x=>x.EndsWith("inside=True")).Count;
            Check(inside==race.Passed&&race.Passed+race.Misses==15&&Skiing.Extra==1.5f,id+" passed + missed = 15, timed penalty = 1.5s per miss");
            if(mode=="pilot"||mode=="wide")Check(race.Misses==0,id+" no time penalty");
            if(mode=="tuck")Check(race.Misses==11&&race.Misses*Skiing.Extra==16.5f,id+" straight-line misses and expected penalty");
            if(mode=="pilot")Check(race.Metric>=14&&hits==0&&SkiView.lands is >=1 and <=3,id+" inner line, controlled jumps");
            if(mode=="wide")Check(gates.TrueForAll(x=>Abs(float.Parse(x.Split("offset=")[1].Split(' ')[0]))<=5.5)&&hits==0,id+" safe line inside flags");
            if(mode=="coast")Check(race.Metric==0&&maxX==0,id+" no steering assistance or inner points");
            if(mode=="right")Check(hits>=1&&hits<100,id+" shoulder or pole feedback without prolonged impacts");
            race.Reset(false);
            Check(race.Distance==0&&race.Offset==0&&race.Speed==0&&race.Metric==0&&race.Sector==0&&!race.Finished&&race.Hit==0,id+" full retry");
            return tick;
        }
        public static int Main(string[] args) {
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;dst=args[0];
            Console.WriteLine("Standalone .NET 120 Hz controller simulation with capture-only presentation. No Unity or hardware measurements.");
            Terrain();
            int pro=Run("pilot"),safe=Run("wide"),straight=Run("tuck"),coast=Run("coast");
            Check(pro<straight&&pro<safe&&safe<coast+120*6,"fast line beats straight tuck and safe line");
            Run("pilot",8);Run("pilot",12);Run("wide",10);Run("right");Run("stop");Run("keys");Run("rescue");
            Console.WriteLine($"{checks-errors}/{checks} passed, {errors} failed");
            return errors==0?0:1;
        }
    }
}
