using System;
using System.Linq;
using Altitude;
using static System.Math;

// Evaluated against an isolated copy of SkiRun. Uses no player-facing assistance
// and touches no Unity components. The same synthetic rider closes the loop.
static partial class Robustness {
    enum SnowType { None, Gate, Continuous }
    static SnowType Snow;
    static float Drag=0,InitialKey=.34f,KeyDelay=.12f,KeyRamp=.42f;
    static string Plan="original";
    static float AimFactor=1;
    static float Inside=1.85f,Outside=5.5f;

    static float Curve(float t){
        t=Clamp(t,0,1);
        return t*t*(3-2*t);
    }

    static float SnowResistance(SkiRun p,int gate){
        if(Snow==SnowType.None || Drag<=0)return 0;
        float nextS=gate<Posts.Length?Posts[gate]:End,lastS=gate>0?Posts[gate-1]:0;
        float nextX=gate<Lane.Length?Lane[gate]:0,lastX=gate>0?Lane[gate-1]:0;
        float amount;
        if(Snow==SnowType.Continuous) {
            // A compacted path connecting consecutive posts. Softer snow
            // outside it, no positive acceleration or forced steering.
            float x=lastX+(nextX-lastX)*Curve((p.S-lastS)/(nextS-lastS));
            amount=Curve((Abs(p.Offset-x)-Inside)/(Outside-Inside));
        } else {
            // A short worn patch only adjacent to each post.
            float before=nextS-p.S,after=p.S-lastS;
            int near=before<after?gate:gate-1;
            if(near<0||near>=Posts.Length)return 0;
            amount=(1-Curve(Min(before,after)/24))*Curve((Abs(p.Offset-Lane[near])-Inside)/(Outside-Inside));
        }
        float v=p.Speed/25f;
        return Drag*amount*(.18f+Min(1.4f,.82f*v*v));
    }

    static Result[] Group(Rider r,Scheme mode=Scheme.Raw,int lag=8,float gain=1,Hill hill=Hill.Smooth,int n=12){
        return Enumerable.Range(0,n).Select(seed=>Trial(r,mode,hill,lag,gain,seed)).ToArray();
    }
    static double Med(Result[] group,Func<Result,float> field)=>Q(group.Select(field),.5);

    static void PackedLines(){
        foreach(var snow in new[]{SnowType.None,SnowType.Gate,SnowType.Continuous}){
            Snow=snow;
            foreach(float a in new[]{0f,.4f,.8f,1.2f,1.6f,2.0f}) {
                if((a==0)!=(snow==SnowType.None))continue;
                Drag=a;
                var coast=Group(Rider.Glide,n:1)[0];
                var tuck=Group(Rider.StraightTuck,n:1)[0];
                var slow=Group(Rider.Novice);
                var fast=Group(Rider.Skilled);
                var steady=Group(Rider.Skilled,gain:.8f);
                var sharp=Group(Rider.Skilled,gain:1.25f);
                double pro=Med(fast,v=>v.Time),basic=Med(slow,v=>v.Time);
                Console.WriteLine($"snow={Snow,-10} drag={Drag:F1} coast={coast.Time:F2} tuck={tuck.Time:F2} skilled={pro:F2} lead={tuck.Time-pro,6:F2} beginner={basic:F2} steady={Med(steady,v=>v.Time):F2} sharp={Med(sharp,v=>v.Time):F2} inside={Med(fast,v=>v.Inner),2:F0} avoidHits={fast.Sum(v=>v.Hits)+slow.Sum(v=>v.Hits)}");
                Check(fast.Concat(slow).All(v=>v.Hits==0 && v.Broad>=13),$"{Snow} {a} wide-line safety");
            }
        }
        Snow=SnowType.None;Drag=0;
    }

    static void Steering(){
        foreach(float first in new[]{.25f,.31f,.37f,.43f,.49f}){
            foreach(float start in new[]{.09f,.16f,.23f}){
                InitialKey=first;KeyDelay=start;KeyRamp=.42f;
                var basic=Group(Rider.Keyboard,Scheme.Progressive);
                var late=Group(Rider.Keyboard,Scheme.Progressive,lag:12);
                var fast=Group(Rider.RaceKeys,Scheme.Progressive);
                Console.WriteLine($"keys={first:F2}/{start:F2}s beginner={Med(basic,v=>v.Time):F2} inner={Med(basic,v=>v.Inner):F0} changes={Med(basic,v=>v.Turns):F0} late changes={Med(late,v=>v.Turns):F0} fast={Med(fast,v=>v.Time):F2} inner={Med(fast,v=>v.Inner):F0} changes={Med(fast,v=>v.Turns):F0} worstWide={fast.Concat(late).Min(v=>v.Broad)}");
            }
        }
        foreach(var key in new[]{Scheme.Raw,Scheme.Pulse,Scheme.Soft}){
            var slow=Group(Rider.Keyboard,key);
            var fast=Group(Rider.RaceKeys,key);
            Console.WriteLine($"reference={key,-6} beginner={Med(slow,v=>v.Time):F2} inner={Med(slow,v=>v.Inner):F0} changes={Med(slow,v=>v.Turns):F0} fast={Med(fast,v=>v.Time):F2} inner={Med(fast,v=>v.Inner):F0} changes={Med(fast,v=>v.Turns):F0} worstWide={fast.Min(v=>v.Broad)}");
        }
    }
    // Challenge the apparently good settings with different lateral lines,
    // gate timing, steering corrections and slopes, keeping them out of fitting.
    static void Holdout(){
        var posts=(float[])Posts.Clone();
        var lane=(float[])Lane.Clone();
        Snow=SnowType.Continuous;Drag=.8f;
        foreach(string layout in new[]{"original","gentle","asymmetric","slalom"}){
            Plan=layout;
            for(int i=0;i<Posts.Length;i++){
                int sign=i%2==0?1:-1;
                Posts[i]=posts[i]+(layout=="slalom"?sign*6:0);
                switch(layout){
                    case "gentle":Lane[i]=lane[i]*.8f;break;
                    case "asymmetric":Lane[i]=lane[i]+3.5f*(float)Sin(i*.81);break;
                    case "slalom":Lane[i]=lane[i]*1.35f;break;
                    default:Lane[i]=lane[i];break;
                }
            }
            Console.WriteLine("Holdout layout "+layout);
            KeyDelay=1.08f;KeyRamp=.43f;
            foreach(float initial in new[]{.28f,.34f,.4f,.46f,.52f,.58f,1f}){
                InitialKey=initial;
                var basic=Group(Rider.Keyboard,Scheme.Progressive);
                var fast=Group(Rider.RaceKeys,Scheme.Progressive);
                var extra=Group(Rider.RaceKeys,Scheme.Progressive,lag:12,hill:Hill.Steep);
                Console.WriteLine($"  hold={initial:F2} beginner={Med(basic,v=>v.Time):F2} inner={Med(basic,v=>v.Inner):F0} changes={Med(basic,v=>v.Turns):F0} fast={Med(fast,v=>v.Time):F2} inner={Med(fast,v=>v.Inner):F0} changes={Med(fast,v=>v.Turns):F0} steepWide={Med(extra,v=>v.Broad):F0} worstWide={basic.Concat(fast).Min(v=>v.Broad)}");
            }
            InitialKey=.40f;
            var tuck=Group(Rider.StraightTuck,n:1)[0];
            var beginner=Group(Rider.Novice);
            Console.WriteLine($"  straight={tuck.Time:F2} novice={Med(beginner,v=>v.Time):F2} worstBroad={beginner.Min(v=>v.Broad)}");
            foreach(float aim in new[]{.4f,.55f,.7f,.85f,1f,1.15f}) {
                AimFactor=aim;
                var quick=Group(Rider.Skilled);
                Console.WriteLine($"  aim={aim:F2} time={Med(quick,v=>v.Time):F2} lead={tuck.Time-Med(quick,v=>v.Time):F2} inner={Med(quick,v=>v.Inner):F0} wide={Med(quick,v=>v.Broad):F0}");
            }
            AimFactor=1;
            Check(beginner.All(v=>v.Broad>=13&&v.Hits==0),"unfamiliar layout broad safety "+layout);
        }
        Array.Copy(posts,Posts,Posts.Length);Array.Copy(lane,Lane,Lane.Length);
    }
    static void Widths(){
        Snow=SnowType.Continuous;
        Plan="width";
        foreach(var radius in new[]{(.5f,2.4f),(.75f,3f),(1f,3.5f),(1.4f,4.4f),(1.85f,5.5f)}){
            Inside=radius.Item1;Outside=radius.Item2;
            foreach(float drag in new[]{.65f,.8f,1.1f}){
                Drag=drag;
                AimFactor=1;
                var straight=Group(Rider.StraightTuck,n:1)[0];
                var gentle=Group(Rider.Novice);
                var fast=Group(Rider.Skilled);
                var fastLowGain=Group(Rider.Skilled,gain:.8f);
                var fastHighGain=Group(Rider.Skilled,gain:1.25f);
                AimFactor=.85f;var cut=Group(Rider.Skilled);
                AimFactor=.70f;var cutMore=Group(Rider.Skilled);
                double t=Med(fast,v=>v.Time);
                Console.WriteLine($"strip={Inside:F2}-{Outside:F2} drag={Drag:F2} beginner={Med(gentle,v=>v.Time):F2} straight={straight.Time:F2} skilled={t:F2} lead/straight={straight.Time-t:F2} lead/85%={Med(cut,v=>v.Time)-t:F2} lead/70%={Med(cutMore,v=>v.Time)-t:F2} steady={Med(fastLowGain,v=>v.Time):F2} sharp={Med(fastHighGain,v=>v.Time):F2}");
            }
        }
    }
    static void CompareCandidates(){
        Console.WriteLine("Isolated snow and keyboard alternatives. No changes to production model.");
        PackedLines();
        Steering();
        Holdout();
        Widths();
    }
}
