using System;
using System.IO;
using static System.Math;

namespace Altitude
{
    static partial class Trial
    {
        // A full warm-up for each pair avoids artificial starting velocity, pose,
        // tyres or steering history. The sole change is the pedal rule for one bend.
        static void Windows()
        {
            using var rows=new StreamWriter(Path.Combine(output,"windows.csv"));
            rows.WriteLine("turn,s,degrees,span,radius,from,to,switchTick,switchAt,initial,entry,exit,after,time,hits,score,braking,control");
            int order=0,loss=0,extra=0;
            foreach(var bend in EastRoute.Corners){
                order++;
                float from=bend.Start-65,to=bend.End+65,radius=1e5f;
                for(float s=bend.Start;s<bend.End;s+=.25f)
                    radius=Min(radius,1/Abs(east.Curvature(s)));
                string before=null;
                float regular=0;
                foreach(int mode in new[]{3,1,0}){
                    var car=new RallyCar();car.Reset();
                    float steer=0,gas=0,brake=0,start=0,initial=0,entry=0,exit=0;
                    int t0=-1,tick=0,hits=0,foot=0;
                    while(car.S<to&&tick<120*780){
                        float s=car.S;
                        if(tick%16==0){
                            if(s>=from&&t0<0){
                                t0=tick;hits=car.Hits;start=s;initial=car.Speed*3.6f;
                                string check=$"{tick}|{car.S:R}|{car.Speed:R}|{car.Heading:R}|{car.Offset:R}|{car.Slip:R}|{car.WheelAngle:R}|{car.Hits}";
                                if(before!=null&&before!=check)throw new Exception("window states differ");
                                before=check;
                            }
                            int policy=(s>=from&&s<bend.End)?mode:3;
                            KeyBench.Read(car,true,policy,.62,.65,0,out steer,out gas,out brake);
                        }
                        if(t0>=0&&s<bend.End&&brake>.5f)foot++;
                        car.Bank=east.Bank(s);
                        car.Step(1f/120,steer,gas,brake,true,east.Curvature(s),east.Grade(s),MountainPath.Half);
                        if(s<bend.Start&&car.S>=bend.Start)entry=car.Speed*3.6f;
                        if(s<bend.End&&car.S>=bend.End)exit=car.Speed*3.6f;
                        tick++;
                    }
                    if(car.S<to||t0<0)throw new Exception("window incomplete");
                    float elapsed=(tick-t0)/120f,score=elapsed+(car.Hits-hits);
                    string label=mode==3?"quick":mode==1?"lift":"floor";
                    if(mode==3)regular=score;
                    if(mode==1&&score>regular)loss++;
                    if(mode==1&&car.Hits>hits)extra++;
                    rows.WriteLine($"{order},{bend.Start},{bend.Degrees},{bend.Span},{radius:F2},{from},{to},{t0},{start:F3},{initial:F2},{entry:F2},{exit:F2},{car.Speed*3.6:F2},{elapsed:F3},{car.Hits-hits},{score:F3},{foot/120f:F3},{label}");
                }
            }
            Console.WriteLine($"Matched inputs to each bend, 65 m upstream, same steering rule, switch pedals for one bend. n={order} lift slower on score={loss}, lift contact={extra}");
        }
    }
}
