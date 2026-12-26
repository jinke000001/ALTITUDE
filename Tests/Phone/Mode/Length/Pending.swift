import Foundation

// Routed choice before the next game update. Explicit synthetic timestamps,
// never sleeps and never uses the network or a motion sensor.
@main enum Pending {
    static var checks=0, failures=0
    static func expect(_ value:Bool,_ name:String) {
        checks+=1
        if !value {
            failures+=1
            if failures<=10 { print("FAIL",name) }
        }
    }
    static func choice(_ native:Bool,_ touch:Bool,_ skew:Double,_ action:Int,_ beforeTake:Bool) {
        let g=InputGate(motion:native,screen:.menu,sport:0)
        g.allowSwitch=true; g.routeMask=1
        g.attach(0,negotiated:native,length:true)
        if native && touch {
            _=g.heartbeat(0)
            expect(g.selectInput(false,challenge:g.serial,now:0),"touch selected")
        }
        var seq=0
        func send(_ code:Int,at t:Double) {
            seq+=1;_=g.heartbeat(t)
            let x=g.motion ? -0.8:0.0,z=g.motion ? -0.6:0.0
            let line="p|\(g.serial)|\(seq)|\(seq)|\(x)|0|\(z)|0|\(code)|100"
            expect(g.accept(PadFrame(line)!,now:t),"sample")
        }
        let summary="transport=\(native ? "native":"web") touch=\(touch) deltaMs=\(skew) later=\(action) beforeTake=\(beforeTake)"
        send(8,at:0.01)
        expect(g.take(0.011)==8 && g.calibrated,"first center")
        send(11,at:0.125)
        expect(g.online && !g.calibrated && g.axes.neutral,"choice initially disarmed")
        var tick=0.145
        let when=0.125+skew/1000
        while tick+0.001<when {send(0,at:tick);tick+=0.016}
        if !beforeTake {
            expect(g.take(when-0.0001)==11,"consumption before overlapping request")
        }
        send(action,at:when)
        let accepted=g.take(when+0.0001)
        let duplicate=g.take(when+0.0002)
        expect(accepted==(beforeTake ? 11:0) && duplicate==0 && !g.calibrated && g.axes.neutral,summary+" got \(accepted)/\(duplicate) center=\(g.calibrated)")
        send(8,at:when+0.115)
        expect(g.take(when+0.116)==8 && g.calibrated && g.axes.neutral,"fresh calibration "+summary)
        send(3,at:when+0.23)
        expect(g.take(when+0.231)==3 && g.online,"new deliberate start "+summary)
    }
    static func stale(_ event:Int) {
        let gate=InputGate(motion:false,screen:.menu,sport:0)
        gate.routeMask=15;gate.attach(0,length:true)
        for (step,t) in [0.001,0.09,0.17,0.224].enumerated() {
            _=gate.heartbeat(t)
            let line="p|\(gate.serial)|\(step+1)|\(step+1)|0|0|0|0|\(step==0 ? 11:step==3 ? event:0)|100"
            expect(gate.accept(PadFrame(line)!,now:t),"submit stale probe")
        }
        expect(gate.take(0.225)==event && gate.take(0.226)==0,"expired length must not shadow later event \(event)")
    }
    static func main() {
        for src in [(false,true),(true,false),(true,true)] {
            for delta in [1.0,35.0,84.0,86.0,100.0,132.0,158.0,203.0,219.0] {
                for code in [1,2,3,7,8,9,11] {
                    choice(src.0,src.1,delta,code,true)
                    choice(src.0,src.1,delta,code,false)
                }
            }
        }
        for id in [1,2,3,7,8,9,11] {stale(id)}
        print("Checks",checks,"Failures",failures,"synthetic monotonic timeline. No Unity or phone.")
        if failures>0 {exit(1)}
    }
}
