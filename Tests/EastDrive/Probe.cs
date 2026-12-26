using System;
using System.IO;
using System.Globalization;
using static System.Math;

namespace Altitude
{
    static partial class Probe
    {
        static readonly MountainPath original=new MountainPath();
        static readonly EastPath path=new EastPath(original);
        static readonly EastDriver pilot=new EastDriver(path);
        const float dt=1f/120;
        static string home;
        static StreamWriter laps;
        static string FileFor(string name)=>Path.Combine(home,name);
        static void Advance(RallyCar car,float x,float gas,float brake,bool digital)
        {
            float s=car.S;
            car.Bank=path.Bank(s);
            car.Step(dt,x,gas,brake,digital,path.Curvature(s),path.Grade(s),MountainPath.Half);
        }

        static void Run(bool digital=false,int hold=1,int delay=0,float preview=.72f,float band=.65f,float pace=1,
                        bool record=false,bool verbose=true,int horizon=999,bool single=false,float grid=0,int reading=0)
        {
            using var tape=record?new StreamWriter(FileFor("axes.csv")):null;
            tape?.WriteLine("run,tick,source,steer,throttle,brake,pitch,applied,s_m,offset_m,speed_mps,impact,digital,resets,clear");
            var car=new RallyCar();car.Reset();
            if(record)pilot.Reset();
            int tick=0,atLink=0,atOld=0,atBridge=0,first=-1,gasTicks=0,brakeTicks=0;
            float x=0,w=0,b=0,peak=0,maxX=0,minV=100,angle=0;
            var ring=new EastDriver.Sight[delay+1];
            int[] spotted=new int[EastSigns.Count];
            Array.Fill(spotted,-1);
            EastDriver.Card Visible(EastDriver.Card card,int skip)
            {
                if(card.Kph==0||card.Metres>horizon||single&&skip>0)return default;
                if(reading==0)return card;
                if(!EastSigns.Read(car.S,out var sign,skip))throw new Exception("missing sign");
                if(spotted[sign.Index]<0)spotted[sign.Index]=tick;
                return tick-spotted[sign.Index]<reading?default:card;
            }
            while(car.S<EastRoute.Length && tick<120*1000){
                if(record)pilot.Read(car,out x,out w,out b);
                else{
                    var frame=pilot.Observe(car,preview);
                    // Optional degraded observations: round speed and visible alignment,
                    // withhold early/secondary signs or delay recognition of each new symbol.
                    float aim=grid>0?(float)Round(frame.Aim/grid)*grid:frame.Aim;
                    float speed=grid>0?(float)Round(frame.Speed*3.6f)/3.6f:frame.Speed;
                    ring[tick%ring.Length]=new EastDriver.Sight(speed,aim,Visible(frame.Near,0),Visible(frame.Next,1));
                    if(tick%hold==0){
                        var seen=ring[Max(0,tick-delay)%ring.Length];
                        EastDriver.React(seen,out x,out w,out b,digital,pace,band);
                    }
                }
                if(!float.IsFinite(x+w+b)||Abs(x)>1||w<0||b<0||w>1||b>1||w*b>0||
                    digital&&(x!=Round(x)||w!=Round(w)||b!=Round(b)))throw new Exception("axes");
                float before=car.S;
                Advance(car,x,w,b,digital);
                tape?.WriteLine($"1,{tick},signs,{x:R},{w:R},{b:R},0,{car.AppliedSteer:R},{car.S:R},{car.Offset:R},{car.Speed:R},{car.Impact:R},0,0,0");
                tick++;
                if(before<EastRoute.Prefix&&car.S>=EastRoute.Prefix)atLink=tick;
                if(before<EastRoute.Offset&&car.S>=EastRoute.Offset)atOld=tick;
                if(before<EastRoute.BridgeStart&&car.S>=EastRoute.BridgeStart)atBridge=tick;
                if(w>.05f)gasTicks++;
                if(b>.05f)brakeTicks++;
                if(car.Impact>.04f&&first<0)first=(int)car.S;
                if(tick>800)minV=Min(minV,car.Speed);
                peak=Max(car.Speed,peak);maxX=Max(maxX,Abs(car.Offset));angle=Max(angle,Abs(car.Heading));
            }
            if(car.S<EastRoute.Length||!float.IsFinite(car.S+car.Speed+car.Heading)||atBridge<=atOld||atOld<=atLink||atLink==0)
                throw new Exception("incomplete");
            float seconds=tick*dt;
            string mode=digital?"keys":"axis";
            laps.WriteLine($"{mode},{hold},{delay},{preview:F2},{band:F2},{pace:F3},{seconds:F3},{car.Hits},{seconds+car.Hits:F3},{first},{maxX:F3},{angle*180/PI:F1},{minV*3.6:F1},{peak*3.6:F1},{gasTicks*dt:F1},{brakeTicks*dt:F1},{atLink*dt:F2},{atOld*dt:F2},{atBridge*dt:F2},{tick},{horizon},{(single?1:0)},{grid:F2},{(record?1:0)},{reading}");
            if(verbose)Console.WriteLine($"{mode} every {hold,2} lag={delay,2} preview={preview:F2} band={band:F2} pace={pace:F2}   {seconds:F2}s +{car.Hits,2}  first={first,5}  maxX={maxX:F2}  angle={angle*180/PI:F1}°   {minV*3.6:F1}..{peak*3.6:F1} km/h   link={atLink*dt:F2}  old={atOld*dt:F2} bridge={atBridge*dt:F2}");
        }

        static void Replay()
        {
            RunEvidence.File=FileFor("axes.csv");
            var report=new RunEvidence();var tape=InputTape.Read(report);
            var car=new RallyCar();car.Reset();
            var timeline=new Cues();
            for(int i=0;i<tape.Count;i++){
                var a=tape.Next(i,out int resets);
                if(resets!=0||a.Clear||a.Keys||car.S>=EastRoute.Length)throw new Exception("unexpected tape command");
                timeline.Observe(i,car,a);
                Advance(car,a.Turn,a.Gas,a.Brake,a.Keys);
                tape.Verify(i,car);
            }
            tape.End(tape.Count);
            if(!report.Passed||car.S<EastRoute.Length)throw new Exception("tape mismatch");
            timeline.Finish();
        }

        static void Main(string[] args)
        {
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;home=args[0];
            using var rows=new StreamWriter(FileFor("laps.csv"));
            laps=rows;
            laps.WriteLine("mode,hold,delay,preview,band,pace,s,hits,score,first,maxX,maxYaw,minKph,maxKph,gasS,brakeS,link,old,bridge,ticks,horizon,single,grid,tape,reading");
            Run(record:true);
            Replay();
            foreach(int delay in new[]{4,8,12,20})Run(hold:4,delay:delay);
            foreach(int delay in new[]{0,4,8,12})Run(true,16,delay);
            foreach(float pace in new[]{.88f,.94f,1.06f,1.12f,1.18f})Run(pace:pace);
            if(Array.IndexOf(args,"readability")>=0)
                foreach(int horizon in new[]{-1,30,45,60,75,90,105,125,160,999})
                foreach(bool single in new[]{false,true})
                foreach(bool digital in new[]{false,true})
                foreach(int delay in new[]{0,4,8,12})
                    Run(digital,digital?16:4,delay,horizon:horizon,single:single,grid:.2f,verbose:false);
            if(Array.IndexOf(args,"matrix")>=0)
                foreach(int hold in new[]{12,16,20})
                foreach(int delay in new[]{0,4,8,12})
                foreach(float preview in new[]{.50f,.62f,.74f,.86f,1.0f})
                foreach(float band in new[]{.35f,.65f,.95f})
                    Run(true,hold,delay,preview,band,verbose:false);
            if(Array.IndexOf(args,"recognition")>=0)
                foreach(int horizon in new[]{60,90,120,150,999})
                foreach(bool single in new[]{true,false})
                foreach(int reading in new[]{60,90,120,150,180})
                foreach(int hold in new[]{12,16,20})
                foreach(int delay in new[]{0,4,8})
                    Run(true,hold,delay,grid:.2f,horizon:horizon,single:single,reading:reading,verbose:false);
        }
    }
}
