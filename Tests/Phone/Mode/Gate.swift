import Foundation
@main struct GateCases {
    static var n=0
    static func check(_ ok:Bool,_ label:String) {
        n+=1
        if !ok {print("FAIL \(n) \(label)");exit(1)}
    }
    static func main(){
        let legacy="h|1|0|0|0|0|0|0|0"
        for platform in [false,true] {
            for bridge in [false,true] {
                for client in [false,true] {
                    let gate=InputGate(motion:platform,screen:.menu,sport:0)
                    gate.allowSwitch=bridge
                    gate.attach(1,negotiated:client)
                    let offered=platform && bridge && client
                    let packet=gate.heartbeat(1)
                    check(packet==(offered ? legacy+"|2|1":legacy),"offer matrix")
                    check(gate.selectInput(false,challenge:gate.serial,now:1)==offered,"old or browser mode")
                    check(gate.native==platform && gate.motion==(platform && !offered),"no transport changes")
                    check(!gate.calibrated && gate.axes.neutral,"handshake always neutral")
                }
            }
        }
        print("PASS 8 native/browser, C# and client capability combinations")
        let gate=InputGate(motion:true,screen:.pause,sport:3)
        gate.allowSwitch=true
        var t=3.0, seq=0, modeEdges=0
        var lastMotion=true
        gate.attach(t,negotiated:true)
        gate.onSample={row in
            if row.motion != lastMotion {
                modeEdges+=1
                check(row.flags==1 && row.axes.neutral,"new mode must start centered and unarmed")
            }
            lastMotion=row.motion
        }
        func stamp() { _=gate.heartbeat(t) }
        func frame(_ keys:Int=0,action:Int=0,tilt:Bool=false,challenge:Int?=nil,dt:Double=0.01666666666667) {
            t+=dt
            seq+=1
            stamp()
            let xyz=gate.motion ? (tilt ? "-0.692820323|-0.4|-0.6":"-0.8|0|-0.6") : (tilt ? "0.8|-0.7|0":"0|0|0")
            let packet=PadFrame("p|\(challenge ?? gate.serial)|\(seq)|\(Int(t*1e6))|\(xyz)|\(keys)|\(action)|100")!
            check(gate.accept(packet,now:t),"valid frame")
        }
        frame(action:8)
        check(gate.calibrated && gate.take(t)==8,"motion centered")
        var samples=0
        for step in 0..<11 {
            gate.setState(.play,sport:step%7)
            if !gate.calibrated {frame(action:8,dt:0.1);check(gate.take(t)==8,"sport center")}
            frame()
            for i in 0..<9819 {
                let keys=i%120<56 ? 1:2
                frame(keys,tilt:true)
                check(gate.online && gate.calibrated && !gate.lost && gate.axes.steer>0.6,"new mode delivers fresh steering")
                check(gate.axes.throttle==(keys==1 ? 1:0) && gate.axes.brake==(keys==2 ? 1:0),"pedals")
                if i%300==0 {
                    check(!gate.selectInput(!gate.motion,challenge:gate.serial,now:t),"no rolling mode swaps")
                }
                samples+=1
            }
            if step==10{break}
            let old=gate.motion
            gate.setState(.pause,sport:gate.sport)
            check(gate.axes.neutral,"pause boundary")
            frame(action:3,tilt:true)
            let stale=gate.serial
            check(gate.selectInput(!old,challenge:stale,now:t),"valid choice")
            check(!gate.calibrated && gate.axes.neutral && gate.take(t)==0,"flush pending continue")
            check(!gate.selectInput(old,challenge:stale,now:t),"replayed challenge")
            frame(3,action:8,tilt:true,challenge:stale)
            check(!gate.calibrated && gate.axes.neutral,"pre-switch frame")
            frame(3,action:8,tilt:true)
            check(!gate.calibrated && gate.axes.neutral && gate.take(t)==0,"both held")
            frame(2,action:8,tilt:true)
            check(!gate.calibrated && gate.axes.neutral,"brake held")
            if !gate.motion {
                frame(action:8,tilt:true)
                check(!gate.calibrated && gate.axes.neutral,"stick must release")
            }
            frame()
            frame(action:3,dt:0.1)
            check(!gate.calibrated && gate.axes.neutral && gate.take(t)==0,"no continue before calibration")
            frame(action:8,dt:0.1)
            check(gate.calibrated && gate.axes.neutral && gate.take(t)==8,"new orientation accepted")
            frame(action:3,dt:0.1)
            check(gate.take(t)==3 && gate.connection==1,"continue, no scan")
        }
        check(modeEdges==10 && gate.connection==1,"ten changes")
        print("PASS \(samples) simulated steps, \(modeEdges) actual mode changes, 1 logical connection. Virtual clock only.")
        gate.setState(.pause,sport:0)
        frame()
        check(!gate.selectInput(false,challenge:gate.serial,now:t+0.18),"expired challenge")
        frame()
        check(gate.selectInput(false,challenge:gate.serial,now:t),"final touch")
        gate.detach()
        gate.attach(t,negotiated:true)
        check(!gate.motion && !gate.calibrated && gate.lost && gate.axes.neutral,"reconnect keeps choice, no calibration")
        gate.detach()
        gate.attach(t,negotiated:false)
        check(gate.motion && !gate.dual && !gate.calibrated && gate.axes.neutral,"old client disables switching")
        print("PASS \(n) gate checks. No socket, game, iPhone or real endurance.")
    }
}
