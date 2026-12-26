using System;
using System.IO;
using System.Collections.Generic;
using static System.Math;
using Altitude;

static partial class DriveBench
{
    static double Clearance(float k, RallyCar car)
    {
        double least = EchoRoute.Width;
        for(int a=-1;a<=1;a+=2)
        for(int b=-1;b<=1;b+=2)
        {
            double sin=Sin(car.Heading), cos=Cos(car.Heading);
            double x = car.Offset + sin*a*RallyCar.BodyHalfLength + cos*b*RallyCar.BodyHalfWidth;
            double z = cos*a*RallyCar.BodyHalfLength - sin*b*RallyCar.BodyHalfWidth;
            double pos = Abs(k)<1e-7 ? x : 1.0/k-CopySign(Sqrt(Pow(1.0/k-x,2) + z*z),k);
            least=Min(least,EchoRoute.Width-Abs(pos));
        }
        // Curved inside rails can touch between corners. Probe the straight body edges too.
        if (Abs(k)>1e-6 && Abs(car.Offset)>2.4 && k*car.Offset>0) {
            double sin=Sin(car.Heading), cos=Cos(car.Heading);
            double radius = 1.0/k-car.Offset;
            double a = Max(-RallyCar.BodyHalfLength,Min(RallyCar.BodyHalfLength,radius*sin));
            double b = Max(-RallyCar.BodyHalfWidth, Min(RallyCar.BodyHalfWidth, radius*cos));
            double radial = Sqrt(Pow(radius*sin-a,2)+Pow(radius*cos-b,2));
            least = Min(least, radial - (Abs(1.0/k)-EchoRoute.Width));
        }
        return least;
    }

    static void RoadTick(float x, float gas, float brake, bool digital=false, int mirror=1)
    {
        Car.Bank = mirror*EchoRoute.Bank(Car.S);
        Tick(mirror*x,gas,brake,digital,mirror*EchoRoute.Curvature(Car.S),EchoRoute.Grade(Car.S),EchoRoute.Width);
    }

    static void Abuse(string kind, int seed=0)
    {
        Car.Reset();
        Random rng=new Random(seed);
        int tick = 0;
        double peak=0, maxHeading=0, maxSlip=0, minSpeed=200;
        double minGap=100, minGapPost=100;
        float x=0, gas=1, brake=0;
        int coast=0;
        using var log=new StreamWriter($".work/Driving/abuse-{kind}-{seed}.csv");
        log.WriteLine("t,s,speed,heading,slip,x,gas,brake,impact,hits,offset,k,clearance,roll,pitch");
        for(;tick<120*(kind=="blind"?14:180) && Car.S<EchoRoute.Length && Car.S>=-2;tick++)
        {
            if(kind=="blind") EchoPilot.Blind(tick*Dt,out x,out gas,out brake);
            if(kind=="random" && tick >= coast) {
                x=rng.Next(-1,2);
                gas=rng.Next(8)==0?0:1;
                brake=gas==0?1:0;
                coast=tick+rng.Next(10,170);
            }
            if(kind=="full") {
                EchoPilot.Read(Car,out x,out _,out _,1);
            }
            if(kind=="late" || kind=="early")
            {
                EchoPilot.Read(Car,out x,out gas,out brake,.72f);
                if(Car.S>1236 && Car.S<1305 && kind=="late") {gas=1; brake=0;}
            }
            float k=EchoRoute.Curvature(Car.S);
            RoadTick(x,gas,brake,kind=="blind"||kind=="random");
            if (tick>=120*5) minSpeed=Min(minSpeed,Car.Speed);
            if(kind=="blind" && tick==13*120-1) Check(Car.Speed<.01,"blind stop during braking");
            double gap=Clearance(k,Car);
            minGap=Min(minGap,gap);
            minGapPost=Min(minGapPost,Clearance(EchoRoute.Curvature(Car.S),Car));
            if(tick%12==0 || Car.Impact>0 || gap < -.001 && tick%3==0)
                log.WriteLine($"{(tick+1)*Dt:F3},{Car.S:F2},{Car.Speed*3.6:F2},{Car.Heading*180/PI:F2},{Car.Slip*180/PI:F2},{x:F3},{gas:F3},{brake:F3},{Car.Impact:F2},{Car.Hits},{Car.Offset:F3},{k:F5},{gap:F5},{Car.Roll:F3},{Car.Pitch:F3}");
            peak=Max(peak,Car.Impact);
            maxHeading=Max(maxHeading,Abs(Car.Heading));
            maxSlip=Max(maxSlip,Abs(Car.Slip));
        }
        Console.WriteLine($"mode={kind}-{seed} s={Car.S:F1} t={tick*Dt:F2} hits={Car.Hits} peak={peak:F2} speed(min)={minSpeed*3.6:F2} maxHeading={maxHeading*180/PI:F1} slip={maxSlip*180/PI:F1} minGap={minGap:F5} post={minGapPost:F5}");
        Check(double.IsFinite(maxSlip) && minGap>0 && minGapPost>0,"clearance or finite " + kind + "-" + seed);
        if(kind=="early") Check(Car.S>=EchoRoute.Length && Car.Hits==0,"early braking should complete");
        if(kind=="blind"||kind=="late") Check(Car.Hits>0,kind+" must collide");
        if(kind=="full"||kind=="straight") Check(tick*Dt>72 && Car.S>=EchoRoute.Length, kind+" should not beat clean driver or get stuck");
        if(kind=="random") Check(Car.S>100, "corner wedged");
        if(kind=="blind") Check(Car.Speed>0 && Car.Speed<1 && Car.AppliedSteer==0,"released brake should roll downhill");
    }

    static void KeyRun(bool progressive, int delay, int inertia, float risk=.35f)
    {
        Car.Reset();
        Car.Progressive = progressive;
        int t=0;
        float x=0, gas=0, brake=0;
        int corrections=0;
        double maxOffset=0, maxRoll=0;
        var queue=new Queue<(float,float,float)>();
        using var log=new StreamWriter($".work/Driving/keys-{progressive}-{delay}-{inertia}.csv");
        log.WriteLine("time,s,offset,heading,speed,target,x,gas,brake,applied,impact,hits");
        for (;t<120*130 && Car.S<EchoRoute.Length;t++)
        {
            if(t%delay==0)
            {
                EchoPilot.Read(Car,out float steer,out float throttle,out float slow,risk);
                queue.Enqueue((steer,throttle,slow));
                if(queue.Count>inertia) {
                    var cmd=queue.Dequeue();
                    float neutral = progressive ? .08f : .06f;
                    float prev=x;
                    x = Abs(cmd.Item1)<neutral || Abs(Car.AppliedSteer) > Abs(cmd.Item1)*1.28f && Sign(Car.AppliedSteer)==Sign(cmd.Item1) ? 0 : Sign(cmd.Item1);
                    if (prev*x<0) corrections++;
                    gas = cmd.Item2 >.45f || (cmd.Item2>0&&Car.Speed<8) ? 1:0;
                    brake = cmd.Item3>.19f ? 1:0;
                    log.WriteLine($"{t*Dt:F3},{Car.S:F1},{Car.Offset:F2},{Car.Heading*180/PI:F2},{Car.Speed*3.6:F1},{cmd.Item1:F2},{x},{gas},{brake},{Car.AppliedSteer:F3},{Car.Impact:F2},{Car.Hits}");
                }
            }
            RoadTick(x,gas,brake,true);
            maxOffset=Max(maxOffset,Abs(Car.Offset));
            maxRoll=Max(maxRoll,Abs(Car.Roll));
        }
        Check(Car.S >= EchoRoute.Length && Car.Hits == 0 && maxOffset<3.25, "key sequence escaped or hit");
        Console.WriteLine($"keys curve={(progressive?'B':'A')} interval={1000*Dt*delay:F0}ms lag={1000*Dt*delay*inertia:F0}ms s={Car.S:F1} t={t*Dt:F2}s hits={Car.Hits} maxOffset={maxOffset:F2} corrections={corrections} roll={maxRoll*180/PI:F1}");
    }

    static void Response(bool progressive, bool digital)
    {
        Car.Progressive=progressive;
        int dir=1;
        double peak=0, maxReversal=0, sum=0;
        for(int i=0;i<40;i++)
        {
            StartAt(17+i%15);
            int tick=0;
            float x=dir*(digital?1:.45f);
            for(;tick<120;tick++) {
                Tick(x,.6f,0,digital);
                if(dir*Car.Heading*180/PI>.1) break;
            }
            peak=Max(peak,1000*(1+tick)*Dt);
            sum+=1000*(1+tick)*Dt;
            for(int j=0;j<120;j++) Tick(x,.6f,0,digital);
            tick=0;
            double before;
            do {
                before=Car.Heading;
                Tick(-x,.6f,0,digital);
                tick++;
            } while(dir*(Car.Heading-before)>0&&tick<120);
            maxReversal=Max(maxReversal,1000*tick*Dt);
            dir *= -1;
        }
        Check(peak<100 && maxReversal<(digital?160:80), "synthetic direction response");
        Console.WriteLine($"response curve={(progressive?'B':'A')} type={(digital?"keys":"analog")} meanHeading0.1={sum/40:F2}ms maxHeading0.1={peak:F2}ms maxReversal={maxReversal:F2}ms");
    }

    static void Lab(float end)
    {
        Car.Reset();
        Car.Progressive=true;
        float min=1, max=-1;
        double maxOffset=0;
        for(int i=0;i<6*120;i++)
        {
            float time=i*Dt;
            float x=time>.56f&&time<1.04f ? 1 : time>=1.04f&&time<end ? -1 : 0;
            Tick(x,time<3?1:0,time>=3?1:0,true,EchoRoute.Curvature(Car.S-95),-.034f+.03f*MathF.Cos(Car.S*.043f),EchoRoute.Width);
            min=Math.Min(min,Car.AppliedSteer);
            max=Math.Max(max,Car.AppliedSteer);
            maxOffset=Max(maxOffset,Abs(Car.Offset));
            if((i+1)%60==0)Console.WriteLine($"lab end={end:F3} t={(i+1)*Dt:F2}s s={Car.S:F2} x={Car.Offset:F2} heading={Car.Heading*180/PI:F2} steer={Car.AppliedSteer:F2} v={Car.Speed*3.6:F2} hits={Car.Hits}");
        }
        Check(min<-.9 && max>.9 && Car.Speed<.01 && maxOffset>0 && Car.Hits==0,"Phase 0 proving ground script");
    }

    static void EdgeSuite()
    {
        Lab(1.69f);
        Abuse("blind"); Abuse("straight"); Abuse("full"); Abuse("early"); Abuse("late");
        for(int i=0;i<5;i++) Abuse("random",i);
        foreach(bool p in new[]{false,true})
        {
            Response(p,false); Response(p,true);
            foreach(int n in new[]{6,12,18,24}) KeyRun(p,n,0);
            KeyRun(p,12,1);
        }
    }
}
