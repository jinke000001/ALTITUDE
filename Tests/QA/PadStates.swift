// Runs only InputGate with local Swift values. No sockets, running app, QR or sensor.
import Foundation

@main struct PadStates {
    static var checks=0
    static func require(_ condition:Bool,_ note:String) {
        if !condition { print("FAIL",note);exit(1) }
        checks+=1
    }
    static func trial(_ sport:Int, side:Double) {
        let motion=side != 0
        let gate=InputGate(motion:motion,screen:.menu,sport:sport)
        var clock=10.0, seq=0
        gate.attach(clock)
        func deliver(_ turn:Double=0, _ raise:Double=0, keys:Int=0, action:Int=0) {
            clock+=0.10;seq+=1
            _=gate.heartbeat(clock-0.004)
            let r=(turn+8)*Double.pi/180,p=(raise-14)*Double.pi/180
            let x=motion ? -side*cos(p)*cos(r) : turn/42
            let y=motion ? -side*cos(p)*sin(r) : raise/22
            let z=motion ? sin(p) : 0
            guard let f=PadFrame("p|\(gate.serial)|\(seq)|\(seq)|\(x)|\(y)|\(z)|\(keys)|\(action)|100")
                else { print("fixture rejected");exit(2) }
            require(gate.accept(f,now:clock),"stream packet")
        }
        deliver(action:8)
        require(gate.calibrated && !gate.lost && gate.take(clock)==8,"calibrate")
        gate.setState(.countdown,sport:sport)
        deliver()
        deliver(21,11,keys:1)
        require(gate.axes.steer>0.45 && gate.axes.pitch>0.45 && gate.axes.throttle==1,"right and up")
        gate.setState(.play,sport:sport)
        require(gate.axes.throttle==1,"intentional hold at start")
        deliver(-21,-11,keys:2)
        require(gate.axes.steer < -0.45 && gate.axes.pitch < -0.45 && gate.axes.throttle==0 && gate.axes.brake==1,"left and down")
        gate.setState(.pause,sport:sport)
        require(gate.axes.neutral,"pause transition")
        deliver(keys:2)
        require(gate.axes.neutral,"held brake in pause")
        gate.setState(.play,sport:sport)
        deliver(keys:2)
        require(gate.axes.neutral,"resume needs release")
        deliver()
        deliver(keys:1)
        require(gate.axes.throttle==1,"fresh pedal after release")
        let next=(sport+1)%7
        gate.setState(.menu,sport:next)
        require(!gate.calibrated && gate.axes.neutral,"sport change")
        deliver(21,11,keys:1)
        require(!gate.calibrated && gate.axes.neutral,"old axes invalid")
        deliver(action:8)
        require(gate.calibrated,"center new sport")
        gate.setState(.play,sport:next)
        deliver()
        deliver(keys:1)
        require(gate.axes.throttle==1,"second sport fresh pedal")
        gate.check(clock+0.221)
        require(!gate.online && gate.lost && gate.axes.neutral,"silent input cutoff")
        clock+=0.30
        gate.attach(clock)
        deliver(keys:1)
        require(gate.axes.neutral && !gate.calibrated,"reconnect while pressing")
        deliver(action:8)
        require(gate.calibrated && !gate.lost,"center after reconnect")
        deliver(keys:1)
        require(gate.axes.throttle==1,"post-calibration pedal")
        if motion {
            // Monotone packet clock can keep updating while a sensor timestamp stalls.
            let last=seq
            for i in 1...3 {
                clock+=0.10;seq+=1
                _=gate.heartbeat(clock-0.004)
                let f=PadFrame("p|\(gate.serial)|\(seq)|\(last)|\(-side)|0|0|1|0|100")!
                require(gate.accept(f,now:clock),"sensor duplicate \(i)")
            }
            require(gate.lost && !gate.calibrated && gate.axes.neutral,"frozen gravity despite live packets")
        }
    }
    static func main(){
        for sport in 0...6 {
            for side in [1.0,-1.0,0.0] { trial(sport,side:side) }
        }
        print("PASS",checks,"synthetic checks across 7 sports × 2 simulated orientations and touch. No C# bridge, network, iPhone or game.")
    }
}
