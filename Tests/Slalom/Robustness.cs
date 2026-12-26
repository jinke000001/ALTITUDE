using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using Altitude;
using static System.Math;

// Simulated route only. The controller below sees the next gate and observations
// from earlier frames. Added delays are scenario parameters, never measurements.
static partial class Robustness {
    static readonly float[] Posts = {87,152,217,288,369,449,525,596,675,742,816,884,952,1029,1100};
    static readonly float[] Lane = {7,-5.5f,6,-7,7,-6.5f,5,-7,6,-6,7,-6.5f,4,-6,5};
    const int Hz=120;
    const float End=1150;
    static int runs,checks,failed;
    static string folder;
    static StreamWriter table;
    enum Rider { Glide, StraightTuck, Novice, Touch, Skilled, Keyboard, RaceKeys }
    enum Scheme { Raw, Pulse, Smooth, Soft, Progressive }
    enum Hill { Smooth, Coarse, Linear, Steep, Shallow, Kick }
    struct Control { public float Turn,Pitch,Tuck,Stop; }
    struct Observation { public float S,X,V,Course; public int Gate; }
    class Result {
        public int Inner,Broad,Hits,Turns,Air,AirTicks,Frames;
        public float MaxX,MaxError,Peak,TurnTotal,MaxLift,Landing;
        public float Time => (float)Frames/Hz;
    }

    static void Check(bool ok,string s){
        checks++;
        if(!ok)failed++;
        Console.WriteLine((ok?"PASS ":"FAIL ")+s);
    }

    static float Continuous(float d)=>(float)(.346+.063*Sin(d*.023)+.031*Cos(d*.047));
    static float Grade(Hill h,float d) {
        switch(h) {
            case Hill.Steep:return .46f;
            case Hill.Shallow:return .25f;
            case Hill.Coarse:return Continuous(10*(float)Floor(d/10));
            case Hill.Linear:{
                float start=(float)Floor(d/10)*10;
                return Continuous(start)+(Continuous(start+10)-Continuous(start))*(d-start)/10;
            }
            default:return Continuous(d);
        }
    }

    static float Axis(float degree,float dead,float full,float gain) =>
        Sign(degree)*Clamp((Abs(degree)-dead)*gain/(full-dead),0f,1f);

    static Result Trial(Rider style,Scheme scheme,Hill hill,int lagTicks,float gain,int seed,bool record=false){
        var p=new SkiRun();
        var r=new Result();
        var rng=new Random(18742+seed);
        var history=new Observation[64];
        var queue=new Control[32];
        bool pro=style==Rider.Skilled||style==Rider.RaceKeys,keys=style==Rider.Keyboard||style==Rider.RaceKeys;
        int period=pro ? 11 : keys?18:23;
        int reaction=pro ? 11 : 19;
        int gate=0,decision=0,lastSide=0,release=0;
#if SLOPE_CANDIDATES
        int keyTicks=0,keySide=0;
#endif
        float keyAxis=0,bias=(float)(2*rng.NextDouble()-1)*(pro?.35f:1.1f);
        var cmd=new Control();
        float noise()=>2*(float)rng.NextDouble()-1;
        using var path=record?new StreamWriter(Path.Combine(folder,$"{style}-{scheme}-{hill}-{lagTicks}.csv")):null;
        path?.WriteLine("tick,s,x,speed,course,turn,pitch,push,brake,gate,air,landing");
        for(int t=0;t<Hz*130 && p.S<End;t++) {
            history[t%64]=new Observation{S=p.S,X=p.Offset,V=p.Speed,Course=p.Heading+p.Slip,Gate=gate};
            var seen=history[Max(0,t-reaction)%64];
            if(t>=decision){
                int duration=period+rng.Next(-3,4);
                decision=t+duration;
                int next=seen.Gate;
                float aim=next<Lane.Length?Lane[next]:0;
#if SLOPE_CANDIDATES
                aim*=AimFactor;
#endif
                float ds=(next<Posts.Length?Posts[next]:End)-seen.S;
                float lateral=seen.V*(float)Sin(seen.Course);
                float lead=pro?.55f:.46f;
                float miss=aim-seen.X-lateral*lead;
                float demand=Clamp((float)Atan2(miss,Max(pro?8:12,ds))*(pro?1.78f:1.55f),-.86f,.86f);
                if(style==Rider.Glide)cmd=default;
                else if(style==Rider.StraightTuck)cmd.Tuck=1;
                else if(keys) {
                    // Discrete directions, with either a full hold or a finger tap.
                    cmd.Turn=Abs(demand)>.135f?Sign(demand):0;
                    release=t+(scheme==Scheme.Pulse?Clamp((int)Round(Abs(demand)*duration),8,duration):duration);
                    cmd.Stop=!pro&&seen.V>21?1:0;
                    cmd.Tuck=pro&&Abs(demand)<.38?1:0;
                } else {
                    float quant=pro?1:4;
                    float deg=(float)Round(demand*42/quant)*quant+noise()*(pro?.8f:2.2f)+bias;
                    if(style==Rider.Touch) {
                        float px=(float)Round(demand*65/5)*5+noise()*3+bias;
                        cmd.Turn=Axis(px,3,65,gain);
                        cmd.Pitch=Axis(noise()*5,3,65,gain);
                    } else {
                        cmd.Turn=Axis(deg,.85f,42,gain);
                        cmd.Pitch=Axis(noise()*(pro?1.1f:2.6f),1.1f,22,gain);
                    }
                    cmd.Tuck=pro&&Abs(demand)<.38?1:0;
                    cmd.Stop=!pro&&seen.V>21?1:0;
                }
            }
            if(keys && t>=release)cmd.Turn=0;
            // Round onto a 60 Hz source clock. Skip zero/negative history instead
            // of substituting future motion before the simulated link can deliver.
            if((t&1)==0)queue[(t/2)%32]=cmd;
            var frame=t>=lagTicks?queue[((t-lagTicks)/2)%32]:default;
            if(keys && (scheme==Scheme.Smooth||scheme==Scheme.Soft)){
                float target=frame.Turn*(scheme==Scheme.Soft?.58f:.78f);
                float step=(target*keyAxis<=0?7:3.8f)/Hz;
                keyAxis+=Clamp(target-keyAxis,-step,step);
                frame.Turn=keyAxis;
            }
#if SLOPE_CANDIDATES
            if(keys && scheme==Scheme.Progressive) {
                int sideNow=Sign(frame.Turn);
                if(sideNow!=keySide||sideNow==0)keyTicks=0;
                keySide=sideNow;
                frame.Turn*=InitialKey+(1-InitialKey)*Curve((keyTicks/(float)Hz-KeyDelay)/KeyRamp);
                keyTicks++;
            }
            p.SnowDrag=SnowResistance(p,gate);
#endif
            float kick=hill==Hill.Kick&&((p.S>332&&p.S<334)||(p.S>630&&p.S<632)||(p.S>1005&&p.S<1007))?3.2f:0;
            bool wasOn=p.Grounded;
#if SLOPE_TRAIL
            p.StepTrail(frame.Turn,frame.Pitch,frame.Tuck,frame.Stop,Grade(hill,p.S),
                        TrackCenter(p.S,gate),kick,keys&&scheme==Scheme.Progressive);
#else
            p.Step(frame.Turn,frame.Pitch,frame.Tuck,frame.Stop,Grade(hill,p.S),kick);
#endif
            if(!float.IsFinite(p.S+p.Offset+p.Speed+p.Lift+p.Landing))throw new ArithmeticException();
            if(wasOn&&!p.Grounded)r.Air++;
            if(!p.Grounded)r.AirTicks++;
            if(!wasOn&&p.Grounded)r.Landing=Max(r.Landing,p.Landing);
            if(p.Impact>0)r.Hits++;
            r.MaxX=Max(r.MaxX,Abs(p.Offset));r.Peak=Max(r.Peak,p.Speed);r.MaxLift=Max(r.MaxLift,p.Lift);
            r.TurnTotal+=Abs(frame.Turn);
            int side=Abs(p.Edge)>.14f?Sign(p.Edge):0;
            if(side!=0 && side!=lastSide){lastSide=side;r.Turns++;}
            if(gate<Posts.Length && p.S>=Posts[gate]){
                float error=Abs(p.Offset-Lane[gate]);
                if(error<1.85f)r.Inner++;
                if(error<5.5f)r.Broad++;
                r.MaxError=Max(r.MaxError,error);
                gate++;
            }
            if(record && (t%4==0||p.Grounded!=wasOn))path.WriteLine($"{t},{p.S:F4},{p.Offset:F4},{p.Speed:F4},{p.Heading+p.Slip:F4},{frame.Turn:F4},{frame.Pitch:F4},{frame.Tuck},{frame.Stop},{gate},{(p.Grounded?0:1)},{p.Landing:F4}");
            r.Frames=t+1;
        }
        if(gate!=Posts.Length || p.S<End)throw new InvalidDataException($"incomplete {style} {scheme} {hill} {seed}");
        runs++;
        table.WriteLine($"{style},{scheme},{hill},{lagTicks},{gain},{seed},{r.Time:F4},{r.Inner},{r.Broad},{r.MaxError:F3},{r.MaxX:F3},{r.Hits},{r.Turns},{r.Air},{r.AirTicks},{r.MaxLift:F4},{r.Landing:F4},{r.Peak:F3},{r.TurnTotal/r.Frames:F4}"+Options());
        return r;
    }

    static double Q(IEnumerable<float> source,double p){
        var values=source.OrderBy(v=>v).ToArray();
        return values[Max(0,(int)Ceiling(values.Length*p)-1)];
    }

    static Result[] Band(Rider style,Scheme keys=Scheme.Raw,Hill hill=Hill.Smooth,int lag=8,float gain=1,int n=24){
        var samples=Enumerable.Range(0,n).Select(seed=>Trial(style,keys,hill,lag,gain,seed,seed==0&&gain==1&&lag==8)).ToArray();
        double q(Func<Result,float> f,double p=.5)=>Q(samples.Select(f),p);
        Console.WriteLine($"{style,-12} {keys,-6} {hill,-7} lag={lag*1000.0/Hz,5:F1}ms gain={gain,4:F2} n={n,2} sec={q(v=>v.Time),5:F2} inner={q(v=>v.Inner),2:F0} broad={q(v=>v.Broad),2:F0} worstBroad={samples.Min(v=>v.Broad),2} hit={samples.Sum(v=>v.Hits),3} turns={q(v=>v.Turns),3:F0} air={q(v=>v.Air),2:F0} maxLift={q(v=>v.MaxLift),5:F3} p95X={q(v=>v.MaxX,.95),5:F2}");
        return samples;
    }

    static string Options(bool header=false){
#if SLOPE_CANDIDATES
        return header?",snow,drag,key_initial,key_delay_s,key_ramp_s,plan,aim,inner_radius,outer_radius":
            $",{Snow},{Drag},{InitialKey},{KeyDelay},{KeyRamp},{Plan},{AimFactor},{Inside},{Outside}";
#else
        return "";
#endif
    }

    static int Main(string[] args){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        folder=args[0];
        using var output=new StreamWriter(Path.Combine(folder,"metrics.csv"));
        table=output;
        table.WriteLine("style,scheme,hill,lag_ticks,gain,seed,seconds,inner,broad,max_miss_m,max_x_m,impacts,turn_reversals,flights,air_ticks,max_lift_m,max_landing,peak_mps,avg_abs_turn"+Options(true));
        Console.WriteLine("Simulation only. The added lag, response times and noise are assumptions. No Unity, device, actual terrain or human comfort claim.");
#if SLOPE_CANDIDATES
        CompareCandidates();
#elif SLOPE_TRAIL
        CheckTrail();
#else
        var coast=Band(Rider.Glide,n:1)[0];
        var shortest=Band(Rider.StraightTuck,n:1)[0];
        Check(coast.Inner==0&&shortest.Inner==0,"zero steering misses every inside line");
        foreach(var style in new[]{Rider.Novice,Rider.Touch,Rider.Skilled}){
            foreach(int lag in new[]{4,8,12})
            foreach(float gain in new[]{.8f,1f,1.25f}){
                var group=Band(style,lag:lag,gain:gain);
                if(gain==1&&lag==8){
                    Check(group.All(v=>v.Hits==0&&v.Broad>=13),style+" nominal comfort line 13/15 or better");
                    if(style==Rider.Skilled)Check(group.Average(v=>v.Inner)>=10,"skilled average >=10 inside lines");
                }
            }
        }
        foreach(var scheme in new[]{Scheme.Raw,Scheme.Pulse,Scheme.Smooth,Scheme.Soft}) {
            foreach(int lag in new[]{0,8,12})Band(Rider.Keyboard,scheme,lag:lag);
        }
        foreach(var hill in new[]{Hill.Coarse,Hill.Linear,Hill.Steep,Hill.Shallow,Hill.Kick}){
            foreach(var style in new[]{Rider.Novice,Rider.Skilled}){
                var group=Band(style,hill:hill);
                if(hill==Hill.Linear)Check(group.All(v=>v.Air==0),"linear interpolation avoids false jumps / "+style);
                if(hill==Hill.Kick)Check(group.All(v=>v.Air==3&&v.Hits==0),"three intended lips / "+style);
            }
        }
#endif
        Console.WriteLine($"runs={runs} checks={checks} failures={failed}");
        return failed==0?0:2;
    }
}
