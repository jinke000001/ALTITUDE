using UnityEngine;
using Altitude;
using System;
using System.IO;
using System.Diagnostics;
using static UnityEngine.Mathf;
using static System.Console;
using System.Collections.Generic;

partial class Probe
{
    static void Legacy()
    {
        int steps=0;
        foreach(bool keys in new[]{false,true})foreach(bool deck in new[]{false,true})foreach(int mode in new[]{0,1,2,3}){
            var old=new LegacyBikeMotion(Base);
            var bike=new BikeMotion(Short);
            int n=0;float t=0,p=0,b=0,y=0;
            while(old.S<Base.Length&&n<120*200){
                if(!keys||n%12==0){
                    LegacyBikePilot.Read(old,Base,deck,out t,out p,out b,out y,keys);
                    BikePilot.Read(bike,Base,deck,out float check,out float press,out float brake,out float pitch,keys);
                    Require(t==check&&p==press&&b==brake&&y==pitch,"legacy pilot "+old.S);
                    if(mode==1)t=p=b=y=0;
                    if(mode==2){t=(n/110)%2*2-1;p=(n/51)%2;}
                }
                if(mode==3&&(n==1500||n==2500||n==5000)){old.Reset(true);bike.Reset(true);}
                old.Step(1f/120,t,p,b,y,keys);bike.Step(1f/120,t,p,b,y,keys);
                Require(old.S==bike.S&&old.Offset==bike.Offset&&old.Turn==bike.Turn&&old.Speed==bike.Speed&&old.Height==bike.Height&&old.Angle==bike.Angle&&old.Wood==bike.Wood&&old.Impact==bike.Impact,"legacy motion "+old.S);
                n++;steps++;
            }
#if LIVE_FORK
            if(mode==1)Require(n==120*200&&old.Yielding&&bike.Yielding&&Mathf.Abs(old.Speed)<.05f,"neutral should wait");
            else
#endif
            Require(old.S>=Base.Length,"original finish");
        }
        WriteLine($"Legacy 16 runs {steps} ticks exact.");
    }
    static void Mesh(float[] field,bool close)
    {
        var p=PathLong;int total=0,bad=0,deck=0,water=0,under=0,verts=0;
        float min=1e6f;
        float Terrain(float x,float z)=>Height(new Vector3(x,0,z),field);
        var sw=Stopwatch.StartNew();
        long work=0;
        for(int i=0;i<WestRide.Sections;i++){
            sw.Restart();
            var geo=p.SoilPatch(i,close,Terrain);
            sw.Stop();work+=sw.ElapsedTicks;verts+=geo.Count;
            geo.Triangles((a,b,c)=>{
                float area=Vector3.Cross(b-a,c-a).y;
                if(area<=0){bad++;if(bad<=5)WriteLine($"fold {i}, {a} {b} {c}, area={area:F4}");}
                min=Min(min,area);total++;
                if(!float.IsFinite(area))throw new Exception("nonfinite mesh");
            });
        }
#if LIVE_FORK
        Geometry support,boards;
        if(close){support=Native(5);boards=Native(7);}
        else boards=p.StreamDeck(false,out support);
#else
        var boards=p.StreamDeck(close,out var support);
#endif
        verts+=boards.Count+support.Count;
        boards.Triangles((a,b,c)=>{deck++;if(Vector3.Cross(b-a,c-a).y<=0)bad++;});
        support.Triangles((a,b,c)=>under++);
        var runoff=p.Runoff();verts+=runoff.Count;
        runoff.Triangles((a,b,c)=>{water++;if(Vector3.Cross(b-a,c-a).y<=0)bad++;});
        WriteLine($"Mesh {close} v={verts} triangles={total}+{deck}+{under}+{water} bad={bad} area={min:F4} soil {work*1000.0/Stopwatch.Frequency:F1}ms.");
        Require(bad==0,"reversed or degenerate surface");
    }
}
