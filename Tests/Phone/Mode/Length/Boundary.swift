import Foundation

/// An input-method request still belongs to the same encrypted session. It
/// should remain available even when a route change has just been delivered.
@main enum Boundary {
    static var checks=0
    static func expect(_ ok:Bool,_ label:String){
        checks+=1
        if !ok {print("FAIL",label);exit(2)}
    }
    static func main(){
        for native in [false,true] {
            for later in [1,2,3,7,8,9,11] {
                let gate=InputGate(motion:native,screen:.menu,sport:0)
                gate.allowSwitch=true;gate.routeMask=1
                gate.attach(0,negotiated:native,length:true)
                var sequence=0
                func submit(_ code:Int,_ t:Double,stamped:Int?=nil){
                    if stamped==nil { _=gate.heartbeat(t) }
                    sequence+=1
                    let x=native ? -0.8:0,z=native ? -0.6:0
                    let text="p|\(stamped ?? gate.serial)|\(sequence)|\(sequence)|\(x)|0|\(z)|0|\(code)|100"
                    expect(gate.accept(PadFrame(text)!,now:t),"packet")
                }
                submit(11,0.010);submit(0,0.070);submit(0,0.105)
                let liveChallenge=gate.serial
                expect(gate.take(0.114)==11,"delayed length")
                if native {
                    expect(gate.selectInput(false,challenge:liveChallenge,now:0.115),
                           "same-session source method blocked after a delayed choice")
                    expect(gate.online && !gate.motion && !gate.calibrated && gate.axes.neutral,
                           "switch did not disarm")
                }
                submit(later,0.148,stamped:liveChallenge)
                expect(gate.take(0.150)==0 && !gate.calibrated && gate.axes.neutral,"stale menu edge")
                if !native {
                    submit(8,0.155)
                    expect(gate.take(0.156)==8 && gate.calibrated,"40 ms fresh center wrongly suppressed")
                }
                gate.detach()
            }
        }
        print("PASS",checks,"fresh choice, same-session switch can cross delivery, stale control cannot.")
    }
}
