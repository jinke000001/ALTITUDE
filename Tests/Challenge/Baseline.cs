using System;
using System.IO;
using System.Linq;
using UnityEngine;
using static UnityEngine.Mathf;
namespace Altitude
{
    static partial class Bench
    {
        static StreamWriter tab,events;
        static RiverSurvey river;
        static AirTrack.HeightAt heightQuery;
        static string folder;
        const float dt=1/120f;
        static void Require(bool ok,string why){if(!ok)throw new Exception(why);}
        static StreamWriter Csv(string name,string header){
            var w=File.CreateText(Path.Combine(folder,name+".csv"));
            w.WriteLine(header);return w;
        }
        static void Main(string[] args)
        {
            System.Globalization.CultureInfo.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
            folder=args[0];
            if(args.Contains("river")){
                river=new RiverSurvey(args[1]);heightQuery=river.Height;
            }else heightQuery=new Survey(args[1]).Height;
            using var r=Csv("results","sport,long,mode,key,branch,status,distance,time,penalty,gates,accurate,hit,peak,detail");
            using var t=Csv("events","sport,long,mode,key,branch,time,s,n,x,y,z,ax,ay,margin,proper");
            tab=r;events=t;
            if(args.Contains("trace"))FlightTape(args[1]);
            if(args.Contains("snow")){WindTape(args[4]);Edges();}
            if(args.Contains("upstream"))RiverChecks(args.Contains("full"));
            if(args.Contains("stops")){Stops();Bars();}
            if(args.Contains("plane"))Rejoin();
            if(args.Contains("lanes"))Choices();
            if(args.Contains("plane"))Flights();
            if(args.Contains("brief"))return;
            if(args.Contains("old")){
                var current=heightQuery;heightQuery=new Survey(args[2]).Height;Air(false,"idle-coast",false,false);heightQuery=current;
            }
            if(args.Contains("tape")){Tape(args[3],"frost",0);Tape(args[3],"roots",9675);}
            foreach(bool lon in args.Contains("long")?new[]{false,true}:new[]{false}){
                foreach(string mode in new[]{"idle","push","steer","race"}){
                    foreach(bool keys in mode=="race"?new[]{false,true}:new[]{false})
                    foreach(bool alt in mode=="race"?new[]{false,true}:new[]{false}){
                        if(!lon||mode=="race"||mode=="idle"){
                            Air(lon,mode,keys,alt);Bike(lon,mode,keys,alt);
                            if(!args.Contains("focus")){
                                if(!alt||lon)Ski(lon,mode,keys,alt);
                                if(!alt)Rally(lon,mode,keys);
                            }
                        }
                    }
                }
            }
        }
        static void Result(string sport,bool lon,string mode,bool keys,bool alt,string status,float s,int tick,float fine,int gates,int accurate,int hit,float peak,string detail=""){
            var line=$"{sport},{lon},{mode},{keys},{alt},{status},{s:F2},{tick*dt:F3},{fine:F1},{gates},{accurate},{hit},{peak:F2},{detail}";
            tab.WriteLine(line);Console.WriteLine(line);
        }
        static void Filter(string mode,ref float t,ref float p,ref float g,ref float b)
        {
            if(mode=="idle"||mode=="idle-coast")t=p=g=b=0;
            if(mode=="push"){t=p=b=0;g=1;}
            if(mode=="steer")p=g=b=0;
        }
        static void Air(bool lon,string mode,bool key,bool high)
        {
            var r=new HeadwaterTrack(lon);var pilot=new HeadwaterPilot();
            r.Reset(false);
            int tick=0,precise=0,hit=0;float v=0,min=999;
            string state="limit";
            var surface=heightQuery;
            while(tick<120*(lon?540:100)){
                var before=r.Craft.Position;
                var gate=r.Target;var alt=r.Alternate;
                pilot.Read(r,high,high,key,out var turn,out var pitch,out var gas);
                float stop=0;Filter(mode,ref turn,ref pitch,ref gas,ref stop);
                r.Fly(dt,turn,pitch,gas,stop,key);
                var p=r.Craft.Position;tick++;v=Max(v,r.Craft.Speed);
                var room=r.Margin(surface);min=Min(min,room);
                if(room<=0||r.OutOfPlay()){state=room<=0?"collision":"boundary";if(room<=0)hit++;break;}
                var pass=r.Advance(before);
                if(pass!=AirTrack.Transit.None){
                    var q=r.LastCrossing;float lateral=Abs(gate.Across(q)),vertical=Abs(gate.Centre.y-q.y);
                    if(alt.sqrMagnitude>0){
                        if(!r.Upstream)vertical=Min(vertical,Abs(alt.y-q.y));
                        else if(r.Outer){lateral=Abs(Vector3.Dot(q-alt,gate.Right));vertical=Abs(alt.y-q.y);}
                    }
                    bool core=lateral<=18&&vertical<=Precision(r.Next-1);
                    if(core)precise++;
                    events.WriteLine($"air,{lon},{mode},{key},{high},{tick*dt:F3},{r.Progress:F2},{r.Next},{q.x:F2},{q.y:F2},{q.z:F2},{lateral:F2},{vertical:F2},{room:F2},{core}");
                    if(pass==AirTrack.Transit.Outside){state="miss";break;}
                    if(r.Done||!lon&&r.Upstream){state="finish";break;}
                }
                if(!r.Upstream&&p.z<gate.Centre.z-650){state="turned";break;}
            }
            var c=r.Craft.Position;
            Result("air",lon,mode,key,high,state,r.Progress,tick,1.5f*(r.Next-precise),r.Next,precise,hit,v,$"{c.x:F1}/{c.y:F1}/{c.z:F1} clearance={min:F2}");
        }
        static void Bike(bool lon,string mode,bool key,bool wood)
        {
            var path=new WestRide(new WestSlope(),lon);
            var baseMotion=lon?null:new ShortBikeMotion(new WestSlope());
            var b=new BikeMotion(path);int tick=0,hit=0,land=0,pumps=0;
            float turn=0,pitch=0,gas=0,brake=0,v=0;
            while(tick<120*(lon?700:115)&&b.S<path.Length){
                if(!key||tick%12==0)BikePilot.Read(b,path,wood,out turn,out gas,out brake,out pitch,key);
                Filter(mode,ref turn,ref pitch,ref gas,ref brake);
                b.Step(dt,turn,gas,brake,pitch,key);tick++;
                if(!lon){
                    baseMotion.Step(dt,turn,gas,brake,pitch,key);
                    Require(baseMotion.S==b.S&&baseMotion.Speed==b.Speed&&baseMotion.Turn==b.Turn&&
                            baseMotion.Wood==b.Wood&&baseMotion.Offset==b.Offset&&baseMotion.Impact==b.Impact,
                            "short and shared controller diverged at "+tick);
                }
                if(b.Impact>.01f)hit++;
                if(b.LastJump>.5f&&b.Clean)land++;
                if(b.Released)pumps++;
                if(tick%30==0)events.WriteLine($"bike,{lon},{mode},{key},{wood},{tick*dt:F3},{b.S:F2},{b.Speed:F2},{b.Offset:F2},{b.SideSpeed:F2},{b.Height:F2},{turn:F2},{gas:F2},{path.Curvature(b.S,3.4f):F5},{b.Wood}");
                v=Max(v,b.Speed);
            }
            Result("bike",lon,mode,key,wood,b.S>=path.Length?"finish":"limit",b.S,tick,0,pumps,land,hit,v,$"{b.Longest:F2}m {b.Wood}");
        }
        static void Ski(bool lon,string mode,bool key,bool shelf){
            var p=new NorthPiste(new SnowBowl(),lon);var b=new NorthRace(p);b.Reset();
            int tick=0,hit=0;float v=0,t=0,g=0,a=0,y=0;
            while(tick<120*(lon?800:110)&&!b.Finished){
                if(!key||tick%12==0)NorthPilot.Read(b,key,shelf,false,out t,out g,out a);
                Filter(mode,ref t,ref y,ref g,ref a);
                b.Step(t,y,g,a,key);tick++;if(b.Graze>0)hit++;v=Max(v,b.Skis.Speed);
            }
            Result("ski",lon,mode,key,shelf,b.Finished?"finish":"limit",b.Distance,tick,b.Misses*1.5f,b.Passed,b.Tight,hit,v,$"post {b.Posts}/{p.GateCount}");
        }
    }
    public sealed partial class SnowBowl{public void MoveLift(float dt){}}
}
