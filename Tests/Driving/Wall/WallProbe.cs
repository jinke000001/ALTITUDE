#if WALL_BENCH
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Altitude;
using static System.Math;

// Test-only partial class. The unedited keyboard policy is reused from Keys/KeyBench.cs.
static partial class KeyBench
{
    const float Marker=1240, RightMarker=1340; // after C8 ends at 1236 m
    sealed class Trial
    {
        public int Step,Lag,Seed;
        public double Look,Band,Bias;
        public Style Style;
        public string Group;
    }
    // A sign is a roadside cue, not an extra control input to the car.
    // A driver can respond late, miss it or choose a different speed.
    sealed class Sign
    {
        public string Name;
        public int Limit,Delay,Exit,Second,Aim;
        public bool Open,Hold;
        public Sign(string name,int target=0,int delay=0,int exit=1425,int second=0,bool gap=false,bool hold=false,int aim=0)
        {Name=name; Aim=aim; Limit=target; Delay=delay; Exit=exit; Second=second>0?second:target; Open=gap; Hold=hold;}
    }
    static IEnumerable<Trial> Cases(string group)
    {
        if(group=="tape"){
            yield return new Trial{Step=16,Lag=12,Look=.62,Band=.65,Style=Style.Brake,Group=group};
            yield break;
        }
        foreach(var style in new[]{Style.Brake,Style.Quick}){
            if(group=="fixed"||group=="preview"||group=="smooth"||group=="target"){
                foreach(int lag in new[]{0,12})
                foreach(int period in new[]{12,14,16,18,20})
                foreach(double look in new[]{.48,.62,.76})
                foreach(double band in new[]{.3,.65,1.0})
                    yield return new Trial{Step=period,Lag=lag,Look=look,Band=band,Style=style,Group="fixed"};
            }
            if(group=="jitter"||group=="blind"||group=="aim"||group=="pace"||group=="matched"||group=="confirm"||group=="verify"){
                int count=group=="jitter"?96:192;
                int start=group=="jitter"?93000:(group=="verify"||group=="confirm")?97000:95000;
                for(int i=1;i<=count;i++){
                    var rng=new Random(start+i);
                    yield return new Trial {Seed=start+i,Look=.46+rng.NextDouble()*.4,Band=.25+rng.NextDouble()*.75,
                        Bias=(rng.NextDouble()-.5)*.5,Lag=rng.Next(4,11)*2,Style=style,Group=group};
                }
            }
        }
    }
    static IEnumerable<Sign> Choices(string mode)
    {
        if(mode=="tape"){
            yield return new Sign("Normal");
            yield return new Sign("SteadyBridge18",60,12,1432,aim:18);
            yield return new Sign("LiftBridge18",aim:18);
            yield return new Sign("FloorBridge18",aim:18);
            yield break;
        }
        yield return new Sign("Normal");
        yield return new Sign("Lift");
        yield return new Sign("Floor");
        if(mode=="fixed"||mode=="jitter"||mode=="blind"){
            yield return new Sign("Steady60",60,12,1435);
            yield return new Sign("Steady60Now",60,0,1435);
            yield return new Sign("Steady60Late",60,24,1435);
            yield return new Sign("Range60",60,12,1435);
            yield return new Sign("Range65",65,12,1435);
            yield return new Sign("Steady65",65,12,1435);
            yield return new Sign("Steady60Early",60,12,1415);
        }
        if(mode=="aim"){
            yield return new Sign("Steady60",60,12,1435);
            foreach(int metres in new[]{10,12,14,16,18,20,24}){
                yield return new Sign("SteadyAim"+metres,60,12,1435,aim:metres);
            }
        }
        if(mode=="pace"){
            foreach(int aim in new[]{14,16,18}){
                foreach(int exit in new[]{1425,1435}){
                    yield return new Sign($"SteadyBridge{aim}E{exit}",60,12,exit,aim:aim);
                    yield return new Sign($"RangeBridge{aim}E{exit}",65,12,exit,aim:aim);
                }
            }
        }
        if(mode=="matched"||mode=="verify"){
            yield return new Sign("Steady60",60,12,1435);
            foreach(int aim in new[]{16,18}){
                yield return new Sign("LiftBridge"+aim,aim:aim);
                yield return new Sign("FloorBridge"+aim,aim:aim);
                yield return new Sign("SteadyBridge"+aim,60,12,1432,aim:aim);
                yield return new Sign("SteadyBridge"+aim+"Now",60,0,1432,aim:aim);
                yield return new Sign("SteadyBridge"+aim+"Late",60,24,1432,aim:aim);
                yield return new Sign("RangeBridge"+aim,65,12,1432,aim:aim);
            }
        }
        if(mode=="confirm"){
            yield return new Sign("Steady60",60,12,1432);
            yield return new Sign("Steady60Early",60,12,1415);
            foreach(int aim in new[]{16,17,18}){
                yield return new Sign("LiftBridge"+aim,aim:aim);
                yield return new Sign("FloorBridge"+aim,aim:aim);
                yield return new Sign("SteadyBridge"+aim,60,12,1432,aim:aim);
                yield return new Sign("SteadyBridge"+aim+"Early",60,12,1415,aim:aim);
            }
        }
        if(mode=="target"){
            foreach(int target in new[]{60,65,70}){
                foreach(int late in new[]{0,12,24}){
                    yield return new Sign($"Range{target}D{late}",target,late,1435);
                    yield return new Sign($"Wide{target}D{late}",target,late,1435);
                }
            }
        }
        if(mode=="smooth"){
            foreach(int target in new[]{55,60,65,70}){
                foreach(int late in new[]{0,12,24})
                    yield return new Sign($"Steady{target}D{late}",target,late);
                foreach(int release in new[]{1415,1435})
                    yield return new Sign($"Steady{target}E{release}",target,12,release);
                yield return new Sign($"Steady{target}Split",target,12,second:target-5);
            }
        }
        if(mode=="preview") {
            foreach(int target in new[]{55,60,65,70}){
                yield return new Sign("Pair"+target,target);
                yield return new Sign("Open"+target,target,gap:true);
                yield return new Sign("Roll"+target,target,hold:true);
                yield return new Sign("Wait"+target,target,12);
            }
        }
    }
    static Keys Response(Sign plan,Sight view,Trial trial,Keys normal,Keys old)
    {
        double s=view.Metres;
        int x=normal.X;
        if(s<Marker||plan.Name=="Normal")return normal;
        if(plan.Name.StartsWith("Floor"))return new Keys(x,1,0);
        if(plan.Name.StartsWith("Lift"))return new Keys(x,Decide(view,Style.Lift,trial.Look,trial.Band,trial.Bias).W,0);
        if(s>=plan.Exit)return new Keys(x,1,0);
        if(s<Marker+plan.Delay)return new Keys(x,Decide(view,Style.Lift,trial.Look,trial.Band,trial.Bias).W,0);
        if(plan.Open&&s>=1320&&s<RightMarker+plan.Delay)return new Keys(x,1,0);
        int target=s<RightMarker+plan.Delay?plan.Limit:plan.Second;
        double speed=view.Speed*3.6;
        if(plan.Name.StartsWith("Range")||plan.Name.StartsWith("Wide")){
            int spread=plan.Name.StartsWith("Range")?10:15;
            int brake=speed>target+(old.S==1?0:5)?1:0;
            int gas=brake==0&&speed<target-(old.W==1?0:spread)?1:0;
            return new Keys(x,gas,brake);
        }
        if(plan.Name.StartsWith("Steady")){
            // Read a single sign. Brake down to the number if too fast, lift
            // until speed drops by five, then squeeze back up to the number.
            int brake=speed>target+(old.S==1?0:7)?1:0;
            int gas=brake==0&&speed<target-(old.W==1?0:5)?1:0;
            return new Keys(x,gas,brake);
        }
        if(plan.Hold) {
            // One brake application down to the posted speed, then coast
            // and only add gas if more than 10 km/h below the sign.
            return new Keys(x,speed<target-10?1:0,speed>target?1:0);
        }
        return new Keys(x,speed<target-3?1:0,speed>target+3?1:0);
    }
    static string Run(Trial t,Sign plan,TextWriter csv,TextWriter tape=null,int run=0)
    {
        var c=new RallyCar();
        c.Reset();
        var seen=new Sight[t.Lag+1];
        var random=new Random(t.Seed);
        int next=0,last=0,minHold=int.MaxValue,at=0,c9=0,c10=0,exit=0,hits=0,left=0,right=0,bridge=0;
        int changes=0,brakeDown=0,gasDown=0,brakeTicks=0,coastTicks=0;
        float entrySpeed=0,v9=0,v10=0,vexit=0,vapexL=0,vapexR=0,peak=0,brakeAt=-1;
        string prefix=null;
        Keys keys=default;
        int tick=0;
        while(tick<MaxTicks&&c.S<EchoRoute.Length){
            seen[tick%seen.Length]=new Sight(c);
            if(tick==next){
                var view=seen[Max(0,tick-t.Lag)%seen.Length];
                double look=t.Look;
                // For an optional visual target trial, test where a driver might
                // choose to look. Same keys, timing and actual car input curve.
                if(plan.Aim>0&&view.Metres>=Marker&&view.Metres<(plan.Name.Contains("Bridge")?EchoRoute.ExitTrap:plan.Exit))
                    look=plan.Aim/Max(.01,view.Speed);
                var normal=Decide(view,t.Style,look,t.Band,t.Bias);
                var action=Response(plan,view,t,normal,keys);
                next=tick+(t.Step==0?random.Next(6,11)*2:t.Step);
                if(action.X!=keys.X||action.W!=keys.W||action.S!=keys.S){
                    if(tick>0)minHold=Min(minHold,tick-last);
                    last=tick;
                    if(c.S>=Marker&&c.S<EchoRoute.ExitTrap){
                        changes++;
                        if(action.W>keys.W)gasDown++;
                        if(action.S>keys.S){brakeDown++;if(brakeAt<0)brakeAt=c.S;}
                    }
                }
                keys=action;
            }
            float before=c.S;
            if(before>=Marker&&before<EchoRoute.ExitTrap){
                brakeTicks+=keys.S;
                coastTicks+=1-keys.W-keys.S;
            }
            c.Bank=EchoRoute.Bank(before);
            c.Step(Dt,keys.X,keys.W,keys.S,true,EchoRoute.Curvature(before),EchoRoute.Grade(before),EchoRoute.Width);
            if(tape!=null)tape.WriteLine($"{run},{tick},keys,{keys.X},{keys.W},{keys.S},0,{c.AppliedSteer:R},{c.S:R},{c.Offset:R},{c.Speed:R},{c.Impact:R},1,0,0");
            if(before<Marker&&c.S>=Marker&&prefix==null){
                at=tick+1; hits=c.Hits; entrySpeed=c.Speed*3.6f;
                prefix=$"{at} {c.S:R} {c.Offset:R} {c.Speed:R} {c.Heading:R} {c.Slip:R} {c.WheelAngle:R} {hits} {next} {keys.X} {keys.W} {keys.S}";
            }
            if(before<1252&&c.S>=1252){c9=tick+1;v9=c.Speed*3.6f;}
            if(before<1310&&c.S>=1310)vapexL=c.Speed*3.6f;
            if(before<1363&&c.S>=1363){c10=tick+1;v10=c.Speed*3.6f;}
            if(before<1388&&c.S>=1388)vapexR=c.Speed*3.6f;
            if(before<EchoRoute.ExitTrap&&c.S>=EchoRoute.ExitTrap){exit=tick+1;vexit=c.Speed*3.6f;}
            if(before>=Marker&&c.Impact>.04f){
                if(c.S<1363)left++;else if(c.S<EchoRoute.ExitTrap)right++;else bridge++;
                peak=Max(peak,c.Impact);
            }
            if(!float.IsFinite(c.S+c.Speed+c.Offset+c.Heading))throw new Exception("nonfinite");
            tick++;
        }
        if(minHold<12||prefix==null||hits+left+right+bridge!=c.Hits)throw new Exception("invariant");
        int finish=c.S>=EchoRoute.Length?1:0;
        csv.WriteLine($"{t.Group},{t.Style},{t.Step},{t.Lag},{t.Look:F2},{t.Band:F2},{t.Seed},{t.Bias:F3},{plan.Name},{finish},{tick},{at},{c9},{c10},{exit},{hits},{left},{right},{bridge},{peak:F4},{entrySpeed:F2},{v9:F2},{vapexL:F2},{v10:F2},{vapexR:F2},{vexit:F2},{changes},{gasDown},{brakeDown},{brakeTicks},{coastTicks},{brakeAt:F2},{minHold}");
        return prefix;
    }
    static int Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        string mode=args[0];
        var plans=Choices(mode).ToArray();
        int rows=0,pairs=0;
        using var csv=new StreamWriter("laps.csv");
        csv.WriteLine("group,style,step,lag,look,band,seed,bias,plan,finish,ticks,at,c9,c10,exit,early,left,right,bridge,peak,entry_kmh,c9_kmh,apexL_kmh,c10_kmh,apexR_kmh,exit_kmh,changes,gas_down,brake_down,brake_ticks,coast_ticks,brake_from,min_hold");
        using var tape=mode=="tape"?new StreamWriter("axes.csv"):null;
        tape?.WriteLine("run,tick,source,steer,throttle,brake,pitch,applied,s_m,offset_m,speed_mps,impact,digital,resets,clear");
        foreach(var trial in Cases(mode)){
            string prefix=null;
            foreach(var choice in plans){
                string state=Run(trial,choice,csv,tape,rows+1);
                if(prefix!=null&&prefix!=state)throw new Exception("different entry state");
                prefix=state;rows++;
            }
            pairs++;
        }
        if(rows==0)throw new Exception("empty");
        Console.WriteLine($"PASS {rows} runs, {pairs} identical entries at {Marker}m, all digital, no reset or steering assistance, decision interval 12..20 ticks");
        return 0;
    }
}
#endif
