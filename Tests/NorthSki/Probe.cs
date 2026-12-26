using UnityEngine;
using Altitude;
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using static UnityEngine.Mathf;
using static System.Console;

partial class Probe
{
    static string Folder,Survey;
    static readonly SnowBowl Bowl=new SnowBowl();
    static readonly NorthPiste Long=new NorthPiste(Bowl);
    static readonly NorthPiste Short=new NorthPiste(Bowl,false);
    static StreamWriter CSV(string name,string header)
    {
        var w=File.CreateText(Path.Combine(Folder,name+".csv"));w.WriteLine(header);return w;
    }
    static void Require(bool x,string reason){if(!x)throw new Exception(reason);}
    static void Main(string[] args)
    {
        System.Globalization.CultureInfo.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
        Folder=args[0];Survey=args[1];
        WriteLine($"Start {Long.At(0)} | saddle {Long.At(Long.Prefix)} | finish {Long.At(Long.Length)}. {Long.Length}m {Long.GateCount} gates.");
        using var log=CSV("runs","mode,keys,shelf,period,lag,seed,resets,gates,tight,shelfHits,posts,misses,edges,jumps,apex,turns,maxSpeed,raw,race,timeAtJoin");
        using var gates=CSV("gates","station,number,main,other,X,Y,Z,altX,altY,altZ");
        for(int i=0;i<Long.GateCount;i++){
            int s=Long.Gate(i);var a=Long.At(s,Long.Lane(i));var b=Long.At(s,Long.Lane(i,true));
            gates.WriteLine($"{s},{i+1},{Long.Lane(i)},{Long.Lane(i,true)},{a.x},{a.y},{a.z},{b.x},{b.y},{b.z}");
        }
        using var route=CSV("spine","s,X,Y,Z,main,other,grade,bearing");
        for(int i=0;i<=Long.Length;i+=5){
            var p=Long.At(i);var d=Long.Down(i);
            route.WriteLine($"{i},{p.x},{p.y},{p.z},{Long.Track(i)},{Long.Track(i,true)},{Long.Grade(i)},{Atan2(d.x,d.z)*Rad2Deg}");
        }
        foreach(bool keys in new[]{false,true})foreach(bool shelf in new[]{false,true}){
            Run(log,"groove",keys,shelf,1,0,0,0,true);
            Run(log,"wide",keys,shelf);
            Run(log,"groove",keys,shelf,14,7);
            Run(log,"groove",keys,shelf,20,12);
            Run(log,"groove",keys,shelf,1,0,0,8);
        }
        foreach(string cmd in new[]{"zero","straight","metronome","hold","dice","signs","glance","pulse"})Run(log,cmd,true);
        if(args.Contains("lag"))foreach(bool keys in new[]{false,true})foreach(bool shelf in new[]{false,true})
            foreach(int lag in new[]{6,12,18,24})for(int i=1;i<=8;i++)Run(log,"groove",keys,shelf,15,lag,i);
        if(args.Contains("terrain"))Terrain();
        if(args.Contains("mesh")){Mesh(false);Mesh(true);}
        if(args.Contains("qa")){Legacy();QA();Bind();Performance();}
    }
    static void Run(StreamWriter log,string mode,bool keys,bool shelf=false,int period=1,int lag=0,int seed=0,int resets=0,bool proof=false)
    {
        var race=new NorthRace(Long);var ski=race.Skis;
        var rng=new System.Random(seed);
        race.Reset();
        using var stats=proof?CSV($"marks-{(keys?"keys":"axis")}-{(shelf?"blue":"red")}","n,t,turn,offset,speed,dev,hit,tight,post,shelf"):null;
        float maxSpeed=0,maxLift=0,join=0;
        int turns=0,jumps=0,edges=0,last=0,next=0,tick=0,respawn=0;
        float steer=0,push=0,brake=0,pitch=0;
        var buf=new (float turn,float push,float brake,float pitch)[lag+1];
        for(;tick<120*510&&!race.Finished;tick++){
            if(respawn<resets&&ski.S>=Long.Length/(resets+1)*(respawn+1)){
                float d=ski.S;int previous=race.Next,tight=race.Tight,passed=race.Passed;
                race.Reset(true);respawn++;next=tick;
                Require(ski.S<=d&&ski.Speed==0&&race.Next==previous&&race.Tight==tight&&race.Passed==passed,"rescue");
            }
            if(tick==next){
                next=tick+period+(seed>0?rng.Next(-3,4):0);
                switch(mode){
                    case "zero":break;
                    case "straight":push=1;break;
                    case "hold":push=steer=1;break;
                    case "metronome":push=1;steer=tick%720<108?1:tick%720>=360&&tick%720<468?-1:0;break;
                    case "dice":push=1;steer=rng.Next(-1,2);next=tick+30;break;
                    case "pulse":
                        push=1;
                        if(race.Next<Long.GateCount){
                            int k=race.Next;
                            float t0=k==0?0:Long.Gate(k-1);
                            float x0=k==0?0:Long.Lane(k-1);
                            float dx=Long.Lane(k)-x0;
                            float elapsed=ski.S-t0;
                            steer=elapsed<Abs(dx)*2.66f?Sign(dx):0;
                        }else steer=0;
                        next=tick+18;break;
                    case "glance":
                        push=1;
                        if(race.Next<Long.GateCount){
                            float aim=Long.Lane(race.Next)-ski.Offset;
                            float left=Long.Gate(race.Next)-ski.S;
                            float drift=ski.Speed*Sin(ski.Heading+ski.Slip);
                            float margin=aim-drift*.59f;
                            steer=Abs(margin)>Max(1.15f,.08f*left)?Sign(margin):0;
                        }else steer=0;
                        next=tick+20;break;
                    case "signs":
                        push=1;
                        if(race.Next<Long.GateCount){
                            float rem=Long.Gate(race.Next)-ski.S;
                            float delta=Long.Lane(race.Next)-ski.Offset;
                            steer=Abs(delta)>1.3f&&rem<67&&rem>17?Sign(delta):0;
                        }else steer=0;
                        next=tick+20;break;
                    default:
                        NorthPilot.Read(race,keys,shelf,mode=="wide",out steer,out push,out brake);
                        if(seed>0&&!keys){
                            steer=Clamp(steer*(.91f+.022f*seed)+.04f*((float)rng.NextDouble()-.5f),-1,1);
                            pitch=-.095f+.16f*((float)rng.NextDouble()-.5f);
                        }
                        break;
                }
            }
            buf[tick%buf.Length]=(steer,push,brake,pitch);
            var a=buf[(tick+1)%buf.Length];
            int n=race.Next;bool snow=ski.Grounded;
            race.Step(a.turn,a.pitch,a.push,a.brake,keys);
            if(n!=race.Next){
                Require(n+1==race.Next&&ski.S>=Long.Gate(n),"order");
                stats?.WriteLine($"{race.Next},{(tick+1)/120f:F3},{a.turn},{ski.Offset},{ski.Speed},{race.Deviation},{race.LastInside},{race.LastTight},{race.LastPost},{race.LastShelf}");
            }
            if(ski.S>=Long.Prefix&&join==0)join=(tick+1)/120f;
            if(race.Graze>0)edges++;
            if(snow&&!ski.Grounded)jumps++;
            maxLift=Max(maxLift,ski.Lift);maxSpeed=Max(ski.Speed,maxSpeed);
            if(Abs(ski.Edge)>.14f){
                if(last!=0&&last!=(int)Sign(ski.Edge))turns++;
                last=(int)Sign(ski.Edge);
            }
        }
        float t=tick/120f,r=t+1.5f*race.Misses;
        log.WriteLine($"{mode},{keys},{shelf},{period},{lag},{seed},{respawn},{race.Next},{race.Tight},{race.Shelf},{race.Posts},{race.Misses},{edges},{jumps},{maxLift:F3},{turns},{maxSpeed:F2},{t:F3},{r:F3},{join:F3}");
        if(mode=="groove"||mode=="wide"){
            Require(race.Finished&&race.Next==Long.GateCount&&race.Misses==0&&race.Posts==0,"pilot");
            Require(race.Shelf==(shelf?12:0),"fork");
            if(proof)Require(race.Tight==Long.GateCount&&t>=240&&t<=360,"race");
        }
        if(seed==0)WriteLine($"{mode,-9} {(keys?"keys":"axis")} {(shelf?"blue":"red ")} {period,2}/{lag,2} R{respawn} {race.Next,2} t{race.Tight,2} b{race.Shelf,2} p{race.Posts,2} m{race.Misses,2} e{edges,2} j{jumps,2} flips{turns,3} {t:F2} -> {r:F2}s, {join:F2} to saddle");
    }
}
