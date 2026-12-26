import Foundation
import simd

/// No sockets, camera or device. The virtual player faces a screen above a
/// horizontal table. Device axes are portrait-fixed even when held sideways.
private struct Pose {
    let cameraLeft: Bool
    let aboveTable: Double
    func sample(roll: Double = 0, pull: Double = 0, gain: Int = 100, tick: Int = 1,
                keys: Int = 0, action: PadAction = .none) -> PadFrame {
        let deg = Double.pi / 180
        // Player coordinates +X right, +Y up, +Z towards the player.
        // Device +Y points towards its camera in portrait. Rotate into
        // landscape, turn the wheel clockwise, then tip the top edge away.
        let landscape = simd_quatd(angle: cameraLeft ? .pi/2 : -.pi/2, axis: [0,0,1])
        let wheel = simd_quatd(angle: -roll*deg, axis: [0,0,1])
        let slope = simd_quatd(angle: (aboveTable+pull-90)*deg, axis: [1,0,0])
        let g = (slope * wheel * landscape).inverse.act([0,-1,0])
        return PadFrame("p|\(tick)|\(tick)|\(tick*100000)|\(g.x)|\(g.y)|\(g.z)|\(keys)|\(action.rawValue)|\(gain)")!
    }
}

@main struct GripCheck {
    private static var count = 0
    static func main() {
        print("OFFLINE simulated gravity -> shipping Mac InputGate. No network, iOS device, UI or Unity.")
        let routes = CommandLine.arguments.dropFirst().compactMap { Int($0) }
        expect(!routes.isEmpty && Set(routes).count == routes.count && routes.allSatisfy { (0...6).contains($0) }, "pass menu IDs in order")
        for left in [true, false] {
            for incline in [45.0, 52.0, 60.0] {
                let pose = Pose(cameraLeft:left, aboveTable:incline)
                guard let origin = NeutralGrip(pose.sample()) else { return fail("neutral posture") }
                for gain in [80,100,125] {
                    for sign in [-1.0,1.0] {
                        // Probe *both sides* of the dead zone, two distinct
                        // consumers' centre thresholds, and full travel.
                        for axis in [0,1] {
                            let dead:Double = axis == 0 ? 0.85 : 1.1
                            let full:Double = axis == 0 ? 42 : 22
                            for threshold in [0.0,0.03,0.05,1.0] {
                                for eps in [-0.001,0.001] {
                                    let amount = sign * (dead+(full-dead)*threshold*100/Double(gain)+eps)
                                    let f = pose.sample(roll:axis == 0 ? amount : 0, pull:axis == 1 ? amount : 0, gain:gain)
                                    guard let (x,y) = origin.project(f) else { return fail("unexpected projection loss") }
                                    let v = sign * (axis == 0 ? x : y)
                                    expect(abs(axis == 0 ? y : x)<1e-8, "other axis moved")
                                    expect(eps>0 ? (threshold == 1 ? v == 1 : v > threshold)
                                                 : (threshold == 0 ? v == 0 : v < threshold), "axis threshold")
                                }
                            }
                        }
                        for sign2 in [-1.0,1.0] {
                            let f = pose.sample(roll:sign*27, pull:sign2*13, gain:gain)
                            guard let (x,y) = origin.project(f) else { return fail("combined posture") }
                            expect(x*sign>0.45 && y*sign2>0.4, "combined polarity")
                        }
                    }
                }
            }
            let pose = Pose(cameraLeft:left, aboveTable:55)
            let gate = InputGate(motion:true, screen:.menu, sport:routes[0])
            gate.attach(0)
            var now = 0.0
            func send(_ action:PadAction = .none, keys:Int = 0, turn:Double = 0, pull:Double = 0, from:Pose? = nil) -> PadAction {
                now += 0.1
                _ = gate.heartbeat(now)
                let packet = (from ?? pose).sample(roll:turn, pull:pull, tick:gate.serial, keys:keys, action:action)
                expect(gate.accept(packet, now:now+0.001), "reject valid input")
                return PadAction(rawValue:gate.take(now+0.002))!
            }
            // A menu packet announces the desired action. Route and screen
            // changes below stand in for Unity, which is not run in this test.
            for direction in [1,-1] {
                for _ in routes {
                    let d:PadAction = direction > 0 ? .next : .prev
                    expect(send(d)==d, "route selection")
                    let index = (routes.firstIndex(of:gate.sport)! + direction + routes.count) % routes.count
                    let id = routes[index]
                    gate.setState(.menu, sport:id)
                    expect(gate.flags==1 && gate.axes.neutral, "clear on sport change")
                    if id < 5 { expect(send(.mode) == .mode, "mode in menu") }
                    expect(send(.calibrate, keys:1) == .none && gate.problem==1 && !gate.calibrated, "pedal calibration rejected")
                    expect(send(.calibrate) == .calibrate && gate.flags==3 && gate.axes.neutral, "release & center")
                    expect(send(.ok) == .ok, "start allowed")
                    gate.setState(id == 5 ? .play : .countdown, sport:id)
                    _ = send()
                    _ = send(keys:1, turn:15, pull:8)
                    expect(gate.axes.throttle==1 && gate.axes.brake==0 && gate.axes.steer>0.3 && gate.axes.pitch>0.3,"right press, right turn, pull")
                    gate.setState(.play, sport:id)
                    expect(gate.axes.throttle==1 && gate.axes.steer>0.3, "start preserves held pedal")
                    _ = send(keys:2, turn:-15, pull:-8)
                    expect(gate.axes.brake==1 && gate.axes.throttle==0 && gate.axes.steer < -0.3 && gate.axes.pitch < -0.3,"left press, left turn, push")
                    expect(send(.mode) == .none, "no mode in play")
                    expect(send(.pause) == .pause, "pause")
                    gate.setState(.pause, sport:id)
                    expect(gate.axes.neutral && send(.menu) == .menu, "pause -> map")
                    gate.setState(.menu, sport:id)
                }
            }
            let low = Pose(cameraLeft:left, aboveTable:30)
            let flat = Pose(cameraLeft:left, aboveTable:20)
            expect(NeutralGrip(flat.sample()) == nil, "reject near-flat zero")
            expect(send(.calibrate,from:low) == .calibrate, "30 degree initial grip")
            gate.setState(.play,sport:routes[0])
            _ = send(from:low)
            _ = send(keys:1,pull:-22,from:low)
            expect(gate.lost && !gate.calibrated && gate.problem==2 && gate.axes.neutral, "flat projection must stop")
            gate.setState(.lost,sport:routes[0])
            expect(send(.calibrate) == .calibrate && gate.flags==3 && gate.axes.neutral, "recover from flat")
            expect(send(.ok) == .ok, "continue explicitly")
            print("PASS camera", left ? "left" : "right", "45/52/60 degrees, gains 80/100/125, menu forward & backward", routes)
        }
        print("PASS known hazard reproduced both ways. 20 deg rejected. 30 deg accepts calibration but 22 deg push enters lost + zero. 55 deg recovers.")
        for g in [80,100,125] {
            func angles(_ dead:Double,_ full:Double) -> String {
                [0.0,0.03,0.05,1.0].map { String(format:"%.4f", dead+(full-dead)*$0*100/Double(g)) }.joined(separator:"/")
            }
            print("gain \(g)% dead/3%/5%/full turn \(angles(0.85,42)) pull \(angles(1.1,22)) deg")
        }
        print("PASS \(count) offline checks")
    }
    private static func expect(_ ok:Bool,_ message:String) {
        guard ok else { return fail(message) }
        count += 1
    }
    private static func fail(_ message:String) {
        print("FAIL",message)
        exit(1)
    }
}
