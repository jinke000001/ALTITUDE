using System;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;
namespace Altitude
{
    static partial class Probe
    {
        // A deliberately rough controller: sample the desired heading and pitch
        // infrequently, then either press a key, return to neutral, or use one
        // of five levels. No fractional key pulse accumulator and no route edits.
        static void Coarse()
        {
            using var tab=CSV("coarse","keys,west,period,latency,launch,dead,ticks,changes,passed,wide,status,time,radius,sink");
            int n=0,done=0,clean=0,perfect=0;
            var route=new RidgeCourse();
            foreach(bool west in new[]{false,true})foreach(bool keys in new[]{false,true})
            foreach(int step in new[]{18,24,30,36,48})
            foreach(int latency in new[]{0,12,24})
            foreach(float dead in new[]{.22f,.37f})foreach(int grace in new[]{0,360}){
                route.Reset(false);
                var pilot=new RidgePilot{West=west};
                pilot.Reset(route);
                int tick=0,changes=0;
                Action cmd=default;
                var hold=new Action[latency+1];
                float Quant(float v){
                    if(Abs(v)<dead)return 0;
                    int sign=v<0?-1:1;
                    return keys?sign:Abs(v)>.74f?sign:sign*.5f;
                }
                while(tick<120*130&&route.Failure==null&&!route.Suit.Finished){
                    if(tick>=grace&&(tick-grace)%step==0){
                        pilot.Read(route,false,out var t,out var p,out var g,out var b);
                        var next=new Action(Quant(t),Quant(p),g,Quant(b));
                        if(next!=cmd)changes++;
                        cmd=next;
                    }
                    hold[tick%hold.Length]=cmd;
                    var a=hold[(tick+1)%hold.Length];
                    route.Step(dt,a.turn,a.pitch,a.push,a.stop,keys,field);tick++;
                }
                bool good=route.Suit.Landed;
                n++;if(good)done++;
                if(good&&route.Misses==0)clean++;
                if(good&&route.Misses==0&&route.RangeToPad<10)perfect++;
                tab.WriteLine($"{keys},{west},{step},{latency},{grace},{dead:F2},{tick},{changes},{route.Next},{route.Misses},{route.Failure??(good?"landed":"timeout")},{tick*dt:F3},{route.RangeToPad:F2},{route.Suit.TouchSink:F2}");
            }
            if(done<n||clean<228)throw new Exception("degraded coarse controls");
            Console.WriteLine($"Coarse input {done}/{n} land, {clean} clean, {perfect} within 10m.");
        }
    }
}
