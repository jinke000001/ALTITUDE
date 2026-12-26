using System;
using System.IO;
using System.Linq;
using UnityEngine;
using static UnityEngine.Mathf;
using static Altitude.StoneLine;
namespace Altitude
{
    static partial class Probe
    {
        static FlightSurface field;
        static string folder;
        static StreamWriter log,check;
        static int count;
        const float dt=1f/120;
        static StreamWriter CSV(string name,string header)
        {
            var w=File.CreateText(Path.Combine(folder,name+".csv"));
            w.WriteLine(header);return w;
        }
        static void Require(bool ok,string label){if(!ok)throw new Exception(label);}
        readonly record struct Action(float turn,float pitch,float push,float stop);
        readonly record struct Result(bool clean,bool passed,int next,string status,float t,float radius,float sink,float gap,float span,bool open,float peak,int resets);
        static Result Race(RidgeCourse race,string name,bool keys,int lag=0,int delay=0,int reset=-1,bool recording=true,int cadence=1)
        {
            count++;
            var suit=race.Suit;
            var pilot=new RidgePilot{West=name.StartsWith("wood")};
            race.Reset(false);pilot.Reset(race);
            int tick=0,unlocked=0,pulled=0,opened=0,rescues=0,stamps=0;
            float peak=0,near=999,span=999,bank=0;
            var queue=new Action[lag+1];
            Action input=default;
            using var trail=recording?CSV(name+(keys?"-keys":"-axes")+(lag!=0?"-"+lag:""),
                "tick,x,y,z,vx,vy,vz,bank,turn,pitch,push,brake,armed,hold,deploy,room,passed,core,range"):null;
            while(tick<150*120&&!suit.Finished&&race.Failure==null){
                int n=race.Next;
                if(rescues==0&&n==reset&&(n!=0||tick>=300)){
                    race.Reset(true);pilot.Reset(race);
                    Array.Clear(queue);input=default;rescues++;
                    Require(!suit.Armed&&race.Open==(n>2)&&suit.Hold==0,"unsafe reset");
                    Require(race.Next==n&&race.Misses>=0,"rescue count");
                    n=race.Next;unlocked=n==2?tick:0;
                }
                if(tick%cadence==0){
                    pilot.Read(race,keys,out float turn,out float pitch,out float gas,out float brake);
                    if(name=="held")gas=1;
                    if(name=="zero")turn=pitch=gas=brake=0;
                    if(name=="dive"&&n==1)pitch=-1;
                    if(name=="spin"&&suit.Canopy)turn=1;
                    if(name=="panic"&&suit.Canopy)brake=1;
                    if(name=="idle"&&suit.Canopy)turn=pitch=brake=0;
                    if(name=="short"&&race.Unlocked)gas=(tick-unlocked)%36<18?1:0;
                    if(name=="clear"&&race.Unlocked&&(tick-unlocked)==18)suit.Clear();
                    if(delay!=0&&race.Unlocked&&tick-unlocked<delay)gas=0;
                    input=new Action(turn,pitch,gas,brake);
                    if(keys)Require(turn==(int)turn&&pitch==(int)pitch&&gas==(int)gas&&brake==(int)brake,"fractional key");
                }
                queue[tick%queue.Length]=input;
                var applied=queue[(tick+1)%queue.Length];
                var prev=suit.Position;
                race.Step(dt,applied.turn,applied.pitch,applied.push,applied.stop,keys,field);
                var p=suit.Position;
                tick++;
                if(race.Next!=n){
                    Require(race.Next==n+1,"skip");
                    if(race.Next==2)unlocked=tick;
                    var g=n==2&&race.West?race.WestGate:race.Marks[n];var v=race.LastPoint;
                    check.WriteLine($"{count},{name},{keys},{lag},{rescues},{tick},{n+1},{v.x:F2},{v.y:F2},{v.z:F2},{g.Across(v):F2},{v.y-g.Centre.y:F2},{g.Inside(v)},{race.Room:F2}");
                    stamps++;
                }
                if(pulled==0&&race.Open)pulled=tick;
                if(opened==0&&suit.Canopy)opened=tick;
                if(Abs(p.z)<8.5f)span=Min(span,race.Room);
                if(p.z<1100&&p.z>5)near=Min(near,race.Room);
                peak=Max(peak,suit.Speed);
                bank=Max(bank,Abs(suit.Bank));
                Require(float.IsFinite(p.x+p.y+p.z+race.Room)&&suit.Speed<WingMotion.SpeedLimit+.001f&&
                    (suit.Finished||Vector3.Distance(p,prev)<.73f),"continuous");
                if(tick%6==0||n!=race.Next||suit.Finished||race.Failure!=null){
                    var v=suit.Velocity;
                    trail?.WriteLine($"{tick},{p.x:F3},{p.y:F3},{p.z:F3},{v.x:F3},{v.y:F3},{v.z:F3},{suit.Bank:F2},{applied.turn:F4},{applied.pitch:F4},{applied.push:F4},{applied.stop:F4},{suit.Armed},{suit.Hold:F3},{suit.Deploy:F3},{race.Room:F3},{race.Next},{race.Core},{race.RangeToPad:F3}");
                }
            }
            var status=race.Failure??(suit.Landed?"landed":"timeout");
            bool success=race.Final&&suit.Landed;
            bool negative=name is "held" or "zero" or "dive" or "spin" or "panic" or "idle" or "short";
            if(negative)Require(!success&&race.Failure!=null,"unexpected completion "+name);
            else if(delay<=480&&!name.StartsWith("outer")){
                Require(success&&race.Misses==0&&race.West==pilot.West,"end or fork "+name);
                if(reset>=0)Require(rescues==1,"missed reset "+name);
                if(reset<0)Require(pulled-unlocked>=23&&opened-pulled>=231,"early deployment");
            }
            if(name is "held" or "short")Require(!race.Open&&race.Next==2,"inherited throttle or short tap");
            if(delay>=720)Require(!success&&race.Next==2,"late opening");
            float time=tick*dt;
            log.WriteLine($"{count},{name},{keys},{lag},{delay},{rescues},{status},{race.Next},{race.Core},{stamps},{tick},{time:F3},{race.RangeToPad:F3},{suit.TouchSink:F2},{suit.TouchSpeed:F2},{suit.Bank:F2},{bank:F1},{near:F2},{span:F2},{peak:F2},{unlocked},{pulled},{opened}");
            if(recording)Console.WriteLine($"{name} {(keys?"K":"A")} {status} {race.Next}/{race.Core} t={time:F2} pad={race.RangeToPad:F1} sink={suit.TouchSink:F2} gap={near:F1} span={span:F1} pull={pulled} at {suit.Position.x:F0},{suit.Position.y:F0},{suit.Position.z:F0}");
            return new Result(success&&race.Misses==0,success,race.Next,status,time,race.RangeToPad,suit.TouchSink,near,span,race.Open,peak,rescues);
        }
        static void Main(string[] args)
        {
            System.Globalization.CultureInfo.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
            folder=args[1];Legacy.field=field=new FlightSurface(args[0]);
            using var record=CSV("attempts","id,case,keys,lag,delay,resets,status,passed,core,stamps,ticks,time,range,sink,speed,bank,maxBank,minRoom,span,peak,unlock,pull,open");
            using var checks=CSV("passes","id,case,keys,lag,rescues,tick,gate,x,y,z,side,vertical,inside,net");
            log=record;check=checks;
            if(args.Contains("view"))SightLines(args.Contains("sweep"));
            if(args.Contains("coarse"))Coarse();
            if(args.Contains("stage")){GeometryTrials();StageTrials();}
            var route=new RidgeCourse();
            foreach(bool k in new[]{false,true}){
                if(args.Contains("old"))foreach(var plan in new[]{new Legacy.Plan(0,0),new Legacy.Plan(194,112,54,18)}){
                    var r=Legacy.Fly(plan,k);
                    Console.WriteLine($"Original {k} {plan} {r.status} t={r.time:F2} s pad={r.radius:F2} gap={r.room:F2} bridge={r.road:F2} wide={r.misses}.");
                }
                Race(route,"challenge",k);
                Race(route,"wood",k);
                if(args.Contains("wood"))foreach(int lag in new[]{6,12,18,24}){
                    Race(route,"woodLate",k,lag,cadence:k?1:4);
                    Race(route,"woodPull",k,lag,delay:lag*20);
                }
                if(args.Contains("rescue"))for(int n=2;n<=5;n++)Race(route,"woodReset"+n,k,reset:n);
                if(args.Contains("lag"))foreach(int lag in new[]{6,12,18,24})Race(route,"late",k,lag,cadence:k?1:4);
                if(args.Contains("rescue"))for(int n=0;n<=5;n++)Race(route,"reset"+n,k,reset:n);
                if(args.Contains("misuse"))foreach(string s in new[]{"held","zero","dive","spin","panic","idle","short","clear"})Race(route,s,k);
                if(args.Contains("pull"))foreach(int d in new[]{48,96,144,192,240,360,480,540,600,660,720,840}){
                    Race(route,"pull"+d,k,delay:d,recording:false);
                    Race(route,"woodDelay"+d,k,delay:d,recording:false);
                }
            }
            if(args.Contains("branch")){
                for(int x=92;x<=197;x+=15)foreach(bool k in new[]{false,true}){
                    var prospect=new RidgeCourse(194,112,65,38,x,205,267,-20,184);
                    Race(prospect,"outer"+x,k);
                }
            }
            Console.WriteLine($"Raced {count} cases.");
        }
    }
}
