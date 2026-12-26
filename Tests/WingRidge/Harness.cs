using System;
using System.IO;
using System.Diagnostics;
using UnityEngine;
using static Altitude.StoneLine;
using static UnityEngine.Mathf;
namespace Altitude
{
    static partial class Probe
    {
        // Feed Assist() once, then run player Step() with these controls on
        // another instance whose command-line branch disagrees with the replay.
        static void StageTrials()
        {
            using var shots=CSV("adapter","advanced,keys,via,ticks,time,radius,sink,peak,gates,misses,attempts,warps,pulled,opened,branch,minGorge,minBridge,stickChanges,pullBegin,maxSet,pilotMs");
            int matched=0,tests=0;
            foreach(bool keys in new[]{false,true})foreach(bool advanced in new[]{false,true})
            foreach(string via in advanced?new[]{"east","west","sprint","dive","held","wait"}:new[]{"gates","outside"}){
                tests++;
                var world=new Highlands{Flight=field};
                var s=new Studio();
                var log=new RunEvidence();
                var replay=new RunEvidence();
                RunEvidence.Keys=keys;
                RunEvidence.Branch=via;
                AeroSport Spawn(RunEvidence l)=>advanced?new RidgeWingsuit(s,world,l):new Wingsuit(s,world,l);
                var ride=Spawn(log);
                RunEvidence.Branch="dive";
                var player=Spawn(replay);
                ride.Timed=player.Timed=true;
                ride.Reset(false);player.Reset(false);
                int tick=0,attempts=0,pull=-1,last=0,presets=0,combos=0,burst=0,longest=0;
                float room=999,span=999;
                float sink=0;
                Axes previous=default;
                bool normal=advanced&&(via=="east"||via=="west"||via=="sprint");
                var sw=new Stopwatch();
                while(tick<120*157&&!ride.Finished){
                    sw.Start();var a=ride.Assist();sw.Stop();
                    if(normal&&keys){
                        if(a.Turn!=previous.Turn||a.Gas!=previous.Gas||a.Brake!=previous.Brake||a.Pitch!=previous.Pitch){
                            Require(tick==0||tick-last>=12,"key hold");last=tick;combos++;
                        }
                        Require(a.Turn==(int)a.Turn&&a.Pitch==(int)a.Pitch&&a.Gas==(int)a.Gas&&a.Brake==(int)a.Brake,"non-discrete");
                    }
                    if(a.Gas>0&&pull<0)pull=tick;
                    if(a.Turn!=0&&a.Turn*previous.Turn>=0)burst++;else burst=0;
                    longest=Math.Max(longest,burst);previous=a;
                    sink=-log.velocity.y;
                    int before=ride.Sector;
                    ride.Step(dt,a,tick);
                    player.Step(dt,a,tick);
                    tick++;
                    Require((log.pos-replay.pos).sqrMagnitude==0&&log.room==replay.room&&log.flags==replay.flags&&
                        ride.Finished==player.Finished&&ride.Misses==player.Misses&&ride.Failure==player.Failure,"pilot leaked into controls");
                    matched++;
                    if(before<ride.Sector)presets++;
                    if(log.pos.z<1100&&log.pos.z>5)room=Min(room,log.room);
                    if(Abs(log.pos.z)<8.5f)span=Min(span,log.room);
                    if(ride is RidgeWingsuit active){
                        var r=active.Route;
                        if(r.Junction)Require(Vector3.Distance(active.Beacon,active.Alternate)>200,"both shore markers");
                        if(tick%15==0){
                            _=active.Hint;
                            Require(active.Status!=null&&active.Width>0&&active.HalfHeight>0,"HUD");
                        }
                    }
                    if(ride.Failure!=null){
                        attempts++;
                        if(attempts>2)throw new Exception($"repeated faults {via} {ride.Failure}");
                        ride.Reset(true);player.Reset(true);
                        ride.Clear();player.Clear();
                    }
                }
                Require(ride.Finished&&log.warps==attempts&&presets==2&&log.races==attempts,"rescue or finish");
                Require(log.pulled==1&&log.opened==1&&log.gates==(advanced?5:3),"deploy or gate count");
                Require(ride.Misses==(via=="outside"?2:0),"unexpected miss");
                Require(attempts==((normal||!advanced)?0:1),"fault count");
                if(!advanced){
                    var former=Legacy.Fly(via=="gates"?new Legacy.Plan(0,0):new Legacy.Plan(194,112,54,18),keys);
                    Require(Abs(former.time-tick*dt)<.001f&&Abs(former.radius-ride.Metric)<.001f,"baseline mismatch");
                }
                string side=ride is RidgeWingsuit line?(line.Route.West?"west":"east"):"main";
                if(normal){
                    Require(side==(via=="east"?"east":"west"),"pilot branch");
                    Require(tick*dt>=90&&tick*dt<=120&&room>60&&span>80&&ride.Metric<10,"pilot envelope");
                }
                shots.WriteLine($"{advanced},{keys},{via},{tick},{tick*dt:F3},{ride.Metric:F3},{sink:F3},{log.peak:F2},{log.gates},{ride.Misses},{attempts},{log.warps},{log.pulled},{log.opened},{side},{room:F2},{span:F2},{combos},{pull},{longest},{sw.Elapsed.TotalMilliseconds:F3}");
                ride.Reset(false);ride.Clear();
                Require(!ride.Finished&&ride.Sector==0&&ride.Misses==0&&ride.Failure==null,"restart");
            }
            Console.WriteLine($"AeroSport {tests} runs. Player Step reproduced {matched} ticks from input only.");
        }
        static void GeometryTrials()
        {
            var c=new RidgeCourse();
            int samples=0;
            foreach(var g in new[]{c.Marks[0],c.Marks[1],c.Marks[2],c.WestGate,c.Marks[3],c.Marks[4]}){
                for(int i=-8;i<=8;i++)for(int j=-4;j<=4;j++){
                    var p=g.Centre+g.Right*g.Width*(i/8f);
                    p.y=Lerp(g.Floor,g.Ceiling,(j+4)/8f);
                    float clearance=Min(AirTrack.BridgeMargin(p,.96f),p.y-field.Height(p.x,p.z)-.96f);
                    Require(clearance>0,"goal behind an obstacle");
                    var a=p-g.Forward*.221f;var b=p+g.Forward*.481f;
                    Require(g.Cross(a,b,out var cut)&&Vector3.Distance(cut,p)<.002f,"forward sweep");
                    Require(!g.Cross(b,a,out _)&&!g.Cross(b,b,out _)&&!g.Cross(a,a,out _),"wrong crossing");
                    samples++;
                }
            }
            var first=c.Marks[0];var s=first.Centre;var f=first.Forward;
            c.Cross(s+f,s-f);Require(c.Next==0,"wrong way");
            c.Cross(s,s+f);Require(c.Next==0,"on plane");
            c.Cross(s-f,s+f);Require(c.Next==1&&c.Core==1,"first");
            c.Cross(s-f,s+f);Require(c.Next==1&&c.Core==1,"repeat");
            c.Reset(false);s=first.Centre+first.Right*(first.Width+3);
            c.Cross(s-f,s+f);Require(c.Next==1&&c.Misses==1&&c.Failure==null,"off-centre");
            c.Reset(true);Require(c.Next==1&&c.Misses==1&&c.Core==0,"remember miss");
            c.Reset(false);s=first.Centre+first.Right*(first.Width+48);
            c.Cross(s-f,s+f);Require(c.Next==0&&c.Core==0&&c.Failure!=null,"out");
            c.Reset(false);var second=c.Marks[1];
            c.Cross(second.Centre-second.Forward,second.Centre+second.Forward);
            Require(c.Next==0&&!c.Unlocked,"skip");
            Console.WriteLine($"Gate faces {samples}. Reverse, repeat, reset, miss, order and invalid crossing verified.");
        }
    }
}
