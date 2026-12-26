using System;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;
namespace Altitude
{
    static partial class Bench
    {
        static void WindTape(string folder)
        {
            var race=new NorthRace(new NorthPiste(new SnowBowl()));race.Reset();
            int count=0,tuck=0,brakes=0,edges=0;float maxS=0,maxX=0,maxV=0,old=0;
            using var w=Csv("wind-tape","n,s,offset,speed,tick,post,side");
            foreach(var line in File.ReadLines(Path.Combine(folder,"axes.csv"))){
                if(line.StartsWith("run,"))continue;
                var c=line.Split(',');
                float F(int n)=>float.Parse(c[n]);
                if(F(14)>0)race.Skis.ClearInput();
                if(F(4)>.95f)tuck++;if(F(5)>.01f)brakes++;if(old*F(3)<0)edges++;old=F(3);
                int before=race.Next;
                race.Step(F(3),F(6),F(4),F(5),F(12)>0);count++;
                maxS=Max(maxS,Abs(race.Distance-F(8)));
                maxX=Max(maxX,Abs(race.Skis.Offset-F(9)));
                maxV=Max(maxV,Abs(race.Skis.Speed-F(10)));
                if(before!=race.Next)
                    w.WriteLine($"{race.Next},{race.Distance:F3},{race.Deviation:F4},{race.Skis.Speed:F3},{count},{race.LastPost},{race.LastShelf}");
            }
            Require(count==30193&&race.Tight==83&&maxS<.002f&&maxX<.002f&&maxV<.002f,"wind tape divergence");
            Console.WriteLine($"Wind 0.1.40 ticks {count} push {tuck}, useBrake {brakes}, directionChanges {edges}. end {race.Distance:F3}, {race.Passed}/{race.Next} tight {race.Tight}. max errors {maxS:F6}/{maxX:F6}/{maxV:F6}.");
        }
        static void Edges()
        {
            using var tab=Csv("snow","long,mode,keys,outer,period,lag,finish,gates,tight,missed,posts,side,hit,elapsed,adjusted,changes,tuck,brake,turns,pitchpeak,maxspeed,air");
            using var track=Csv("ski-split","long,mode,keys,outer,period,lag,gate,deviation,speed,post,wide,side,planned");
            foreach(bool lon in new[]{false,true}){
                var snow=new NorthPiste(new SnowBowl(),lon);
                foreach(string mode in new[]{"race","coast","hold","lean","relax","learn","new","wide","landing","release","press"})
                foreach(bool key in new[]{false,true})
                foreach(bool outer in lon?new[]{false,true}:new[]{false})
                foreach(int span in new[]{12,20,30})
                foreach(int lag in new[]{0,12,24}){
                    var r=new NorthRace(snow);r.Reset();
                    var q=new (float t,float p,float g,float b)[lag+1];
                    int tick=0,moves=0,hit=0,turns=0,air=0,tuck=0,brake=0;
                    float t=0,p=0,g=0,b=0,peak=0,angle=0,last=0;
                    while(!r.Finished&&tick<120*(lon?680:150)){
                        if(tick%span==0){
                            var old=(t,p,g,b);
                            NorthPilot.Read(r,key,outer,mode=="wide",out t,out g,out b);
                            if(mode=="learn"||mode=="new"){
                                // Read only the current gate and recent lateral drift.
                                float x=r.Next<snow.GateCount?snow.Lane(r.Next,outer):0;
                                float s=r.Next<snow.GateCount?snow.Gate(r.Next):snow.Length;
                                float lateral=r.Skis.Speed*Sin(r.Skis.Heading+r.Skis.Slip);
                                float err=x-r.Skis.Offset-lateral*(mode=="learn"?.62f:.30f);
                                float request=err/Max(10,s-r.Distance)*1.59f;
                                t=key?(Abs(request)>.17f?Sign(request):0):Round(Clamp(request,-.67f,.67f)*6)/6;
                                g=mode=="learn"&&Abs(request)<.3f?1:0;
                                b=0;
                            }
                            if(mode=="coast")g=0;
                            if(mode=="hold")g=1;
                            if(mode=="lean"){g=0;p=-1;}
                            if(mode=="landing")g=r.Skis.Grounded||r.Skis.LiftSpeed>0?1:0;
                            if(mode=="release")g=r.Skis.Grounded?1:0;
                            if(mode=="press"){
                                p=Abs(t)>.3f?-1:0;
                                g=r.Skis.Grounded?1:0;
                            }
                            if(mode=="relax")g=Abs(t)>.20f?0:1;
                            if(old!=(t,p,g,b))moves++;
                            if(t*last<0)turns++;if(t!=0)last=t;
                        }
                        q[tick%q.Length]=(t,p,g,b);
                        var a=q[(tick+1)%q.Length];if(a.g>.95f)tuck++;if(a.b>.1f)brake++;
                        int prev=r.Next;
                        r.Step(a.t,a.p,a.g,a.b,key);tick++;
                        if(!r.Skis.Grounded)air++;if(r.Graze>0)hit++;
                        angle=Max(angle,Abs(r.Skis.Slip)*Rad2Deg);peak=Max(peak,r.Skis.Speed);
                        if(prev!=r.Next)track.WriteLine($"{lon},{mode},{key},{outer},{span},{lag},{r.Next},{r.Deviation:F4},{r.Skis.Speed:F3},{r.LastPost},{r.LastInside},{r.LastShelf},{outer&&snow.Split(prev)}");
                    }
                    tab.WriteLine($"{lon},{mode},{key},{outer},{span},{lag},{r.Finished},{r.Passed},{r.Tight},{r.Misses},{r.Posts},{r.Shelf},{hit},{tick*dt:F3},{tick*dt+r.Misses*1.5f:F3},{moves},{(float)tuck/tick:F4},{(float)brake/tick:F4},{turns},{angle:F2},{peak:F2},{air}");
                }
            }
        }
    }
}
