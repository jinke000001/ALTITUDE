using System;
using System.IO;
using UnityEngine;
using static System.Math;
namespace Altitude
{
    static partial class Trial
    {
        static EastPath east;
        static float Goal(bool longRoad)=>longRoad?EastRoute.Length:EchoRoute.Length;
        static void Geometry()
        {
            Console.WriteLine($"Prefix={EastRoute.Prefix} old zero={EastRoute.Offset} full={EastRoute.Length}m");
            using var points=new StreamWriter(Path.Combine(output,"plan.csv"));
            points.WriteLine("s,x,y,z,yaw,k,grade,bank");
            float xmin=1e5f,xmax=-1e5f,zmin=xmin,zmax=xmax,r=1e6f,peak=0;
            var start=east.Point(0);
            for(int i=-80;i<=EastRoute.Length+100;i++){
                var p=east.Point(i);
                var k=east.Curvature(i);
                points.WriteLine($"{i},{p.x:F3},{p.y:F3},{p.z:F3},{east.Bearing(i):F5},{k:F7},{east.Grade(i):F6},{east.Bank(i):F6}");
                if(i>=0&&i<=EastRoute.Prefix){
                    xmin=Min(xmin,p.x);xmax=Max(xmax,p.x);zmin=Min(zmin,p.z);zmax=Max(zmax,p.z);
                    if(k!=0)r=Min(r,1/Abs(k));
                    peak=Max(peak,Abs(east.Grade(i)));
                }
            }
            Console.WriteLine($"Start {start.x:F2}/{start.y:F2}/{start.z:F2} drop={start.y-66:F2}m x={xmin:F1}..{xmax:F1} z={zmin:F1}..{zmax:F1} minR={r:F2} grade={100*peak:F2}%");
            if(xmin<640||xmax>5600||zmin< -1100||zmax>5100)throw new Exception("outside");
            int n=0;
            for(int i=-640;i<=4*(EchoRoute.Length+160);i++){
                float s=i*.25f,t=s+EastRoute.Offset;
                if(east.Bearing(t)!=old.Bearing(s)||east.Grade(t)!=old.Grade(s)||east.Curvature(t)!=old.Curvature(s)||east.Bank(t)!=old.Bank(s))throw new Exception("old geometry");
                for(int x=-1;x<=1;x++){
                    n++;
                    if(Vector3.Distance(east.Point(t,x*4.8f),old.Point(s,x*4.8f))!=0)throw new Exception("old position");
                }
            }
            float d=Vector3.Distance(east.Point(EastRoute.Prefix-.25f),east.Point(EastRoute.Prefix));
            Console.WriteLine($"Join 25cm interval={d:F5}m old alignment {n} points exact");
            if(Abs(d-.251f)>.001f||Abs(east.Bearing(EastRoute.Prefix-.25f)-old.Bearing(EastRoute.Join))>.0001f||
                Abs(east.Grade(EastRoute.Prefix-.25f)-old.Grade(EastRoute.Join))>.0001f)throw new Exception("join mismatch");
            float prev=0;
            foreach(var bend in EastRoute.Corners){
                if(bend.Start<prev || bend.Transition*2>=bend.Span || bend.End>EastRoute.Prefix)throw new Exception("turn overlap");
                double deg=(east.Bearing(bend.End)-east.Bearing(bend.Start))*180/PI;
                if(Abs(deg-bend.Degrees)>.001)throw new Exception("turn angle");
                prev=bend.End;
            }
            // Every point of a 1 m interval is within ~0.5 m of a sampled endpoint.
            // Check non-neighboring ribbons including the old valley and both verge margins.
            var v=new Vector3[(int)EastRoute.Length+1];
            int nearA=0,nearB=0;
            float nearest=1e8f;
            for(int i=0;i<v.Length;i++){
                v[i]=east.Point(i);
                for(int j=0;j<=i-125;j++){
                    float x=v[i].x-v[j].x,z=v[i].z-v[j].z;
                    float d2=x*x+z*z;
                    if(d2<nearest){nearest=d2;nearA=j;nearB=i;}
                }
            }
            Console.WriteLine($"Plan clearance, 1m samples >=125m apart: closest {nearA}..{nearB} distance {Sqrt(nearest):F2}m dy {v[nearA].y-v[nearB].y:F2}m");
            if(nearest<32*32)throw new Exception("road corridors overlap");
        }
        static void Drive(bool longRoad,int mode,float risk=.5f,int cadence=16,int lag=0,double look=.62,double band=.65,
                          double bias=0,string log=null,StreamWriter rows=null,int index=0,bool observations=false)
        {
            string label=mode<0?$"axis {risk:F2}":new[]{"floor","lift","brake","quick"}[mode];
            using var trace=log!=null?new StreamWriter(Path.Combine(output,log+".csv")):null;
            trace?.WriteLine("tick,s,offset,heading,speed,steer,gas,brake,impact,hits");
            var c=new RallyCar();c.Reset();
            int tick=0,foot=0,first=-1,bh=0;float v=0,h=0,maxX=0,minV=100;
            float steer=0,gas=0,brake=0;
            var wait=new (float s,float g,float b)[lag+1];
            var stale=observations?new KeyBench.Delayed(lag):null;
            float split1=0,split2=0,split3=0,atBridge=0,begin=0;
            while(c.S<Goal(longRoad)&&tick<120*1050){
                if(mode<0){
                    if(longRoad)EastPilot.Read(c,out steer,out gas,out brake,risk);
                    else EchoPilot.Read(c,out steer,out gas,out brake,risk);
                }else if(stale!=null){
                    stale.Observe(c,tick);
                    if(tick%cadence==0)stale.Read(tick,longRoad,mode,look,band,bias,out steer,out gas,out brake);
                }else if(tick%cadence==0)KeyBench.Read(c,longRoad,mode,look,band,bias,out steer,out gas,out brake);
                wait[tick%wait.Length]=(steer,gas,brake);
                var u=wait[Max(0,tick-(observations?0:lag))%wait.Length];
                float s=c.S;
                c.Bank=longRoad?east.Bank(s):old.Bank(s);
                c.Step(1f/120,u.s,u.g,u.b,mode>=0,longRoad?east.Curvature(s):old.Curvature(s),longRoad?east.Grade(s):old.Grade(s),MountainPath.Half);
                if(!float.IsFinite(c.Speed+c.S+c.Offset+c.Heading))throw new Exception("non finite");
                tick++;
                if(longRoad){
                    if(s<EastRoute.FirstSplit&&c.S>=EastRoute.FirstSplit)split1=tick/120f;
                    if(s<EastRoute.SecondSplit&&c.S>=EastRoute.SecondSplit)split2=tick/120f;
                    if(s<EastRoute.Prefix&&c.S>=EastRoute.Prefix)split3=tick/120f;
                    if(s<EastRoute.Offset&&c.S>=EastRoute.Offset)begin=c.Speed*3.6f;
                }
                float trap=longRoad?EastRoute.ExitTrap:EchoRoute.ExitTrap;
                if(s<trap&&c.S>=trap)atBridge=c.Speed*3.6f;
                if(c.Impact>.04f){bh++;if(first<0)first=(int)c.S;}
                if(u.b>.05f)foot++;
                if(tick>120*6)minV=Min(minV,c.Speed);
                v=Max(c.Speed,v);maxX=Max(maxX,Abs(c.Offset));h=Max(h,Abs(c.Heading));
                if(tick%8==0||c.Impact>.04f||c.S>=Goal(longRoad))trace?.WriteLine($"{tick},{c.S:F3},{c.Offset:F4},{c.Heading:F4},{c.Speed*3.6f:F2},{u.s:F4},{u.g:F4},{u.b:F4},{c.Impact:F4},{c.Hits}");
            }
            if(bh!=c.Hits||c.S<Goal(longRoad))throw new Exception("stalled or hit discrepancy");
            float seconds=tick/120f;
            rows?.WriteLine($"{index},{longRoad},{label},{cadence},{lag},{look:F3},{band:F3},{bias:F3},{seconds:F3},{c.Hits},{seconds+c.Hits:F3},{first},{v*3.6:F2},{minV*3.6:F2},{maxX:F3},{h*180/PI:F2},{foot/120f:F2},{split1:F2},{split2:F2},{split3:F2},{begin:F1},{atBridge:F1}");
            if(index==0)Console.WriteLine($" {(longRoad?"Long ":"Short")} {label,-10} {seconds,7:F2}s +{c.Hits,3}={seconds+c.Hits,7:F2} at {first,6}  v={minV*3.6,5:F1}-{v*3.6,5:F1} X={maxX:F2} {h*180/PI:F2}° brake={foot/120f:F1}s  split {split1:F1}/{split2:F1}/{split3:F1} link {begin:F1} deck {atBridge:F1}");
        }
        static void Suite(string[] args)
        {
            Geometry();
            if(Array.IndexOf(args,"windows")>=0)Windows();
            using var rows=new StreamWriter(Path.Combine(output,"laps.csv"));
            const string labels="index,extended,control,cadence,lag,look,band,bias,time,hits,score,first,peak,low,offset,angle,braking,A,B,C,link,bridge";
            rows.WriteLine(labels);
            // Reuse the earlier KeyBench rule exactly, including stale observations
            // available on the decision tick (different from an actuator delay).
            if(Array.IndexOf(args,"stale")>=0){
                using var stale=new StreamWriter(Path.Combine(output,"observations.csv"));
                stale.WriteLine(labels);
                int i=0;
                foreach(int spacing in new[]{12,16,20})
                foreach(int lag in new[]{0,4,8,12})
                foreach(double look in new[]{.50,.62,.74,.86,1.00})
                foreach(double band in new[]{.35,.65,.95}){
                    i++;
                    for(int k=1;k<4;k++)Drive(true,k,cadence:spacing,lag:lag,look:look,band:band,rows:stale,index:i,observations:true);
                }
            }
            if(Array.IndexOf(args,"matrix")>=0){
                int i=0;
                foreach(int spacing in new[]{12,16,20})
                foreach(int lag in new[]{0,12})
                foreach(double look in new[]{.50,.62,.74})
                foreach(double band in new[]{.35,.65,.95}){
                    i++;
                    for(int k=0;k<4;k++)Drive(true,k,cadence:spacing,lag:lag,look:look,band:band,rows:rows,index:i);
                }
            }
            foreach(bool ext in new[]{false,true}){
                foreach(float risk in new[]{0,.25f,.5f,.75f,1})Drive(ext,-1,risk,log:ext?$"axis{risk:F2}":null,rows:rows);
                for(int k=0;k<4;k++)Drive(ext,k,log:ext?$"keys{k}":null,rows:rows);
            }
        }
    }
}
