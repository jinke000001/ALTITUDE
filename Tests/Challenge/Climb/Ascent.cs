using System;
using System.IO;
using System.Linq;
using UnityEngine;
using static UnityEngine.Mathf;
using Altitude;
static class Ascent
{
    static string folder;
    static readonly WestSlope west=new WestSlope();
    static readonly WestRide trail=new WestRide(west);
    static readonly WestRide shortRide=new WestRide(west,false);
    static StreamWriter Sheet(string name,string fields){
        var w=File.CreateText(Path.Combine(folder,name+".csv"));w.WriteLine(fields);return w;
    }
    static void Survey(string file)
    {
        using var reader=new BinaryReader(File.OpenRead(file));
        if(reader.ReadInt32()!=-1125||reader.ReadInt32()!=-900||reader.ReadInt32()!=451||
           reader.ReadInt32()!=569||reader.ReadInt32()!=5)throw new InvalidDataException();
        var land=new float[451*569];
        for(int i=0;i<land.Length;i++)land[i]=reader.ReadSingle();
        float Elev(Vector3 p){
            float a=(p.x+1125)/5,b=(p.z+900)/5;
            int i=(int)a+451*(int)b;a-=Floor(a);b-=Floor(b);
            return (1-Max(a,b))*land[i]+Min(a,b)*land[i+452]+(a>=b?(a-b)*land[i+1]:(b-a)*land[i+451]);
        }
        float worst=1000,at=0,closest=1000,cut=0,steep=0;
        using var sheet=Sheet("survey","s,x,y,z,land,margin,grade,curvature,sep");
        for(int s=0;s<trail.Seam;s++){
            Vector3 p=trail.Point(s);
            float margin=10000;
            for(int o=-3;o<=3;o++){
                var q=trail.Point(s,o);margin=Min(margin,Elev(q)-q.y);
            }
            float sep=10000;
            if(s>=1930&&s<trail.Seam-43){
                for(int i=0;i<trail.Length;i+=3)if(Abs(i-s)>72){
                    var u=trail.At(i)-p;u.y=0;sep=Min(sep,u.magnitude);
                }
                if(margin<worst){worst=margin;at=s;}
                cut=Max(cut,Elev(p)-p.y);
                closest=Min(closest,sep);steep=Max(steep,Abs(trail.Grade(s,5)));
            }
            sheet.WriteLine($"{s},{p.x},{p.y},{p.z},{Elev(p)},{margin},{trail.Grade(s,5)},{trail.Curvature(s)},{sep}");
        }
        Console.WriteLine($"Length={trail.Length:F1} seam={trail.Seam:F1} m. Last sector uncut margin={worst:F2} at {at}, minSep={closest:F2} maxCut={cut:F1} maxGrade={steep:F2}");
    }
    static void Ride(StreamWriter results,WestRide path,bool keys,string branch,string style,int lag=0)
    {
        bool main=path.Extended;
        bool show=!keys&&branch=="RRR"&&style=="pilot"&&lag==0;
        var rider=new BikeMotion(path);
        const float dt=1f/120;
        int step=0,slow=0,slowFinal=0,slowRun=0,longest=0,hit=0,jumps=0,clean=0,recover=0;
        float peak=0,low=50,mid=0,finish=0,amax=0,bank=0,maxOffset=0;
        float turn=0,press=0,brake=0,pitch=0;
        string choice="";
        var queue=new(float,float,float,float)[Max(1,lag+1)];
        using var plot=show?Sheet("ride","tick,s,v,x,impact,grade,press,brake,height,air"):null;
        for(;step<120*800&&rider.S<path.Length;step++){
            float s=rider.S;
            float marker=path.Decision(s);
            int n=main?(marker==WestRide.Slab?0:marker==WestRide.Creek?1:2):0;
            if(!keys||step%12==0)BikePilot.Read(rider,path,branch[n]=='R',out turn,out press,out brake,out pitch,keys);
            if(style=="hold")press=1;
            if(style=="loose")press=0;
            if(style=="mash")press=(step/57)%2;
            if(style=="stops"&&step%8200>7520)brake=1;
            if(style=="reset"&&recover<9&&s>=path.Length*(recover+1)/10){rider.Reset(true);recover++;}
            queue[(step+lag)%queue.Length]=(turn,press,brake,pitch);
            var (t,p,b,r)=queue[step%queue.Length];
            rider.Step(dt,t,p,b,r,keys);
            if(s<marker&&rider.S>=marker)choice+=rider.Wood?"R":"L";
            if(main&&mid==0&&rider.S>=2410)mid=(step+1)*dt;
            if(main&&finish==0&&rider.S>=path.Seam)finish=(step+1)*dt;
            if(main&&mid>0&&finish==0){
                low=Min(rider.Speed,low);
                if(rider.Speed<5)slowFinal++;
            }
            if(rider.Speed<5){slow++;slowRun++;longest=Max(longest,slowRun);}else slowRun=0;
            if(rider.Impact>.01f)hit++;
            if(rider.LastJump>.6f){jumps++;if(rider.Clean)clean++;}
            peak=Max(peak,rider.Speed);amax=Max(amax,rider.Height);
            bank=Max(bank,Abs(rider.Lean));
            maxOffset=Max(maxOffset,Abs(rider.Offset-rider.Side(s)));
            if(show&&step%12==0)plot.WriteLine($"{step},{rider.S},{rider.Speed},{rider.Offset},{rider.Impact},{path.Grade(s,5)},{p},{b},{rider.Height},{rider.Air}");
        }
        results.WriteLine($"{main},{style},{keys},{branch},{lag},{choice},{step},{step*dt:F3},{rider.S:F2},{hit},{peak*3.6f:F2},{(finish-mid):F3},{low*3.6f:F2},{slowFinal*dt:F3},{slow*dt:F3},{longest*dt:F3},{jumps},{clean},{amax:F3},{bank:F2},{maxOffset:F3}");
        if(show)Console.WriteLine($"RRR {step} steps {step*dt:F3}s {hit} hits. Last climb {finish-mid:F2}s min={low*3.6f:F1}km/h. Under 18 total={slow*dt:F1}s consecutive={longest*dt:F1}s. Jumps {clean}/{jumps}.");
    }
    static void Main(string[] args)
    {
        System.Globalization.CultureInfo.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
        folder=args[0];Survey(args[1]);
        using var log=Sheet("times","long,mode,digital,request,lag,chosen,steps,time,s,hits,peak,climb,low,under18climb,under18,longest,jumps,clean,height,lean,offset");
        foreach(string lane in new[]{"RRR","LLL"})foreach(bool keys in new[]{false,true})Ride(log,trail,keys,lane,"pilot");
        foreach(string style in new[]{"hold","loose","mash"})Ride(log,trail,false,"RRR",style);
        if(!args.Contains("all"))return;
        foreach(bool keys in new[]{false,true}){
            foreach(string branch in new[]{"R","L"})Ride(log,shortRide,keys,branch,"pilot");
            foreach(string style in new[]{"stops","reset"})Ride(log,trail,keys,"RLR",style);
            foreach(int lag in new[]{0,6,12,18})foreach(string path in new[]{"RRR","RRL","RLR","RLL","LRR","LRL","LLR","LLL"})
                if(lag!=0||path!="RRR"&&path!="LLL")Ride(log,trail,keys,path,"pilot",lag);
        }
    }
}
