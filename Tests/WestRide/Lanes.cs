using UnityEngine;
using Altitude;
using System;
using System.IO;
using System.Diagnostics;
using static UnityEngine.Mathf;
using static System.Console;

partial class Probe
{
    static void Lane(bool delay)
    {
        var path=PathLong;
        var sw=new Stopwatch();
        using var runs=CSV("routes","mask,keys,lag,period,reset,finished,correct,choice,hit,clean,jump,max,steps,time,ms,newBytes");
        int count=0,passed=0,missed=0,bangs=0;
        foreach(int lag in (delay?new[]{0,12,24}:new[]{0}))
        foreach(bool keys in new[]{false,true})for(int mask=0;mask<8;mask++){
            var bike=new BikeMotion(path);
            int tick=0,hit=0,clean=0,jumps=0,n=0,choices=0,resets=0;
            float turn=0,tuck=0,brake=0,lean=0;
            var queue=new (float t,float p,float b,float y)[lag+1];
            int period=keys?12:(lag==0?1:10);
            long before=GC.GetAllocatedBytesForCurrentThread();
            sw.Restart();
            float dt=1f/120;
            for(;tick<120*600&&bike.S<path.Length;tick++){
                if(tick%period==0)BikePilot.Read(bike,path,(mask&(1<<n))!=0,out turn,out tuck,out brake,out lean,keys);
                queue[tick%queue.Length]=(turn,tuck,brake,lean);
                var a=queue[(tick+1)%queue.Length];
                float prev=bike.S,decision=path.Decision(prev);
                bike.Step(dt,a.t,a.p,a.b,a.y,keys);
                if(prev<decision&&bike.S>=decision){
                    if(bike.Wood)choices|=1<<n;
                    n++;
                }
                if(bike.Impact>.01f)hit++;
                if(bike.LastJump>.6f){jumps++;if(bike.Clean)clean++;}
                if(lag==12&&mask%2==1&&resets<n&&bike.S-decision>30&&bike.S-decision<42){
                    var wood=bike.Wood;float d=bike.S;
                    bike.Reset(true);
                    Require(wood==bike.Wood&&bike.S<=d&&bike.S>decision&&bike.Speed<=5.4f,"rescue");
                    resets++;
                }
            }
            sw.Stop();
            long alloc=GC.GetAllocatedBytesForCurrentThread()-before;
            bool completed=bike.S>=path.Length;
            count++;
            if(completed)passed++;
            if(n!=3||choices!=mask)missed++;
            bangs+=hit;
            Require(lag!=12||mask%2==0||resets==3,"missing in-branch rescue");
            runs.WriteLine($"{mask},{keys},{lag},{period},{resets},{completed},{n==3&&choices==mask},{choices},{hit},{clean},{jumps},{bike.Longest:F2},{tick},{tick*dt:F3},{sw.Elapsed.TotalMilliseconds:F2},{alloc}");
        }
        WriteLine($"Choices {passed}/{count} finish, wrong forks {missed}, collisions {bangs}.");
        Require(passed==count&&missed==0&&bangs==0,"late controls or wrong route");
    }
}
