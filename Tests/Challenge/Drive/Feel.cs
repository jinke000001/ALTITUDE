using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using static System.Math;
namespace Altitude
{
    static partial class Feel
    {
        const float dt=1f/120f;
        const double deg=180/PI;
        static string folder;
        static StreamWriter Csv(string name,string header){
            var w=File.CreateText(Path.Combine(folder,name+".csv"));
            w.WriteLine(header);return w;
        }
        static readonly MountainPath echo=new MountainPath();
        static readonly EastPath east=new EastPath(echo);
        static void Assert(bool ok,string why){if(!ok)throw new InvalidDataException(why);}
        static void Main(string[] args)
        {
            System.Globalization.CultureInfo.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
            folder=args[0];
            if(args.Contains("pulse"))Pulses();
            if(args.Contains("laps"))Laps(args.Contains("all"),args.Contains("long"),args.Contains("cuts"));
        }
        static RallyCar Approach(float v)
        {
            var c=new RallyCar();int n=0;
            while(c.Speed<v&&n++<6000)c.Step(dt,0,1,0,true,0,0,10000);
            Assert(n<6000,"speed");return c;
        }
        static void Pulses()
        {
            using var w=Csv("response","kind,keys,v,hold,x,brake,latency,opposite,peak_yaw,max_heading,max_slip,max_offset,tail,timer,slip_at_end");
            using var raw=Csv("motion","keys,v,kind,tick,command,applied,wheel,heading,yaw,slip,bank,speed,offset");
            foreach(float speed in new[]{8f,12f,17.8f,22f,27f,33f})
            foreach(bool keys in new[]{false,true})foreach(bool brake in new[]{false,true})
            foreach(float x in keys?new[]{1f}:new[]{.3f,.6f,1f})
            foreach(string mode in new[]{"tap","reverse","settle","steady"}){
                int hold=mode=="tap"?12:mode=="reverse"?30:mode=="settle"?58:156;
                var c=Approach(speed);
                int initial=-1,other=-1,stable=0;
                float v0=c.Speed,peak=0,peakSlip=0,peakX=0,peakYaw=0,baseHeading=0;
                for(int i=0;i<600;i++){
                    float t=i<hold?x:mode=="reverse"&&i<hold+48?-x:0;
                    var old=c.Heading;
                    if(i==hold)baseHeading=c.Heading;
                    bool stop=brake&&i>=hold&&i<hold+48||i>=hold+108;
                    c.Step(dt,t,0,stop?1:0,keys,0,0,10000);
                    float yaw=(float)((c.Heading-old)*deg/dt);
                    if(initial<0&&c.Heading>.1/deg)initial=i+1;
                    if(i>=hold&&other<0&&yaw<0)other=1+i-hold;
                    if(i>=hold&&Abs(yaw)>.9f)stable=1+i-hold;
                    peak=Max(peak,Abs(c.Heading));peakSlip=Max(peakSlip,Abs(c.Slip));peakX=Max(peakX,Abs(c.Offset));
                    peakYaw=Max(peakYaw,Abs(yaw));
                    if(!brake&&x==1&&i<hold+170)raw.WriteLine($"{keys},{speed},{mode},{i},{t},{c.AppliedSteer:F5},{deg*c.WheelAngle:F4},{deg*c.Heading:F4},{yaw:F4},{deg*c.Slip:F4},{deg*c.Roll:F4},{c.Speed:F4},{c.Offset:F4}");
                }
                w.WriteLine($"{mode},{keys},{v0:F4},{hold},{x},{brake},{(initial<0?-1:initial*1000/120f):F2},{(other<0?-1:other*1000/120f):F2},{peakYaw:F3},{peak*deg:F4},{peakSlip*deg:F4},{peakX:F4},{(peak-baseHeading)*deg:F4},{stable*1000/120f:F2},{c.Slip*deg:F4}");
                if(keys&&!brake&&speed==17.8f&&mode=="reverse")
                    Console.WriteLine($"Matched reverse {v0*3.6:F3} km/h. Onset {initial*1000/120f:F2} ms. Opposite {other*1000/120f:F2} ms. Offset {peakX:F4} m slip {peakSlip*deg:F2} deg.");
            }
        }
    }
}
