using System;
using System.IO;
using Altitude;
using static System.MathF;
static class Abuse
{
    const float dt=1f/120f;
    public static int Run(WestSlope path,string folder)
    {
        int fail=0;
        using var file=new StreamWriter(Path.Combine(folder,"stress.csv"));
        file.WriteLine("seed,mode,wood,keys,period,pressure,t,finish,hits,airhits,released,tiny,double,flight,clean,hmax,yerr,edge,heap");
        foreach(string mode in new[]{"pressure","hold","wrong","right","random","stutter","brake","clear","coast","airpush"})
        for(int index=0;index<20;index++)
        {
            bool digital=index%2==0&&mode is not "pressure" and not "hold";
            bool deck=index<10;
            int seed=130474+index*97;
            var noise=new Random(seed);
            int period=mode is "pressure" or "hold"?2:digital?noise.Next(12,21):noise.Next(1,7);
            float pressure=mode is "pressure" or "hold"?(index%10+1)*.1f:1;
            int n=0,hit=0,airhit=0,releases=0,shorts=0,doubles=0,jumps=0,clean=0,edge=0;
            float turn=0,press=0,brake=0,pitch=0,high=0,yerr=0,prevLift=-100;
            var b=new BikeMotion(path);
            long bytes=GC.GetAllocatedBytesForCurrentThread();
            while(b.S<path.Length&&n<22000){
                if(n%period==0){
                    BikePilot.Read(b,path,deck,out turn,out press,out brake,out pitch,digital);
                    float lip=BikeMotion.ToLip(b.S);
                    switch(mode){
                    case "pressure":press*=pressure;break;
                    case "hold":press=pressure;break;
                    case "wrong":turn=-turn;break;
                    case "right":turn=1;break;
                    case "random":turn=noise.Next(-1,2);press=noise.Next(0,2);brake=noise.Next(0,12)==0?1:0;pitch=noise.Next(-1,2);break;
                    case "stutter":press=n%48<24?1:0;pitch=noise.Next(-1,2);break;
                    case "brake":if(lip<5&&lip>1){press=0;brake=1;}break;
                    case "clear":if(lip<6&&lip>1){b.Clear();press=0;}break;
                    case "coast":turn=press=brake=pitch=0;break;
                    case "airpush":if(!b.Grounded){turn=(index&2)==0?1:-1;pitch=noise.Next(-1,2);brake=1;}break;
                    }
                }
                float s=b.S,y=b.Height,v=b.Vertical;
                bool air=!b.Grounded;
                if(air)y+=b.Surface(s,b.Offset-b.Side(s));
                b.Step(dt,turn,press,brake,pitch,digital);
                n++;
                if(!float.IsFinite(b.S+b.Height+b.Angle+b.Vertical+b.Speed+b.Offset+b.Lean+b.SideSpeed)||b.Height<0||b.S<s)
                    throw new Exception($"invalid {mode} {seed} @ {s}");
                if(b.Impact>.04f){hit++;if(air)airhit++;}
                if(b.Released)releases++;
                if(b.S>=218&&b.S<=276&&b.Wood!=WestSlope.OnWood(b.S,b.Offset))edge++;
                if(b.Land>0){
                    if(b.LastJump<.5f)shorts++;
                    if(b.LastJump>6){jumps++;if(b.Clean)clean++;}
                }
                if(!air&&(!b.Grounded||b.Land>0)){
                    if(b.S-prevLift<7)doubles++;
                    prevLift=b.S;
                }
                if(air&&!b.Grounded){
                    float yy=b.Surface(b.S,b.Offset-b.Side(b.S))+b.Height;
                    yerr=Max(yerr,Abs(yy-y-(v-4.905f*dt)*dt));
                }
                high=Max(high,b.Height);
            }
            long cost=GC.GetAllocatedBytesForCurrentThread()-bytes;
            bool ok=b.S>=path.Length&&high<5&&edge==0;
            if(!ok){fail++;Console.WriteLine($"fail {seed} {mode} h={high} s={b.S} x={edge}");}
            file.WriteLine($"{seed},{mode},{b.Wood},{digital},{period},{pressure:F2},{n*dt:F3},{b.S>=path.Length},{hit},{airhit},{releases},{shorts},{doubles},{jumps},{clean},{high:F2},{yerr:F7},{edge},{cost}");
        }
        Console.WriteLine($"Stress 200, failures={fail}");
        return fail>0?1:0;
    }
}
