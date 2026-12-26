using System;
using System.Globalization;
using Altitude;
using static System.Math;

static partial class DriveBench
{
    const float Dt = 1f / 120f;
    static int fails, checks;
    static readonly RallyCar Car = new RallyCar();
    static void Check(bool passed, string text)
    {
        checks++;
        if (passed) return;
        Console.WriteLine("FAIL " + text);
        fails++;
    }
    static void Tick(float x = 0, float gas = 0, float brake = 0, bool digital = false,
                     float k = 0, float up = 0, float width = 1e4f)
        => Car.Step(Dt, x, gas, brake, digital, k, up, width);
    static void StartAt(float speed)
    {
        Car.Reset();
        for (int i = 0; i < 3600 && Car.Speed < speed; i++) Tick(0, 1);
    }
    static void Straight()
    {
        for (int slope = -1; slope <= 1; slope++)
        {
            Car.Reset();
            int t100 = 0;
            for (int i=1; i<=120*30; i++) {
                Tick(0,1,0,false,0,slope*.08f);
                if (t100==0 && Car.Speed>=100/3.6f) t100=i;
            }
            Check(Car.Offset == 0 && Car.Heading == 0, "straight drift");
            Console.WriteLine($"grade={slope*.08:F2} 0-100={t100/120.0:F2}s at30s={Car.Speed*3.6:F2}km/h");
        }
        StartAt(100/3.6f);
        double start = Car.S;
        int time = 0;
        for (; time < 1200 && Car.Speed>.05; time++) Tick(0,0,1);
        Console.WriteLine($"100-0={time/120.0:F2}s {Car.S-start:F2}m");
        Check(Car.Speed < .06 && Car.S-start>30 && Car.S-start<60, "braking limits");
        for (int i=0; i<240; i++) Tick(.7f,0,1,false,0,-.12f);
        Check(Car.Speed < .01f && Abs(Car.Heading)<.001, "brake hold");
        StartAt(24);
        double before = Car.S;
        for (int i=0; i<120; i++) Tick(0,0,0,false,.01f);
        Check(Car.Offset < -2 && Abs(Car.Heading+.01*(Car.S-before))<1e-5, "no invisible turn assistance");
    }
    static void StepSteer()
    {
        foreach (bool progressive in new[]{false,true})
        {
            Car.Progressive=progressive;
            foreach (float speed in new[]{10f,18f,25f,33f})
            foreach (float steer in new[]{.12f,.35f,.65f,1f})
            {
                StartAt(speed);
                double prev=0,maxRate=0, peakSlip=0, meanRate=0;
                for(int i=0; i<180; i++) {
                    Tick(steer,.36f);
                    var rate = (Car.Heading-prev)/Dt;
                    peakSlip = Max(peakSlip,Abs(Car.Slip));
                    maxRate = Max(maxRate,rate);
                    if(i>=120) meanRate+=rate/60;
                    prev=Car.Heading;
                }
                Console.WriteLine($"curve={(progressive?'B':'A')} v={speed:F0} x={steer:F2} R={Car.Speed/meanRate:F1} a={Car.Speed*meanRate:F2} yaw={meanRate*180/PI:F1} peak={maxRate*180/PI:F1} slip={peakSlip*180/PI:F2}");
                Check(Car.Heading>0&&peakSlip<.24, "step direction or uncontrolled slide");
            }
        }
    }
    static void Wall()
    {
        foreach(int side in new[]{1,-1})
        {
            StartAt(35);
            double peak=0, clearance=99;
            for(int i=0; i<960; i++) {
                Tick(side,1,0,false,0,0,4.8f);
                peak = Max(peak,Car.Impact);
                clearance=Min(clearance,Clearance(0,Car));
            }
            Console.WriteLine($"rail={side} hits={Car.Hits} peak={peak:F3} clearance={clearance:F6} speed={Car.Speed*3.6:F1} heading={Car.Heading*180/PI:F2}");
            Check(peak>0 && Car.Hits>0 && clearance>-1e-4, "wall clipping");
        }
    }
    static void Run(float risk)
    {
        Car.Reset();
        Car.Progressive=true;
        int tick=0;
        double maxOffset=0, maxSlip=0, entry=0, peak=0, maxWall=0;
        float[] splits = {EchoRoute.FirstSplit, EchoRoute.SecondSplit, EchoRoute.ExitTrap};
        int st = 0;
        string trace = "";
        using var log = new System.IO.StreamWriter($".work/Driving/risk-{risk:F2}.csv");
        log.WriteLine("time,s,offset,angle,speed,steer,gas,brake,slip,impact,hits,k");
        for (; tick<120*140 && Car.S<EchoRoute.Length; tick++)
        {
            EchoPilot.Read(Car,out float x,out float gas,out float brake,risk);
            Car.Bank=EchoRoute.Bank(Car.S);
            float k = EchoRoute.Curvature(Car.S);
            Tick(x,gas,brake,false,k,EchoRoute.Grade(Car.S),EchoRoute.Width);
            if (tick%6==0 || Car.Impact>0) log.WriteLine($"{(tick+1)*Dt:F3},{Car.S:F2},{Car.Offset:F3},{Car.Heading*180/PI:F3},{Car.Speed*3.6:F2},{x:F3},{gas:F3},{brake:F3},{Car.Slip*180/PI:F2},{Car.Impact:F2},{Car.Hits},{k:F5}");
            if(st<splits.Length && Car.S>=splits[st]) {
                if(st==2) entry=Car.Speed*3.6;
                trace+=$"{(tick+1)*Dt:F2}/";
                st++;
            }
            peak=Max(peak,Car.Speed*3.6);
            maxOffset=Max(maxOffset,Abs(Car.Offset));
            maxSlip=Max(maxSlip,Abs(Car.Slip));
            maxWall=Max(maxWall,Car.Impact);
        }
        Console.WriteLine($"risk={risk:F2} final={Car.S:F2}m {trace}{tick*Dt:F2}s peak={peak:F1} exit={entry:F1} maxoffset={maxOffset:F2} slip={maxSlip*180/PI:F2} hits={Car.Hits} impact={maxWall:F2}");
        Check(Car.S>=EchoRoute.Length && tick*Dt>=60 && tick*Dt<=90 && Car.Hits==0 && maxWall==0, "route collision or duration");
    }
    static int Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        Console.WriteLine("Offline C# driving simulation | synthetic axes only | 120 Hz | no Unity player, renderer, device or network");
        System.IO.Directory.CreateDirectory(".work/Driving");
        if(args.Length==2 && args[0]=="--stress") return Stress(int.Parse(args[1]));
        if(args.Length==2 && args[0]=="--trace") {Abuse("random",int.Parse(args[1]));return fails==0?0:1;}
        Straight(); StepSteer(); Wall();
        for(int i=0;i<=4;i++) Run(i*.25f);
        EdgeSuite();
        ReplaySuite();
        Console.WriteLine($"checks={checks} failures={fails}");
        return fails==0?0:1;
    }
}
