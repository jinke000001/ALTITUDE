using System;
using System.IO;
using UnityEngine;
using Altitude;
using static System.MathF;
static class Field
{
    const float dt=1f/120;
    static readonly Vector3 start=new(542,690,1170),one=new(212,450,704),two=new(97,329,388),bridge=new(-20,185,0),pad=new(-270,65,-165);
    static readonly Vector3 normal1=new(-.44f,0,-.898f),normal2=new(-.267f,0,-.964f);
    static float Flat(Vector3 v)=>Sqrt(v.x*v.x+v.z*v.z);
    static float S(float x,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));
    static bool Crossing(Vector3 a,Vector3 b,Vector3 gate,Vector3 normal,ref float side,ref float height)
    {
        float p=Vector3.Dot(a-gate,normal),q=Vector3.Dot(b-gate,normal);
        if(p>=0||q<0)return false;
        var delta=a+(b-a)*(-p/(q-p))-gate;
        side=Vector3.Dot(delta,Vector3.Cross(Vector3.up,normal.normalized));
        height=delta.y;
        return true;
    }
    struct Input{public float turn,pitch,gas,brake;}
    static Surface surface;
    static StreamWriter log;
    public static void Run(Surface s,string dir)
    {
        surface=s;
        using var file=new StreamWriter(Path.Combine(dir,"field.csv"));log=file;
        log.WriteLine("mode,keys,period,delay,seed,t,g1x,g1y,g2x,g2y,bx,by,unlocked,pressed,deployed,x,y,z,r,speed,sink,maxspeed,maxbank,minimum,landed,crash");
        foreach(bool keys in new[]{false,true}){
            foreach(int period in keys?new[]{1}:new[]{1,2,4,8,12})
            foreach(int delay in new[]{0,3,6,9,12,18,24,36})
            foreach(string mode in new[]{"ideal","noise","gust","thermal"})
            for(int j=0;j<(mode is "ideal" or "thermal"?1:mode=="gust"?2:3);j++)Fly(mode,keys,period,delay,4728+53*j);
            foreach(string mode in new[]{"zero","wrong","held","tap","ignore","early","hard","flap","late","late3","late5","late8","handoff","clear","lost","weak","trim","oversteer"})
                Fly(mode,keys,keys?1:2,0,54302);
        }
    }
    static void Fly(string mode,bool keys,int period,int delay,int seed)
    {
        var b=new WingMotion();
        var pilot=new WingPilot();
        b.Launch(start,one-start);
        var rng=new Random(seed);
        float Noise()=>(float)(rng.NextDouble()*2-1);
        int sample=rng.Next(period);
        var ring=new Input[delay+1];
        Input raw=default;
        int step=0,unlock=-1,pull=-1,inflated=-1;
        float x1=999,x2=999,y1=999,y2=999,x3=999,y3=999,peak=0,lean=0,margin=1000;
        bool didClear=false,dropKey=false;
        while(step<120*105&&!b.Finished){
            var a=b.Position;
            bool open=unlock>=0;
            float since=open?(step-unlock)*dt:-1;
            if(step==0||(step+sample)%period==0){
                pilot.Read(b,open,keys,out raw.turn,out raw.pitch,out raw.gas,out raw.brake);
                if(mode=="noise"){
                    if(!keys){
                        raw.turn+=.035f*Noise();raw.pitch+=.036f*Noise();raw.brake+=.03f*Noise();
                        raw.gas=raw.gas>0?.89f+Noise()*.1f:.04f*(1+Noise());
                    }else{
                        if(step%12==0)dropKey=rng.Next(9)==0;
                        if(dropKey)raw.turn=raw.pitch=0;
                    }
                }
                if(mode=="thermal")b.SetWind(Vector3.up*(1.5f*S(a.z,1160,1090)*S(a.z,730,810)));
                if(mode=="gust"){
                    var q=1-S(a.z,730,870);
                    q*=S(a.z,50,180);
                    b.SetWind(new Vector3((seed%2==0?3.5f:-4)*q,5*q,1.1f*q));
                }
                switch(mode){
                    case "zero":raw=default;break;
                    case "wrong":raw.turn=-raw.turn;break;
                    case "held":raw.gas=1;break;
                    case "tap":raw.gas=since>.16f&&since<.30f?1:0;break;
                    case "ignore":raw.gas=0;break;
                    case "early":if(!open)raw.gas=1;break;
                    case "hard":if(b.Canopy){raw.brake=0;raw.pitch=-1;}break;
                    case "flap":if(b.Opening||b.Canopy)raw.gas=(step/18)%2;break;
                    case "late":if(since<1)raw.gas=0;break;
                    case "late3":if(since<3)raw.gas=0;break;
                    case "late5":if(since<5)raw.gas=0;break;
                    case "late8":if(since<8)raw.gas=0;break;
                    case "handoff":raw.gas=since<.8f?1:since<1?0:1;break;
                    case "clear":if(since>.12f&&!didClear){didClear=true;b.Clear();}break;
                    case "lost":if(step>=1900&&step<1940){b.Clear();raw=default;}break;
                    case "weak":raw.turn*=.65f;raw.pitch*=.65f;break;
                    case "trim":if(step<240)raw.pitch=-.6f;break;
                    case "oversteer":if(step>1680&&step<1780)raw.turn=1;break;
                }
            }
            ring[step%ring.Length]=raw;
            var u=ring[(step+1)%ring.Length];
            b.Step(dt,u.turn,u.pitch,u.gas,u.brake,open,keys);
            var p=b.Position;
            if(!float.IsFinite(p.sqrMagnitude+b.Speed+b.Bank+b.Deploy)||b.Speed>86.0001f||(p-a).magnitude>86*dt+.0002f)
                throw new Exception($"state {mode} {keys} {period} {delay} {step}");
            float floor=surface.Ground(p,pad);
            if(p.z>0)margin=Min(margin,p.y-floor);
            peak=Max(peak,b.Speed);lean=Max(lean,Abs(b.Bank));
            if(x1==999)Crossing(a,p,one,normal1,ref x1,ref y1);
            if(x1!=999&&x2==999)Crossing(a,p,two,normal2,ref x2,ref y2);
            if(x2!=999&&x3==999&&Crossing(a,p,bridge,new(0,0,-1),ref x3,ref y3)){
                x3=bridge.x-x3;y3+=bridge.y;
                if(Abs(x1)<39&&Abs(x2)<39&&y1>=-50&&y1<=48&&y2>=-50&&y2<=48&&Abs(x3)<118&&y3>74)unlock=step+1;
            }
            if(b.Opening&&pull<0)pull=step;
            if(b.Canopy&&inflated<0)inflated=step;
            if(p.y<=floor)b.Touch(new(p.x,floor,p.z),Vector3.up,Flat(p-pad)<=42);
            step++;
        }
        Vector3 last=b.Position;
        log.WriteLine($"{mode},{keys},{(keys?12:period)},{delay},{seed},{step*dt:F3},{x1:F2},{y1:F2},{x2:F2},{y2:F2},{x3:F2},{y3:F2},{unlock},{pull},{inflated},{last.x:F2},{last.y:F2},{last.z:F2},{Flat(last-pad):F2},{b.TouchSpeed:F2},{b.TouchSink:F2},{peak:F2},{lean:F2},{margin:F2},{b.Landed},{b.Crashed}");
    }
}
