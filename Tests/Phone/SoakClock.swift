import Foundation

/// Synthetic native soak only. MotionSample stamps and activeStart come from
/// the same host's systemUptime. Receiver capture time starts earlier in --multi.
struct SoakClock {
    static let edgeSeconds=60.25
    let quietSeconds:Double
    init(quietSeconds:Double=Self.edgeSeconds){self.quietSeconds=quietSeconds}

    struct Quiet {
        var count=0,steer=0.0,pitch=0.0,pedals=0
        var first=Double.infinity,last = -Double.infinity
        mutating func add(_ dt:Double,_ x:Double,_ y:Double,_ held:Bool) {
            count+=1
            first=min(first,dt);last=max(last,dt)
            steer=max(steer,abs(x));pitch=max(pitch,abs(y))
            if held {pedals+=1}
        }
        var passed:Bool {last-first>=60 && steer==0 && pitch==0 && pedals==0}
        var summary:String {
            String(format:"n=%d active=%.6f..%.6f s peak steer=%.7f pitch=%.7f held=%d",
                   count,first,last,steer,pitch,pedals)
        }
    }
    var start=Quiet(),end=Quiet()
    mutating func observe(stampMicros:Double,activeStart:Double,duration:Int,
                          x:Double,y:Double,held:Bool){
        guard duration>=150 && activeStart.isFinite else{return}
        let dt=stampMicros*1e-6-activeStart
        guard dt>=0 && dt<Double(duration) else{return}
        if dt<quietSeconds {start.add(dt,x,y,held)}
        if dt>Double(duration)-quietSeconds {end.add(dt,x,y,held)}
    }
}

#if SOAK_CLOCK_CHECK
/// No plugin, listener or sensor. Read only synthetic fixtures from standard input.
@main struct ClockCheck {
    static func main() {
        var caseA=SoakClock()
        // The same 268 ms capture lead seen in the first multi-sport soak.
        let origin=1000.268
        for t in [-0.001,0.017,60.199,60.251,1739.748,1739.951,1799.998,1800.001] {
            let moving=t<0 || t>1800 || (t>=60.25 && t<=1739.75)
            caseA.observe(stampMicros:(origin+t)*1e6,activeStart:origin,duration:1800,
                          x:moving ? -0.6796:0,y:moving ? 0.2066:0,held:moving)
        }
        precondition(caseA.start.count==2 && caseA.end.count==2 && caseA.start.passed && caseA.end.passed)
        caseA.observe(stampMicros:(origin+1750)*1e6,activeStart:origin,duration:1800,x:.zero,y:.zero,held:true)
        precondition(!caseA.end.passed && caseA.end.pedals==1)
        caseA.observe(stampMicros:(origin+2)*1e6,activeStart:origin,duration:1800,x:0,y:-0.003,held:false)
        precondition(!caseA.start.passed && caseA.start.pitch==0.003)
        print("PASS excludes pre-roll, active turn and post-roll; detects held pedals and nonzero pitch")
        guard CommandLine.arguments.contains("--multi-trace") else{return}
        let columns="index,connection,receive_ms,seq,sample_us,raw,motion,echo_ms,x,y,z,steer,pitch,throttle,brake,action,screen,sport,flags,sensitivity"
        precondition(readLine()==columns)
        var estimates=[Double]()
        var samples=[(stamp:Double,rx:Double,angle:Double,elev:Double,steer:Double,pitch:Double,held:Bool)]()
        while let line=readLine(){
            let cells=line.split(separator:",")
            precondition(cells.count==20 && cells[6]=="1")
            if cells[5] != "1" || cells[16] != "2" || cells[18] != "3"{continue}
            let stamp=Double(cells[4])!,rx=Double(cells[2])!
            guard rx<61_000 || rx>1_739_000 else{continue}
            let angle=atan2(-Double(cells[9])!,-Double(cells[8])!)*180/Double.pi
            let elev=asin(Double(cells[10])!)*180/Double.pi
            if rx<1000 && angle>0 && angle<0.58 {
                // Invert the first second of the known low-amplitude synthetic roll.
                estimates.append(stamp*1e-6-asin(angle/0.58)/0.4)
            }
            samples.append((stamp,rx,angle,elev,Double(cells[11])!,Double(cells[12])!,cells[13]=="1"||cells[14]=="1"))
        }
        precondition(estimates.count>=10 && estimates.max()!-estimates.min()!<1.01e-6)
        let start=estimates.sorted()[estimates.count/2]
        let former=CommandLine.arguments.contains("--legacy-window")
        var probe=SoakClock(quietSeconds:former ? 60:SoakClock.edgeSeconds),old=0.0,moving=0,worstError=0.0
        for sample in samples{
            let dt=sample.stamp*1e-6-start
            let rest=dt<probe.quietSeconds || dt>1800-probe.quietSeconds
            if dt>=0 && dt<1800{
                let roll=rest ? 0.58*sin(dt*0.4):30*sin(dt*2.05)
                let pitch = -34+(rest ? 0.55:13)*cos(dt*1.72)
                worstError=max(worstError,max(abs(sample.angle-roll),abs(sample.elev-pitch)))
            }
            if sample.rx>=1_740_000 && sample.rx<=1_800_000{
                old=max(old,abs(sample.steer));if !rest {moving+=1}
            }
            probe.observe(stampMicros:sample.stamp,activeStart:start,duration:1800,
                          x:sample.steer,y:sample.pitch,held:sample.held)
        }
        print("Source epoch estimated from \(estimates.count) synthetic gravity readings. Maximum checked angle error \(worstError) deg")
        print("Old end window used capture time: \(moving) active-turn samples, peak steer \(old)")
        print("Synthetic source first quiet interval: "+probe.start.summary)
        print("Synthetic source last quiet interval: "+probe.end.summary)
        precondition(worstError<0.0001)
        for part in [probe.start,probe.end]{
            if former {
                precondition(part.last-part.first>59.9 && part.steer==0 && part.pitch==0 && part.pedals==0)
            }else{precondition(part.passed)}
        }
        print("PASS synthetic windows only. No physical phone verdict.")
    }
}
#endif
