using System;
using System.IO;
using System.Linq;
using UnityEngine;
using static System.Math;
namespace Altitude
{
    static partial class Feel
    {
        static float Clip(float x,float a=-1,float b=1)=>Min(b,Max(a,x));
        static float Approach(float x,float y,float step)=>x+Clip(y-x,-step,step);

        static EastDriver.Sight Observe(IRoadLine line,RallyCar car,float preview)
        {
            float s=car.S;
            var p=line.Point(s,car.Offset);
            float yaw=line.Bearing(s)+car.Heading;
            float at=s+Clip(preview*car.Speed,9,30);
            float a=4f*(float)Floor(at*.25);
            var f=(line.Point(a,-4.8f)+line.Point(a,4.8f))*.5f;
            var g=(line.Point(a+4,-4.8f)+line.Point(a+4,4.8f))*.5f;
            float t=(at-a)*.25f;
            double dx=f.x+(g.x-f.x)*t-p.x,dz=f.z+(g.z-f.z)*t-p.z;
            float aim=(float)(dx*Cos(yaw)-dz*Sin(yaw));
            float station=s+(line==echo?EastRoute.Offset:0);
            var near=EastSigns.Read(station,out var n)?new EastDriver.Card(n,station):default;
            var next=EastSigns.Read(station,out var q,1)?new EastDriver.Card(q,station):default;
            return new EastDriver.Sight(car.Speed,aim,near,next);
        }
        static void Axes(string mode,RallyCar c,IRoadLine road,bool keys,float look,float band,out float x,out float g,out float b)
        {
            var s=Observe(road,c,look);
            EastDriver.React(s,out x,out g,out b,keys,mode=="fast"?1.10f:1,band);
            if(!keys)x=Clip((float)Round(x*16)/16);
            if(mode=="fast"||mode=="card")return;
            if(mode=="floor"){g=1;b=0;return;}
            // Legacy visible-road policy. The original short HUD identifies
            // only the final linked pair. The full route shows every board.
            if(mode=="street"&&c.S>=1190&&c.S<=1432)return;
            float limit=32;
            bool curve=false;
            for(int i=0;i<=32;i+=8){
                float turn16=Abs(road.Bearing(c.S+i+16)-road.Bearing(c.S+i));
                if(turn16<.145f)continue;
                if(i<=16)curve=true;
                float target=turn16>.45f?13.6f:turn16>.335f?15.6f:turn16>.23f?19:23;
                limit=Min(limit,target+.22f*i);
            }
            if(mode=="lift"){g=curve&&c.Speed>=22.2f?0:1;b=0;return;}
            float e=limit-c.Speed;
            g=keys?(e>.5f?1:0):Clip(.40f+.64f*e,0);
            b=keys?(e< -1.15f?1:0):Clip((-e-.7f)*.68f,0);
        }
        static void Laps(bool all,bool extended,bool cuts)
        {
            using var w=Csv("laps","long,keys,mode,period,lag,look,band,finish,ticks,score,hits,last,near,swaps,rapid,brake,peak_slip,peak_head,peak_roll,rms_x,rms_slip,wheeltime,slow,stall,exit,peak,az");
            using var h=Csv("hits","long,keys,mode,period,lag,look,band,s,kmh,offset,heading,steer,brake,peak");
            using var trace=Csv("drive","long,keys,mode,tick,s,heading,slip,speed,x,t,gas,brake,roll,wheel,k,impact");
            int total=0,finished=0;
            foreach(bool lon in extended?new[]{false,true}:new[]{false})
            foreach(bool key in new[]{false,true}){
                IRoadLine road=lon?(IRoadLine)east:echo;
                float length=lon?EastRoute.Length:EchoRoute.Length;
                foreach(string mode in lon?new[]{"card","fast"}:cuts?new[]{"street","card"}:new[]{"street","card","fast","floor","lift"})
                foreach(int period in key?(all?new[]{12,16,20}:new[]{16}):(all?new[]{4,8,12}:new[]{6}))
                foreach(int lag in all?new[]{0,8,14,20}:new[]{0,12,20})
                foreach(float look in all?new[]{.52f,.62f,.72f,.82f}:new[]{.56f,.72f})
                foreach(float band in key&&all&&!lon?new[]{.4f,.72f,.96f}:new[]{.65f}){
                    var car=new RallyCar();car.Reset();
                    int tick=0,hits=0,last=0,near=0,swaps=0,rapid=0,stops=0,drive=0,stall=0,slow=0,maxStall=0;
                    int direction=0,lastChange=-300;
                    float peak=0,heading=0,roll=0,kmh=0,exit=0;
                    double xSum=0,ySum=0,dSum=0;
                    var q=new (float x,float g,float b)[lag+1];
                    float x=0,g=0,b=0,t=0,gas=0,brake=0;
                    bool record=(period==16||period==6)&&lag==12&&look==.72f&&band==.65f;
                    while(tick<120*(lon?931:138)&&car.S<length){
                        if(tick%period==0)Axes(mode,car,road,key,look,band,out x,out g,out b);
                        q[tick%q.Length]=(x,g,b);
                        var a=q[(tick+1)%q.Length];
                        t=key?a.x:Approach(t,a.x,dt*4.25f);
                        gas=key?a.g:Approach(gas,a.g,dt*5);
                        brake=key?a.b:Approach(brake,a.b,dt*6);
                        float s=car.S,old=car.Heading;
                        if(Abs(t)>=.18f&&Sign(t)!=direction){
                            if(direction!=0){swaps++;if(tick-lastChange<72)rapid++;}
                            direction=Sign(t);lastChange=tick;
                        }
                        if(brake>.15f)stops++;
                        if(Abs(t)>.65f)drive++;
                        car.Bank=road.Bank(s);
                        float k=road.Curvature(s);
                        car.Step(dt,t,gas,brake,key,k,road.Grade(s),MountainPath.Half);
                        if(car.Impact>.04f){
                            hits++;if(s>length-538)last++;
                            h.WriteLine($"{lon},{key},{mode},{period},{lag},{look},{band},{car.S:F2},{car.Speed*3.6:F1},{car.Offset:F2},{car.Heading*deg:F1},{t:F2},{brake:F2},{car.Impact:F2}");
                        }
                        if(Abs(car.Offset)>3.35f)near++;
                        if(car.Speed<2&&gas>.45f&&s>10){stall++;maxStall=Max(stall,maxStall);}else stall=0;
                        if(car.Speed<12&&s>50)slow++;
                        xSum+=car.Offset*car.Offset;ySum+=car.Slip*car.Slip;
                        double rate=car.Heading-old+k*(car.S-s);
                        dSum+=rate*rate;
                        peak=Max(peak,Abs(car.Slip));heading=Max(heading,Abs(car.Heading));roll=Max(roll,Abs(car.Roll));kmh=Max(kmh,car.Speed);
                        if(s<=length-300&&car.S>length-300)exit=car.Speed;
                        if(record&&tick%4==0)trace.WriteLine($"{lon},{key},{mode},{tick},{s:F3},{car.Heading*deg:F4},{car.Slip*deg:F4},{car.Speed:F3},{car.Offset:F4},{t:F3},{gas:F2},{brake:F2},{car.Roll*deg:F3},{car.WheelAngle*deg:F4},{k:F6},{car.Impact:F3}");
                        if(!float.IsFinite(car.Speed)||!float.IsFinite(car.S))throw new InvalidDataException("motion");
                        tick++;
                    }
                    total++;if(car.S>=length)finished++;
                    w.WriteLine($"{lon},{key},{mode},{period},{lag},{look},{band},{car.S>=length},{tick},{tick*dt+hits:F3},{hits},{last},{near*dt:F2},{swaps},{rapid},{stops*dt:F2},{peak*deg:F2},{heading*deg:F2},{roll*deg:F2},{Sqrt(xSum/tick):F3},{Sqrt(ySum/tick)*deg:F3},{drive*dt:F2},{slow*dt:F2},{maxStall*dt:F2},{exit*3.6:F2},{kmh*3.6:F1},{Sqrt(dSum/tick)/dt*deg:F2}");
                }
            }
            Console.WriteLine($"Road {finished}/{total} finished.");
        }
    }
}
