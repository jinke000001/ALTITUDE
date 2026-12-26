using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static System.Console;
using Altitude;
partial class Probe
{
    static string Folder;
    static readonly WestSlope Base=new WestSlope();
    static readonly WestRide PathLong=new WestRide(Base);
    static readonly WestRide Short=new WestRide(Base,false);
    static float[] land;
    static StreamWriter CSV(string name,string header)
    {
        var w=File.CreateText(Path.Combine(Folder,name+".csv"));w.WriteLine(header);return w;
    }
    static void Require(bool ok,string why){if(!ok)throw new Exception(why);}
    static float Height(Vector3 p)
    {
        float a=(p.x+1125)/5,b=(p.z+900)/5;
        int i=(int)a+451*(int)b;a-=Floor(a);b-=Floor(b);
        return (1-Max(a,b))*land[i]+Min(a,b)*land[i+452]+(a>=b?(a-b)*land[i+1]:(b-a)*land[i+451]);
    }
    static void Main(string[] args)
    {
        System.Globalization.CultureInfo.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
        Folder=args[0];
        using var f=new BinaryReader(File.OpenRead(Path.Combine(args[1],"surface.bin")));
        Require(f.ReadInt32()==-1125&&f.ReadInt32()==-900&&f.ReadInt32()==451&&f.ReadInt32()==569&&f.ReadInt32()==5,"survey");
        land=new float[451*569];for(int i=0;i<land.Length;i++)land[i]=f.ReadSingle();
        var path=PathLong;
        WriteLine($"L={path.Length:F2}m, merge {path.Seam:F2} at {path.At(path.Seam)}, Added {path.Added:F2}. Short {Base.Length:F1}m.");
        using var spine=CSV("spine","s,x,y,z,ground,difference,grade,bend,lip,surf");
        for(int i=0;i<=path.Length;i++){
            var p=path.Point(i);
            float g=Height(p);
            spine.WriteLine($"{i},{p.x},{p.y},{p.z},{g},{g-p.y},{path.Grade(i,3)},{path.Curvature(i,3)},{path.ToLip(i)},{path.Rolls(i)}");
        }
        if(args.Contains("terrain"))Terrain(args.Contains("mesh"));
        if(args.Contains("qa")){Legacy();Resets();}
        if(args.Contains("lane"))Lane(args.Contains("lag"));
        if(args.Contains("brief"))return;
        using var log=CSV("runs","mode,keys,wood,steps,time,s,n,max,mountainSec,impact,release,land,clean,height,longest,deck,takes");
        foreach(string mode in new[]{"race","zero","hold","mash","turn","pump","stop","recover","stuck"}){
            Run(log,mode,false,true);
            if(mode=="race")foreach(var pair in new[]{(false,false),(true,true),(true,false)})Run(log,mode,pair.Item1,pair.Item2);
        }
    }
    static void Run(StreamWriter log,string mode,bool keys,bool wood)
    {
        string takes="";
        var path=PathLong;var bike=new BikeMotion(path);
        const float dt=1f/120f;
        float turn=0,push=0,brake=0,pitch=0,max=0,top=0,last=0,join=0;
        int tick=0,hits=0,lifts=0,clean=0,jumps=0,rescues=0,slow=0;
        using var trail=CSV($"{mode}-{keys}-{wood}","time,s,v,turn,x,push,pitch,brake,hit,up,angle,air,land,jump,clean,grade,curve");
        for(;bike.S<path.Length&&tick<120*860;tick++){
            if(!keys||tick%12==0)BikePilot.Read(bike,path,wood,out turn,out push,out brake,out pitch,keys);
            if(mode=="zero"){turn=push=brake=pitch=0;}
            if(mode=="hold"){push=1;}
            if(mode=="turn"){push=0;}
            if(mode=="pump"){turn=0;}
            if(mode=="mash"){push=tick/57%2;}
            if(mode=="stuck"){turn=1;}
            if(mode=="stop"&&tick%8300>7800){brake=1;push=0;}
            if(mode=="recover"&&rescues<8&&bike.S>=path.Length*(rescues+1)/9){bike.Reset(true);rescues++;}
            last=bike.S;bike.Step(dt,turn,push,brake,pitch,keys);
            float choice=path.Decision(last);if(last<choice&&bike.S>=choice)takes+=bike.Wood?"R":"L";
            if(bike.S>=path.Seam&&join==0)join=(tick+1)*dt;
            if(bike.Impact>.01f)hits++;
            if(bike.Released)lifts++;
            if(bike.LastJump>.6f){jumps++;if(bike.Clean)clean++;}
            max=Max(max,bike.Speed);top=Max(top,bike.Height);
            if(bike.Speed<3)slow++;
            Require(bike.S>=last&&float.IsFinite(bike.S+bike.Height+bike.Offset),"motion");
            if(tick%20==0||bike.Impact>0||bike.Released||bike.LastJump>0)trail.WriteLine($"{(tick+1)*dt:F3},{bike.S:F3},{bike.Speed:F3},{turn:F3},{bike.Offset:F3},{push:F3},{pitch:F3},{brake:F3},{bike.Impact:F2},{bike.Height:F3},{bike.Angle:F3},{bike.Air:F2},{bike.Land:F3},{bike.LastJump:F2},{bike.Clean},{path.Grade(bike.S,2):F3},{path.Curvature(bike.S,3):F3}");
        }
        log.WriteLine($"{mode},{keys},{wood},{tick},{tick*dt:F3},{bike.S:F3},{slow},{max:F3},{join:F3},{hits},{lifts},{jumps},{clean},{top:F3},{bike.Longest:F3},{bike.Wood},{takes}");
        WriteLine($"{mode,-8} {(keys?"key":"ana")} {(wood?"W":"D")} {tick*dt:F1}s s={bike.S:F1} join={join:F1} <3={slow/120f:F1}s hit={hits} lift={lifts} clean={clean}/{jumps} jump={bike.Longest:F1} vmax={max:F2} forks={takes}");
    }
}
