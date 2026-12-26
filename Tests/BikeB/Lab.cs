using System;
using System.IO;
using Altitude;
using static System.MathF;
static class Lab
{
    static readonly WestSlope path=new WestSlope();
    const float dt=1f/120f;
    static StreamWriter all, jumps;
    public static int Run(string dir,bool full)
    {
        using var data=new StreamWriter(Path.Combine(dir,"table.csv"));all=data;
        using var events=new StreamWriter(Path.Combine(dir,"jumps.csv"));jumps=events;
        all.WriteLine("key,t,deck,hits,release,jump,clean,range,vmax,hmax,minclear,airfloor,ysag,gpitch,landdv,s307,s592");
        jumps.WriteLine("key,launch,v,vz,push,manual,land,dist,h,flight,pitch,drop,dv,clean");
        foreach(bool digital in new[]{false,true})
        foreach(bool wood in new[]{true,false})
        foreach(string mode in new[]{"timed","neutral","hold","pump","steer","always","spam","pull","dive","early","late","mid","slow","front","back","warm","level","touch","chop"}){
            if(!wood&&mode is "neutral" or "hold" or "pump")continue;
            if(digital&&mode is "mid" or "slow" or "front" or "back" or "warm")continue;
            Ride(mode,wood,digital);
        }
        return full?Checks.Run(path,dir)|Abuse.Run(path,dir):0;
    }
    static void Ride(string mode,bool wood,bool digital)
    {
        var b=new BikeMotion(path);
        int tick=0,hits=0,release=0,lands=0,clean=0,floor=0;
        float maxheight=0,peak=0,minclear=10,airerr=0,gpitch=0,dv=0;
        float turn=0,push=0,brake=0,pitch=0,launch=0,v0=0,vz=0,p0=0,peakjump=0,t0=0,s307=0,s592=0;
        bool manual=false;
        string key=(digital?"K":"A")+(wood?"W":"E")+"-"+mode;
        while(tick<21600&&b.S<path.Length){
            if(!digital||tick%12==0){
                BikePilot.Read(b,path,wood,out turn,out push,out brake,out pitch,digital);
                switch(mode){
                    case "neutral":turn=push=brake=pitch=0;break;
                    case "hold":turn=brake=pitch=0;push=1;break;
                    case "pump":turn=0;break;
                    case "steer":push=brake=pitch=0;break;
                    case "always":push=1;break;
                    case "spam":push=(tick/52)%2;break;
                    case "pull":pitch=1;break;
                    case "dive":pitch=-1;break;
                    case "mid":if(!digital)push*=.62f;break;
                    case "slow":if(!digital)push=Math.Clamp((BikeMotion.ToLip(b.S)-.1f)*.31f,0,1)*(BikeMotion.ToLip(b.S)<16?1:0);break;
                    case "front":if(!digital)pitch=-.33f;break;
                    case "back":if(!digital)pitch=.33f;break;
                    case "level":pitch=0;break;
                    case "touch":pitch=b.Vertical<-4.5f&&b.Height<1.35f&&b.Height>.51f?(digital?1:.35f):0;break;
                    case "chop":pitch=((tick/19)%2)*2-1;break;
                    case "warm":if(!digital)pitch=b.Air>.46f?Math.Clamp(b.Angle*.048f,-.33f,.33f):0;break;
                    case "early":push=BikeMotion.ToLip(b.S)>7&&BikeMotion.ToLip(b.S)<20?1:0;break;
                    case "late":push=BikeMotion.ToLip(b.S)>-1.2&&BikeMotion.ToLip(b.S)<12?1:0;break;
                }
            }
            float prev=b.S,v=b.Speed,off=b.Offset-b.Side(prev),height=b.Height,vy=b.Vertical,ang=b.Angle;
            bool air=!b.Grounded;
            float y=air?b.Surface(prev,off)+height:0;
            b.Step(dt,turn,push,brake,pitch,digital);
            tick++;
            if(!float.IsFinite(b.Speed+b.S+b.Offset+b.Angle+b.Height+b.Vertical+b.SideSpeed+b.Lean)||b.S<prev||b.Height<0)
                throw new Exception($"{key}@{tick} invalid state");
            if(b.S>=307&&s307==0)s307=tick*dt;
            if(b.S>=592&&s592==0)s592=tick*dt;
            if(b.Impact>.04f)hits++;
            if(b.Released)release++;
            if(!air&&!b.Grounded){launch=prev;v0=v;vz=b.Vertical;p0=push;t0=(tick-1)*dt;manual=b.Released;peakjump=0;}
            if(air&&!b.Grounded){
                float y1=b.Surface(b.S,b.Offset-b.Side(b.S))+b.Height;
                airerr=Max(airerr,Abs(y1-y-(vy-4.905f*dt)*dt));
                if(b.Height<=0)floor++;
            }
            peakjump=Max(peakjump,b.Height);
            if(b.Land>0){
                gpitch=Max(gpitch,Abs(b.Angle-ang));dv=Max(dv,Abs(b.Speed-v));
                if(b.LastJump>6){lands++;if(b.Clean)clean++;}
                jumps.WriteLine($"{key},{launch:F3},{v0:F2},{vz:F2},{p0:F2},{manual},{b.S:F2},{b.LastJump:F2},{peakjump:F2},{tick*dt-t0:F3},{ang:F2},{vy:F2},{b.Speed-v:F3},{b.Clean}");
            }
            if(b.DeckNow)minclear=Min(minclear,WestSlope.WoodHalf-Abs(b.Offset-b.Side(b.S)));
            peak=Max(peak,b.Speed);maxheight=Max(maxheight,b.Height);
        }
        all.WriteLine($"{key},{tick*dt:F3},{b.Wood},{hits},{release},{lands},{clean},{b.Longest:F2},{peak:F2},{maxheight:F2},{minclear:F2},{floor},{airerr:F7},{gpitch:F2},{dv:F2},{s307:F3},{s592:F3}");
        Console.WriteLine($"{key,-11} t={tick*dt:F3} {(b.Wood?"deck ":"earth")} hit={hits} lift={release} clean={clean}/{lands} max={b.Longest:F2} h={maxheight:F2} floor={floor} yErr={airerr:F6} landAngle={gpitch:F2} dV={dv:F2}");
    }
}
