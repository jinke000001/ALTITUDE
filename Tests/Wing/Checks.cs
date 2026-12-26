using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using Altitude;
using static System.MathF;
static class Checks
{
    const float dt=1f/120f;
    static readonly Vector3 high=new(0,900,0), cruise=new(0,-14,37);
    static int failures;
    static StreamWriter log;
    static void Require(bool ok,string test)
    {
        if(!ok)failures++;
        log.WriteLine((ok?"ok   ":"FAIL ")+test);
    }
    public static int Run(string dir,string source)
    {
        using var output=new StreamWriter(Path.Combine(dir,"checks.log"));
        log=output;
        Replay(source);Release();Landing();Extreme(dir);Controls();
        Console.WriteLine($"Flight invariant failures {failures}");
        return failures==0?0:1;
    }
    static void Replay(string source)
    {
        var codes=new HashSet<string>{"straight","bank30","full30","bank-neg30","full-neg30","subtle-lean30","dive55","release55","flare55","modest-pull"};
        int ticks=0;
        float dx=0,dv=0,db=0;
        var b=new WingMotion();
        foreach(string line in File.ReadLines(source)){
            var d=line.Split(',');
            if(!codes.Contains(d[0])||d[1]!="120")continue;
            if(d[2]=="0")b.Reset(high,cruise);
            float F(int i)=>float.Parse(d[i]);
            b.Step(dt,F(10),F(11),0,0,false);
            dx=Max(dx,(b.Position-new Vector3(F(3),F(4),F(5))).magnitude);
            dv=Max(dv,Abs(b.Speed-F(6)));
            db=Max(db,Abs(b.Bank-F(9)));ticks++;
        }
        Require(ticks==14400&&dx<.001f&&dv<.0001f&&db<.0001f,$"upstream replay {ticks} max position={dx:R}, speed={dv:R}, bank={db:R}");
        b.Reset(high,default);
        b.Step(dt,0,0,0,0,false);
        Require(Abs(b.Velocity.y+9.81f*dt)<1e-5f,"exactly one gravity increment from rest");
    }
    static void Push(WingMotion b,int ticks,float gas,bool unlocked=true,float brake=0,float turn=0,float pitch=0){
        for(int i=0;i<ticks;i++)b.Step(dt,turn,pitch,gas,brake,unlocked);
    }
    static void Release()
    {
        var b=new WingMotion();b.Reset(high,cruise);
        Push(b,500,1,false);Push(b,240,1);
        Require(!b.Opening&&!b.Canopy&&!b.Armed&&b.Hold==0,"held through gate remains locked");
        Push(b,2,0);Push(b,55,1);
        Require(!b.Armed&&!b.Opening&&b.Hold==0,"two-frame gap cannot arm");
        Push(b,3,0);
        Require(b.Armed,"three neutral packets arm");
        Push(b,21,1);
        Require(!b.Opening&&b.Hold>0&&b.Hold<1,"175 ms short press");
        Push(b,1,.1f);Push(b,7,1);Push(b,5,.3f);
        Require(b.Armed&&b.Hold==0,"interrupted press lost accumulated hold");
        Push(b,20,1);b.Clear();Push(b,50,1);
        Require(!b.Armed&&b.Hold==0,"clear requires new release");
        Push(b,3,0);Push(b,20,1);Push(b,1,1,false);Push(b,50,1);
        Require(!b.Armed&&b.Hold==0,"gate withdrawal cancels press");
        Push(b,3,0);Push(b,20,1);Push(b,1,float.NaN);Push(b,55,1);
        Require(!b.Armed&&!b.Opening,"invalid gas cancels press");
        Push(b,3,0);Push(b,1,.8f);Push(b,21,.55f);
        Require(b.Opening&&b.Hold==1&&!b.Armed,"183 ms hold and down-edge hysteresis");
        int ticks=1;float prev=b.Deploy,peak=0;
        while(!b.Canopy&&ticks<600){
            var v=b.Velocity;
            if(ticks==30)b.Clear();
            Push(b,1,(ticks/13)%2,false);
            if(b.Deploy<prev)Require(false,"deployment reversed");
            peak=Max(peak,(b.Velocity-v).magnitude);prev=b.Deploy;ticks++;
        }
        Require(b.Canopy&&!b.Opening&&ticks==233&&peak<.32f,$"irreversible inflation {ticks} ticks; max dv/tick={peak:F4}");
        Push(b,480,1,false);
        Require(b.Canopy&&Abs(b.Velocity.y+4.28f)<.01f,"steady inertial descent");
        b.Reset(high,cruise);
        Require(!b.Armed&&!b.Canopy&&!b.Opening&&b.Deploy==0&&b.Hold==0&&b.Elapsed==0&&!b.Finished,"retry clears all canopy state");
    }
    static void Landing()
    {
        foreach(string mode in new[]{"safe","unopened","partial","off","bank","dive","vertical","flare","wind"}){
            var b=new WingMotion();b.Reset(high,cruise);
            Push(b,5,0);
            if(mode!="unopened")Push(b,mode=="partial"?128:780,1);
            if(mode=="bank")Push(b,160,0,turn:1);
            if(mode=="dive")Push(b,340,0,pitch:-1);
            if(mode=="flare")Push(b,72,0,brake:1);
            if(mode=="wind"){b.SetWind(new Vector3(0,0,12));Push(b,280,0);}
            var normal=mode=="vertical"?Vector3.right:Vector3.up;
            bool ok=b.Touch(b.Position,normal,mode!="off");
            bool good=mode is "safe" or "flare";
            bool pulse=b.Impact>.01f;
            Vector3 last=b.Position;
            bool twice=b.Touch(high,normal,true);
            b.Step(dt,1,1,1,1,true);
            Require(ok==good&&ok==twice&&b.Finished&&b.Landed==good&&b.Crashed!=good&&pulse!=good&&b.Impact==0&&
                b.Velocity.sqrMagnitude==0&&(last-b.Position).magnitude==0,
                $"contact {mode} result={ok} speed={b.TouchSpeed:F2} sink={b.TouchSink:F2}");
        }
    }
    static void Extreme(string dir)
    {
        using var file=new StreamWriter(Path.Combine(dir,"extreme.csv"));
        file.WriteLine("mode,top,maxdv,endV,endY,endVz,bank,canopy");
        foreach(string mode in new[]{"dive","pull","roll","hard-open","held-brake","tumble","malformed","crosswind","updraft","high-speed"}){
            var b=new WingMotion();
            b.Reset(high,mode=="high-speed"?cruise*20:cruise);
            float top=b.Speed,motion=0;
            var rng=new Random(847102);
            float R()=>(float)rng.NextDouble()*2-1;
            bool valid=true;
            for(int i=0;i<60*120;i++){
                float pitch=mode switch{"dive" or "hard-open"=>-1,"pull"=>1,"tumble"=>R(),"malformed"=>float.NegativeInfinity,_=>0};
                float turn=mode switch{"roll"=>1,"tumble"=>R(),"malformed"=>float.NaN,_=>0};
                float brake=mode switch{"held-brake"=>1,"tumble"=>Max(R(),0),"malformed"=>float.NaN,_=>0};
                float gas=mode switch{"malformed"=>float.NaN,"hard-open" when i>=1480=>1,_=>0};
                b.SetWind(mode switch{"crosswind"=>new Vector3(9,0,4),"updraft"=>new Vector3(0,6,0),
                    "malformed"=>new Vector3(float.NaN,0,0),_=>default});
                var p=b.Position;var v=b.Velocity;
                b.Step(dt,turn,pitch,gas,brake,true);
                if(!float.IsFinite(b.Speed+b.Position.sqrMagnitude+b.Bank+b.Pitch+b.Hold+b.Deploy)||b.Speed>86.0001f||
                   (b.Position-p).magnitude>86*dt+.0005f||Abs(b.Bank)>84.01f)valid=false;
                top=Max(top,b.Speed);motion=Max(motion,(v-b.Velocity).magnitude);
            }
            file.WriteLine($"{mode},{top:F3},{motion:F4},{b.Speed:F3},{b.Position.y:F2},{b.Velocity.y:F2},{b.Bank:F2},{b.Canopy}");
            Require(valid&&b.Canopy==(mode=="hard-open"),$"bounded {mode} peak={top:F3}, max dv/tick={motion:F4}");
        }
    }
    static void Controls()
    {
        foreach(int heading in new[]{-1,1}){
            var l=new WingMotion();var r=new WingMotion();
            var f=new Vector3(0,-14,37*heading);
            l.Reset(high,f);r.Reset(high,f);
            Push(r,120,0,turn:.55f);Push(l,120,0,turn:-.55f);
            Push(r,180,0);Push(l,180,0);
            Require(r.Position.x*heading>0&&l.Position.x*heading<0&&Abs(l.Position.x+r.Position.x)<.0001f,
                $"yaw mirror in direction z={heading}");
        }
        var a=new WingMotion();var c=new WingMotion();a.Reset(high,cruise);c.Reset(high,cruise);
        Push(a,120,0,pitch:1);Push(c,120,0,pitch:-1);
        Require(a.Position.y>c.Position.y&&a.Speed<c.Speed,"pull trades speed for altitude");
        a.Reset(high,cruise);c.Reset(high,cruise);
        Push(a,80,0,brake:1);Push(c,80,0);
        Require(a.Speed<c.Speed-2,"arm brake decelerates");
        a.Reset(high,cruise);Push(a,4,0);Push(a,600,1);
        var first=a.Velocity;
        Push(a,1,0,brake:1,turn:1);
        float small=(a.Velocity-first).magnitude;Push(a,85,0,brake:1,turn:1);
        Require(small<.20f&&a.Velocity.x>0&&a.Speed<first.magnitude,
            $"canopy inertia, first dv={small:F3}, later yaw right");
    }
}
