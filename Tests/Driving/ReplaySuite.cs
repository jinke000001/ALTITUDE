using System;
using System.Collections.Generic;
using static System.Math;
using Altitude;

static partial class DriveBench
{
    static int Stress(int seeds)
    {
        // Fixed seed streams of steering, throttle and braking inputs. No raycasts, resets or pilot.
        double minGap=100, worstStall=0, maxAngle=0, minProgress=1e9;
        int worstGap=-1, worstAngle=-1, stallSeed=-1, shortest=-1;
        long total=0;
        int hitCount=0;
        for(int i=0;i<seeds;i++)
        {
            Car.Reset();
            Random rng=new Random(i);
            float x=0,gas=1,brake=0;
            int next=0, stall=0;
            for(int t=0;t<120*120 && Car.S<EchoRoute.Length;t++)
            {
                if (t>=next) {
                    x=rng.Next(-1,2);
                    gas=rng.Next(8)==0?0:1;
                    brake=gas==0?1:0;
                    next=t+rng.Next(10,170);
                }
                RoadTick(x,gas,brake,true);
                total++;
                if(!float.IsFinite(Car.S) || !float.IsFinite(Car.Speed)) {
                    Console.WriteLine($"FAIL seed={i} tick={t} nonfinite"); return 1;
                }
                if(Abs(Car.Offset)+2.4>EchoRoute.Width)
                {
                    double gap=Clearance(EchoRoute.Curvature(Car.S),Car);
                    if(gap<minGap) {minGap=gap; worstGap=i;}
                }
                stall=gas>.5 && Car.Speed<.5 ? stall+1:0;
                if(stall*Dt>worstStall) { worstStall=stall*Dt; stallSeed=i; }
                if(Abs(Car.Heading)>maxAngle) { maxAngle=Abs(Car.Heading); worstAngle=i; }
            }
            if(Car.S<minProgress) {minProgress=Car.S; shortest=i;}
            hitCount+=Car.Hits;
        }
        Console.WriteLine($"seeds={seeds} ticks={total} impacts={hitCount} minGap={minGap:F6}m seed={worstGap} stall={worstStall:F3}s seed={stallSeed} maxHeading={maxAngle*180/PI:F2} seed={worstAngle} minProgress={minProgress:F2}m seed={shortest}");
        return seeds>0 && minGap>0 && minProgress>100 && worstStall<3 ? 0 : 1;
    }

    static (float,float,float,float,float,float,float,int,float,float,float) Snapshot(RallyCar c,int sign=1)
        => (c.S,sign*c.Offset,sign*c.Heading,c.Speed,sign*c.AppliedSteer,sign*c.Slip,c.Impact,c.Hits,sign*c.Roll,c.Pitch,sign*c.WheelAngle);

    static void Replay(bool blind)
    {
        Car.Reset();
        Car.Progressive=true;
        var rows=new List<(float x,float gas,float brake)>();
        var copies=new List<(float,float,float,float,float,float,float,int,float,float,float)>();
        for (int t=0;t<(blind?14:120)*120 && Car.S<EchoRoute.Length;t++)
        {
            float x,gas,brake;
            if(blind) EchoPilot.Blind(t*Dt,out x,out gas,out brake);
            else EchoPilot.Read(Car,out x,out gas,out brake);
            RoadTick(x,gas,brake,blind);
            rows.Add((x,gas,brake));
            copies.Add(Snapshot(Car));
        }
        foreach(int sign in new[]{1,-1})
        {
            Car.Reset();
            int first=-1;
            for(int t=0;t<rows.Count;t++)
            {
                var cmd=rows[t]; RoadTick(cmd.x,cmd.gas,cmd.brake,blind,sign);
                if(!copies[t].Equals(Snapshot(Car,sign)) && first<0) first=t;
            }
            Console.WriteLine($"replay={(blind?"blind":"full-route")} mirror={sign} samples={rows.Count} mismatch={(first<0?"none":first)}");
            Check(first<0, "fixed 120 Hz replay mismatch");
        }
    }

    static void EscapeTest()
    {
        foreach(float start in new[]{0f,5f,10f,20f,30f,40f})
        foreach(int side in new[]{1,-1})
        {
            StartAt(start);
            int first=0;
            for(;first<480 && Car.Hits==0;first++) Tick(side,1,0,true,0,0,EchoRoute.Width);
            double incoming=Car.Heading*180/PI;
            int t=0;
            for(;t<720;t++)
            {
                Tick(-side,1,0,true,0,0,EchoRoute.Width);
                if(side==1 && start==40 && (Car.Impact>0||t%6==0))
                    Console.WriteLine($"rebound t={(t+1)*Dt:F3} v={Car.Speed*3.6:F2} angle={Car.Heading*180/PI:F2} clear={Clearance(0,Car):F3} slip={Car.Slip*180/PI:F1} impact={Car.Impact:F2}");
                if(Clearance(0,Car)>.4 && Car.Speed>3) break;
            }
            Console.WriteLine($"escape v0={start} side={side} first={first*Dt:F2}s incoming={incoming:F1} clear={(t+1)*Dt:F2}s");
            Check(Car.Hits==1 && (t+1)*Dt < 2,"wall recovery slow or repeated");
        }
    }

    static void ReplaySuite()
    {
        EscapeTest();
        Replay(true); Replay(false);
        Car.Reset(312);
        Check(Car.S==312 && Car.Speed==0 && Car.Offset==0 && Car.Heading==0 && Car.AppliedSteer==0 && Car.Hits==0 && Car.Impact==0 && Car.Roll==0 && Car.Pitch==0 && Car.Bank==0,"restart state");
        for(int i=0;i<20;i++)
        {
            Tick(i%2==0?1:-1,1,0,true);
            Check(Car.AppliedSteer!=0, "steering changed");
            Car.ClearInput();
            Tick(0,0,0,true);
            Check(Car.AppliedSteer==0 && Car.WheelAngle==0,"stale key after mode swap");
        }
        Car.Reset();
        var before=Snapshot(Car);
        Tick(float.NaN,float.NaN,float.NaN);
        Check(Snapshot(Car).Equals(before), "malformed axis should be neutral");
        Console.WriteLine("reset/20 key ramps and releases/invalid axes checked");
    }
}
