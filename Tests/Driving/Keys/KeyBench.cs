#if KEY_BENCH
using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using Altitude;
using static System.Math;

// Offline-only control probe. Does not reference EchoPilot or write any game state.
static class KeyBench
{
    const float Dt=1f/120f;
    const int MaxTicks=120*150;
    enum Style { Floor, Lift, Brake, Quick, Late, Rush }
    readonly struct Sight
    {
        public readonly float Metres, Offset, Speed, Heading;
        public Sight(RallyCar c) { Metres=c.S; Offset=c.Offset; Speed=c.Speed; Heading=c.Heading; }
    }
    readonly struct Keys
    {
        public readonly int X, W, S;
        public Keys(int x, int w, int s) {
            if(Abs(x)>1 || (w|s)<0 || w+s>1) throw new Exception("illegal digital input");
            X=x; W=w; S=s;
        }
    }

    // Observe just three things a person sees: the road ahead, the centreline in
    // relation to the nose, and dashboard speed. No steering angle, slip, bank,
    // future vehicle position, tyre model or prewritten course-specific commands.
    static Keys Decide(Sight view, Style style, double preview, double band, double bias)
    {
        double look=Max(7.5,view.Speed*preview);
        double x=-view.Offset, angle=-view.Heading;
        for(int i=0;i<8;i++){
            double change=EchoRoute.Curvature(view.Metres+(float)(look*(i+.5)/8))*look/8;
            x+=Sin(angle+.5*change)*look/8;
            angle+=change;
        }
        int turn=Abs(x+bias)>band?Sign(x+bias):0;
        if(style==Style.Floor) return new Keys(turn,1,0);
        // Paired comparison with Brake. Same inputs up to 1200 m, then stay
        // off the brakes for the final S and use the same 80 km/h lift rule.
        if(style==Style.Late && view.Metres>=1200) style=Style.Lift;
        if(style==Style.Rush) style=view.Metres>=1200?Style.Lift:Style.Quick;

        // Estimate the sharpness of each visible bend from the direction change
        // between two patches of road 16 metres apart. Sample no further than 48 m.
        double limit=32;
        bool curve=false;
        for(int i=0;i<=32;i+=8) {
            double turn16=0;
            for(int j=2;j<16;j+=4) turn16+=EchoRoute.Curvature(view.Metres+i+j)*4;
            double a=Abs(turn16);
            if(a<.145) continue;
            if(i<=16) curve=true;
            double cap=a>.45?13.6:a>.335?15.6:a>.23?19:23;
            limit=Min(limit, cap + .22*i);
        }
        if(style==Style.Lift) return new Keys(turn,curve&&view.Speed>=22.2?0:1,0);
        if(style==Style.Quick) limit*=1.105;
        return new Keys(turn,view.Speed<limit-.5?1:0,view.Speed>limit+1.15?1:0);
    }

    sealed class Lap
    {
        public int Step, Lag, Seed, Hits, Left, Right, Bridge, Earlier, Changes, Swaps, Brakes, Gas, Coast, LastLeft,LastRight,Entry,LostTicks;
        public int MinHold=int.MaxValue;
        public double Look, Band, Bias, Time, Peak, Error, Exit, V9, V10, MaxAngle, MaxBridge, BridgeRms, BrakeStart=-1;
        public bool Finish;
        public string At1200;
        public Style Mode;
        public string Csv() => FormattableString.Invariant(
            $"{Mode},{Step},{Lag},{Look:F2},{Band:F2},{Seed},{Bias:F3},{(Finish?1:0)},{Time:F5},{Hits},{Earlier},{Left},{Right},{Bridge},{Peak:F3},{MaxAngle:F2},{Error:F3},{MaxBridge:F3},{BridgeRms:F3},{V9:F1},{V10:F1},{Exit:F1},{(Entry-LastLeft)*Dt:F3},{(LastRight-LastLeft)*Dt:F3},{(Entry-LastRight)*Dt:F3},{Changes},{Swaps},{MinHold},{Gas*Dt:F2},{Coast*Dt:F2},{Brakes*Dt:F2},{LostTicks*Dt:F3},{BrakeStart:F1}");
    }

    static Lap Drive(Style mode,int step,int lag,double look,double band,int seed=0,double bias=0,TextWriter tape=null,TextWriter events=null,int run=1)
    {
        var car=new RallyCar();
        car.Reset();
        if(!car.Progressive) throw new Exception("default steering curve changed");
        var lap=new Lap{Mode=mode,Step=step,Lag=lag,Look=look,Band=band,Seed=seed,Bias=bias};
        var observations=new Sight[lag+1];
        var rng=new Random(seed);
        int tick=0, due=0, last=0, lastTurn=0, bridgeSamples=0;
        Keys keys=default;
        var c9=EchoRoute.Corners[8];var c10=EchoRoute.Corners[9];
        for(;tick<MaxTicks && car.S<EchoRoute.Length;tick++) {
            observations[tick%observations.Length]=new Sight(car);
            bool changed=false;
            if(tick==due) {
                var view=observations[Max(0,tick-lag)%observations.Length];
                var next=Decide(view,mode,look,band,bias);
                due=tick+(step==0?rng.Next(6,11)*2:step);
                if(keys.X!=next.X || keys.W!=next.W || keys.S!=next.S) {
                    changed=true;
                    if(tick>0) {
                        lap.Changes++;
                        lap.MinHold=Min(lap.MinHold,tick-last);
                        if(tick-last<12) throw new Exception("faster than 100 ms");
                        if(next.X*lastTurn<0) lap.Swaps++;
                    }
                    if(next.X!=0) lastTurn=next.X;
                    last=tick;
                }
                keys=next;
            }
            if(keys.S>0) lap.Brakes++; else if(keys.W>0) lap.Gas++; else lap.Coast++;
            float before=car.S;
            if(keys.S>0 && before>1200 && lap.BrakeStart<0)lap.BrakeStart=before;
            car.Bank=EchoRoute.Bank(before);
            car.Step(Dt,keys.X,keys.W,keys.S,true,EchoRoute.Curvature(before),EchoRoute.Grade(before),EchoRoute.Width);
            if(!float.IsFinite(car.S+car.Speed+car.AppliedSteer)) throw new Exception("nonfinite");
            if(before<1200 && car.S>=1200 && lap.At1200==null)lap.At1200=$"{tick} {car.S:R} {car.Speed:R} {car.Heading:R} {car.Offset:R} {car.Slip:R} {car.WheelAngle:R} {car.Hits}";
            if(before<c9.Start&&car.S>=c9.Start){lap.LastLeft=tick+1;lap.V9=car.Speed*3.6;}
            if(before<c10.Start&&car.S>=c10.Start){lap.LastRight=tick+1;lap.V10=car.Speed*3.6;}
            if(before<EchoRoute.ExitTrap&&car.S>=EchoRoute.ExitTrap){lap.Entry=tick+1;lap.Exit=car.Speed*3.6;}
            if(car.Impact>.04f) {
                lap.Hits++;
                if(car.S<c9.Start) lap.Earlier++;
                else if(car.S<c10.Start) lap.Left++;
                else if(car.S<EchoRoute.ExitTrap) lap.Right++;
                else lap.Bridge++;
            }
            if(car.S>=EchoRoute.ExitTrap){
                lap.MaxBridge=Max(lap.MaxBridge,Abs(car.Offset));
                lap.BridgeRms+=car.Offset*car.Offset;
                bridgeSamples++;
            }
            if(tick>600&&car.Speed<3)lap.LostTicks++;
            lap.MaxAngle=Max(lap.MaxAngle,Abs(car.Heading)*180/PI);
            lap.Error+=car.Offset*car.Offset;
            lap.Peak=Max(lap.Peak,car.Impact);
            if(tape!=null) tape.WriteLine($"{run},{tick},keys,{keys.X},{keys.W},{keys.S},0,{car.AppliedSteer:R},{car.S:R},{car.Offset:R},{car.Speed:R},{car.Impact:R},1,0,0");
            if(events!=null&&(changed||tick%6==0||car.Impact>.04f)) events.WriteLine($"{run},{tick},{car.S:F3},{car.Speed*3.6:F1},{car.Heading*180/PI:F3},{car.Offset:F3},{keys.X},{keys.W},{keys.S},{car.AppliedSteer:F3},{car.WheelAngle*180/PI:F3},{car.Impact:F3},{car.Hits}");
        }
        if(lap.Hits!=car.Hits||lap.Brakes+lap.Gas+lap.Coast!=tick||lap.Hits!=lap.Earlier+lap.Left+lap.Right+lap.Bridge)throw new Exception("counter mismatch");
        lap.Time=tick*Dt;
        lap.Finish=car.S>=EchoRoute.Length;
        lap.Error=Sqrt(lap.Error/Max(1,tick));
        lap.BridgeRms=Sqrt(lap.BridgeRms/Max(1,bridgeSamples));
        return lap;
    }

    static double P(IEnumerable<double> seq,double f=.5) {
        var s=seq.OrderBy(x=>x).ToArray();
        if(s.Length==0)return double.NaN;
        double idx=f*(s.Length-1);
        int lo=(int)idx,hi=(int)Ceiling(idx);
        return s[lo]+(s[hi]-s[lo])*(idx-lo);
    }

    static void Summary(IEnumerable<Lap> laps,string tag)
    {
        var rows=laps.ToArray();
        if(rows.Length==0)return;
        var done=rows.Where(p=>p.Finish);
        Console.WriteLine($"{tag,-15} n={rows.Length} finish={done.Count()} within90={done.Count(p=>p.Time<=90)} clear={done.Count(p=>p.Hits==0)} time50={P(done.Select(p=>p.Time)):F2} hits={rows.Sum(p=>p.Hits)} h50={P(rows.Select(p=>(double)p.Hits)):F1} h90={P(rows.Select(p=>(double)p.Hits),.9):F1} lastPairAffected={rows.Count(p=>p.Left+p.Right>0)} lastHits={rows.Sum(p=>p.Left)}/{rows.Sum(p=>p.Right)} bridgeHits={rows.Sum(p=>p.Bridge)} exit50={P(done.Select(p=>p.Exit)):F1} rms={P(done.Select(p=>p.Error)):F3} bridgeRms={P(done.Select(p=>p.BridgeRms)):F3} swaps50={P(done.Select(p=>(double)p.Swaps)):F1} minHold={rows.Min(p=>p.MinHold)}");
    }

    static void Pairs(List<Lap> all,Style prior,Style coast)
    {
        var a=all.Where(row=>row.Mode==prior).ToArray();
        var b=all.Where(row=>row.Mode==coast).ToArray();
        var d=new List<double>();
        int extra=0,faster=0;
        if(a.Length!=b.Length)throw new Exception("unpaired");
        for(int i=0;i<a.Length;i++) {
            if(a[i].At1200!=b[i].At1200)throw new Exception("different states at 1200 m");
            if(!a[i].Finish||!b[i].Finish)continue;
            d.Add(b[i].Time-a[i].Time);
            extra+=b[i].Hits-a[i].Hits;
            if(b[i].Time<a[i].Time)faster++;
        }
        Console.WriteLine($"paired {coast}-{prior} n={d.Count} matched1200=Y extraHits={extra} deltaMedianS={P(d):F3} coastFaster={faster}");
    }

    static void Taps()
    {
        foreach(int speed in new[]{18,25,33})
        foreach(int length in new[]{12,16,20})
        {
            var car=new RallyCar();
            car.Reset();
            for(int i=0;car.Speed<speed && i<2400;i++) car.Step(Dt,0,1,0,true,0,0,500);
            double half=0,peak=0;int release=-1;
            for(int t=0;t<120;t++){
                car.Step(Dt,t<length?1:0,0,0,true,0,0,500);
                if(t==59)half=car.Heading*180/PI;
                if(release<0&&t>=length&&car.AppliedSteer==0)release=t+1-length;
                peak=Max(peak,car.AppliedSteer);
            }
            if(release<0||car.Heading<=0||car.AppliedSteer!=0)throw new Exception("tap response");
            Console.WriteLine($"tap v={speed} ticks={length} peak={peak:F3} release_ms={1000*Dt*release:F1} heading_500ms={half:F3} offset_1s={car.Offset:F3}");
        }
    }

    static int Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        var dir=args[0];
        Directory.CreateDirectory(dir);
        var all=new List<Lap>();
        Taps();
        Console.WriteLine("Offline C# synthetic digital keyboard | 120 Hz | no Unity, display, phone or human trial | lag=observations, step=minimum key hold, in ticks");
        Console.WriteLine("Style Floor=gas held, Lift=release over 80km/h in bends, Brake=brake using visible bend bands; Quick=Brake at 110.5% targets, Late=Brake then Lift from 1200m, Rush=Quick then Lift from 1200m. Identical aiming rule");
        Console.WriteLine("C9: 1252..1363, C10: 1363..1479 (exit speed trap), bridge: 1479..1790. A run times out at 150 s. Hits use impact>0.04, just as in AltitudeGame.");
        using var log=new StreamWriter(Path.Combine(dir,"laps.csv"));
        log.WriteLine("style,step,lag,look,band,seed,bias,finish,time,hits,earlier,left,right,bridge,peak,angle,rms,bridge_max,bridge_rms,entry9_kmh,entry10_kmh,exit_kmh,last_s,left_s,right_s,changes,swaps,min_hold,gas_s,coast_s,brake_s,slow_s,brake_from");
        foreach(Style mode in Enum.GetValues(typeof(Style))) {
            var group=new List<Lap>();
            if(args.Length>1&&args[1]=="jitter"){
                for(int i=1;i<=96;i++){
                    var rng=new Random(93000+i);
                    double look=.46+rng.NextDouble()*.4,band=.25+rng.NextDouble()*.75,bias=(rng.NextDouble()-.5)*.5;
                    group.Add(Drive(mode,0,rng.Next(4,11)*2,look,band,93000+i,bias));
                }
            } else {
                foreach(int lag in new[]{0,12})
                foreach(int period in new[]{12,14,16,18,20})
                foreach(double look in new[]{.48,.62,.76})
                foreach(double band in new[]{.3,.65,1.0})
                    group.Add(Drive(mode,period,lag,look,band));
            }
            foreach(var row in group) log.WriteLine(row.Csv());
            Summary(group,mode.ToString());
            foreach(var lag in group.GroupBy(p=>p.Lag))Summary(lag,$"  lag{lag.Key}");
            foreach(var step in group.GroupBy(p=>p.Step))Summary(step,$"  step{step.Key}");
            all.AddRange(group);
        }
        Pairs(all,Style.Brake,Style.Late);
        Pairs(all,Style.Quick,Style.Rush);
        if(args.Length==1){
            using var tape=new StreamWriter(Path.Combine(dir,"axes.csv"));
            using var trace=new StreamWriter(Path.Combine(dir,"events.csv"));
            tape.WriteLine("run,tick,source,steer,throttle,brake,pitch,applied,s_m,offset_m,speed_mps,impact,digital,resets,clear");
            trace.WriteLine("run,tick,s_m,speed_kmh,heading_deg,offset_m,turn,gas,brake,applied,wheel_deg,impact,hits");
            foreach(Style mode in Enum.GetValues(typeof(Style))) {
                var run=1+(int)mode;
                var row=Drive(mode,16,12,.62,.65,0,0,tape,trace,run);
                if(!all.Any(p=>p.Csv()==row.Csv()))throw new Exception("repeat mismatch");
                Console.WriteLine($"tape={run} {row.Csv()}");
            }
        }
        return 0;
    }
}
#endif
