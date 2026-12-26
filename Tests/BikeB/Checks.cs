using System;
using System.IO;
using Altitude;
using static System.MathF;

static class Checks
{
    const float dt=1f/120;
    const int Cap=18000;
    static WestSlope trail;
    static int fail;
    static void Check(bool ok, string name)
    {
        if(!ok){Console.WriteLine("FAIL "+name);fail++;}
    }
    public static int Run(WestSlope p,string dir)
    {
        trail=p;
        Console.WriteLine("Offline controls and contact tests. All comparisons use the same model, path and controller policy.");
        using var f=new StreamWriter(Path.Combine(dir,"samples.csv"));
        const string header="policy,route,keys,period,phase,delay,power,seed,complete,branch,t,hits,takeoff,land,clean,maxh,floor,gravity,ballistic,tilt,maxstep";
        f.WriteLine(header);
        // A held axis changes only at sample times. Matched phases, path, steering and lag.
        foreach(bool wood in new[]{true,false})
        foreach(int period in new[]{2,4,8,12,20})
        foreach(int index in new[]{0,1,2,3,4,5}) {
            bool keys=period>=12;
            int phase=(index*7)%period;
            int lag=period<=4?3:period==8?5:period==12?7:9;
            float force=keys?1:index%3==0?.68f:index%3==1?.85f:1;
            int seed=271921+period*107+index*101;
            foreach(string mode in new[]{"cue","hold","mash","off","late","bad","random","predict"})
                Poll(f,wood,keys,period,phase,lag,force,seed,mode);
        }
        // Inspect the original BikePilot without changing cadence or adding a delay.
        foreach(bool wood in new[]{true,false})
        foreach(bool keys in new[]{true,false})
            Poll(f,wood,keys,keys?12:1,0,0,1,0,"auto");
        foreach(bool wood in new[]{true,false})
        foreach(int period in new[]{6,12,18,24,36,48,60,72,96,120})
        foreach(int phase in new[]{0,1,2})
            Poll(f,wood,false,1,0,0,1,period,"beat",phase);
        foreach(bool wood in new[]{true,false})
        foreach(int skew in new[]{-15,-9,-4,0,4,8,12,16,20,24,28,32,40,48})
            Poll(f,wood,false,1,0,0,1,skew,"offset");
        // These parameters and random seeds were withheld until the candidate was frozen.
        using var extra=new StreamWriter(Path.Combine(dir,"holdout.csv"));
        extra.WriteLine(header);
        var driver=new Random(998721);
        foreach(bool wood in new[]{true,false})
        foreach(int period in new[]{3,6,10,18})
        for(int trial=0;trial<6;trial++){
            bool keys=period>=10;
            int seed=driver.Next(100000,900000);
            int phase=driver.Next(period),lag=driver.Next(1,15);
            float force=keys?1:driver.Next(55,101)*.01f;
            foreach(string mode in new[]{"cue","hold","mash","random"})
                Poll(extra,wood,keys,period,phase,lag,force,seed,mode);
        }
        ChecksForRecovery();
        Profile(dir);
        Console.WriteLine($"Controls and motion, failures={fail}");
        return fail==0?0:1;
    }
    struct Input{public float steer,press,brake,pitch;}
    static float HeightWithRig(BikeMotion b,out float angle)
    {
        float s=b.S,x=b.Offset-b.Side(s),slope=Tan(b.Slip);
        UnityEngine.Vector3 Wheel(float d)=>trail.Point(s+d,b.Side(s+d)+x+d*slope);
        var f=Wheel(.62f);var r=Wheel(-.62f);
        var d=f-r;
        angle=b.Angle-Atan2(d.y,Sqrt(d.x*d.x+d.z*d.z))*180/PI;
        return .5f*(f.y+r.y)+b.Height;
    }
    static void Poll(StreamWriter log,bool wood,bool keys,int period,int phase,int delay,float power,int seed,string mode,int beatPhase=0)
    {
        var b=new BikeMotion(trail);
        var rand=new Random(seed);
        var presses=new Random(seed^417);
        Input raw=default, applied=default;
        var queue=new Input[delay+1];
        int hits=0,lift=0,land=0,clean=0,steps=0,floor=0;
        float peak=0,gerr=0,herr=0,turnStep=0,maxstep=0;
        int randomUntil=0; bool pushing=false;
        while(b.S<trail.Length&&steps<Cap){
            int t=steps++;
            if(t==0||(t+phase)%period==0){
                BikePilot.Read(b,trail,wood,out raw.steer,out raw.press,out raw.brake,out raw.pitch,keys);
                float lip=BikeMotion.ToLip(b.S);
                bool stock=mode is "auto" or "beat" or "offset";
                if(!stock&&!keys){
                    raw.steer=Math.Clamp(raw.steer+.054f*((float)rand.NextDouble()-.5f),-1,1);
                    raw.pitch=Math.Clamp(raw.pitch+.11f*((float)rand.NextDouble()-.5f),-1,1);
                }
                if(mode=="beat")raw.press=((t+beatPhase*seed/3)/seed)%2;
                if(mode=="offset")raw.press=lip>1.7f-seed*b.Speed*dt&&lip<15.6f?1:0;
                if(!stock){
                    float anticip=1.7f+b.Speed*(delay+.5f*period)*dt;
                    float release=mode=="predict"?anticip:mode=="late"?0:4;
                    float start=mode=="predict"?16:22;
                    raw.press=lip>release&&lip<start?power:0;
                    if(mode=="hold")raw.press=power;
                    if(mode=="off")raw.press=0;
                    if(mode=="mash")raw.press=((t+seed%52)/52)%2*power;
                    if(mode=="random"){
                        if(t>=randomUntil){pushing=!pushing;randomUntil=t+presses.Next(15,120);}
                        raw.press=pushing?power:0;
                    }
                    if(mode=="bad")raw.pitch=(seed&1)==0?-1:1;
                }
            }
            queue[t%queue.Length]=raw;
            applied=queue[(t+1)%queue.Length];
            float s=b.S,vy=b.Vertical,h0=0,rot0=0;
            bool air=!b.Grounded;
            if(air)h0=HeightWithRig(b,out rot0);
            b.Step(dt,applied.steer,applied.press,applied.brake,applied.pitch,keys);
            bool valid=float.IsFinite(b.S+b.Speed+b.Offset+b.Turn+b.Lean+b.Height+b.Vertical+b.Angle+b.Pump+b.Slip)
                &&b.S>=s&&b.Speed>=0&&b.Height>=0&&b.Height<5;
            if(!valid){Check(false,$"state {mode} {seed} {steps}");break;}
            if(b.Impact>.04f)hits++;
            if(b.Released)lift++;
            if(b.LastJump>6){land++;if(b.Clean)clean++;}
            if(air){
                float h1=HeightWithRig(b,out float rot1);
                turnStep=Max(turnStep,Abs(rot1-rot0));
                if(!b.Grounded){
                    if(b.Height==0)floor++;
                    gerr=Max(gerr,Abs(b.Vertical-(vy-9.81f*dt)));
                    herr=Max(herr,Abs(h1-h0-(vy-4.905f*dt)*dt));
                }
            }
            maxstep=Max(maxstep,b.S-s);
            peak=Max(peak,b.Height);
        }
        Check(b.S>=trail.Length,$"finish {mode} {seed}");
        log.WriteLine($"{mode},{(wood?"W":"E")},{keys},{period},{(mode=="beat"?beatPhase:phase)},{delay},{power:F2},{seed},{b.S>=trail.Length},{(b.Wood?"W":"E")},{steps*dt:F3},{hits},{lift},{land},{clean},{peak:F2},{floor},{gerr:F7},{herr:F7},{turnStep:F2},{maxstep:F4}");
    }
    static void Profile(string dir)
    {
        using var log=new StreamWriter(Path.Combine(dir,"cost.csv"));
        log.WriteLine("batch,steps,elapsedMs,usPerStep,threadBytes");
        var b=new BikeMotion(trail);
        var sw=new System.Diagnostics.Stopwatch();
        // In-process closed-loop microbenchmark, including the original pilot.
        // Excludes startup, file output, the first warm-up batch and Unity rendering.
        for(int i=-1;i<7;i++){
            int n=0;
            long bytes=GC.GetAllocatedBytesForCurrentThread();
            sw.Restart();
            for(int repeat=0;repeat<6;repeat++){
                b.Reset(false);
                while(b.S<trail.Length&&n<Cap*6){
                    BikePilot.Read(b,trail,(repeat&1)==0,out var turn,out var press,out var brake,out var pitch);
                    b.Step(dt,turn,press,brake,pitch,false);n++;
                }
            }
            sw.Stop();
            long heap=GC.GetAllocatedBytesForCurrentThread()-bytes;
            double ms=sw.Elapsed.TotalMilliseconds;
            if(i>=0)log.WriteLine($"{i},{n},{ms:F5},{ms*1000/n:F5},{heap}");
        }
    }
    static void ChecksForRecovery()
    {
        // No launch caused by disconnect clearing a live press.
        var b=new BikeMotion(trail);
        while(b.S<93.9f)b.Step(dt,0,b.S>82?1:0,0,0,false);
        b.Clear();
        Check(b.Pump==0&&b.Turn==0&&!b.Released,"Clear input axes");
        for(int i=0;i<30;i++){b.Step(dt,0,0,0,0,false);Check(!b.Released,"Clear released a jump");}
        // Clear in midair must not stop gravity. Rescue returns to the same route without stored spring.
        b.Reset(false);
        for(int i=0;i<Cap&&b.Grounded;i++)b.Step(dt,0,b.S>80&&b.S<94?1:0,0,0,false);
        Check(!b.Grounded,"flight missing");
        b.Clear();
        float v=b.Vertical;
        b.Step(dt,0,0,0,0,false);
        Check(!b.Grounded&&Abs(b.Vertical-v+9.81f*dt)<.0001,"midair clear");
        float at=b.S;
        b.Reset(true);
        Check(b.Grounded&&b.Height==0&&b.Vertical==0&&b.Angle==0&&b.Turn==0&&b.Pump==0&&b.S<at,"rescue");
        // A pause and a zero-length tick cannot change the trajectory.
        var refBike=new BikeMotion(trail);
        b.Reset(false);
        for(int i=0;i<Cap&&b.S<trail.Length;i++){
            BikePilot.Read(refBike,trail,true,out var turn,out var push,out var brake,out var pitch);
            b.Step(0,-1,1,1,-1,true);
            b.Step(dt,turn,push,brake,pitch,false);
            refBike.Step(dt,turn,push,brake,pitch,false);
            if(b.S!=refBike.S||b.Offset!=refBike.Offset||b.Height!=refBike.Height||b.Pump!=refBike.Pump||b.Speed!=refBike.Speed||b.Angle!=refBike.Angle){
                Check(false,"deterministic restart");break;
            }
        }
        b.Reset(false);
        for(int i=0;i<900;i++)b.Step(dt,0,1,i>240?1:0,0,true);
        Check(b.Speed==0,"brake must beat crouch");
        for(int i=0;i<360;i++)b.Step(dt,0,0,0,0,true);
        Check(b.Speed>1,"restart after brake");
    }
}
