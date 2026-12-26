using System;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;
namespace Altitude
{
    static partial class Bench
    {
        static void FlightTape(string folder)
        {
            var route=new HeadwaterTrack(true);route.Reset(false);
            using var frames=File.OpenText(Path.Combine(folder,"fly.csv"));
            using var sample=Csv("source-tape","tick,n,d,altitude,clearance,delta,mesh,visible,x,z");
            frames.ReadLine();
            int tick=0,close=0,diff=0;
            float px=0,vx=0,gap=0,mismatch=0,hits=0,minimum=999;
            var body=route.Craft;
            var mesh=new AirTrack.HeightAt(river.Rendered);
            foreach(var line in File.ReadLines(Path.Combine(folder,"axes.csv"))){
                if(line.StartsWith("run,"))continue;
                string[] c=line.Split(','),f=frames.ReadLine().Split(',');
                float A(int n)=>float.Parse(c[n]);
                float F(int n)=>float.Parse(f[n]);
                Require((int)A(1)==tick&&(int)F(1)==tick,"frame ordering");
                if(A(14)>0)route.Clear();
                var before=body.Position;
                route.Fly(dt,A(3),A(6),A(4),A(5),A(12)>0);
                var p=body.Position;
                var room=route.Margin(heightQuery);
                if(room<=0||route.OutOfPlay()){hits++;break;}
                float dx=Vector3.Distance(p,new Vector3(F(3),F(4),F(5)));
                px=Max(px,dx);vx=Max(vx,Abs(body.Speed-A(10)));
                gap=Max(gap,Abs(room-F(10)));
                var state=route.Advance(before);
                if(state==AirTrack.Transit.Outside)break;
                if((int)F(11)!=route.Next)diff++;
                if(p.z>1941||tick%60==0){
                    float other=route.Margin(mesh);
                    float delta=other-room;
                    if(Abs(delta)>1)close++;
                    mismatch=Max(mismatch,Abs(delta));
                    minimum=Min(minimum,other);
                    if(tick%24==0||Abs(delta)>1||state!=AirTrack.Transit.None)
                        sample.WriteLine($"{tick},{route.Next},{dx:F5},{p.y:F2},{room:F4},{delta:F4},{other:F4},{other>0},{p.x:F2},{p.z:F2}");
                }
                tick++;
            }
            Console.WriteLine($"{new DirectoryInfo(folder).Parent.Name} replay {tick} ticks; {route.Next}/44 collisions {hits}, max position/speed/clearance errors {px:F6}/{vx:F6}/{gap:F6}. Gate index mismatches {diff}. Rendered-vs-playable max {mismatch:F3}m, >1m ticks {close}, min visual clearance {minimum:F2}m.");
            Require(tick==33301&&route.Done&&route.Next==44&&frames.ReadLine()==null,"flight tape finish");
            Require(diff==0&&px<.002f&&vx<.002f&&gap<.002f,"flight tape divergence");
        }
    }
}
