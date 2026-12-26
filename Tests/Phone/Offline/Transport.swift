import Foundation

// In-memory stand-in for the network and permission boundary. This library
// cannot open a port, use a camera, generate an invite or read preferences.
private var now=1.0
private weak var current:InputGate?
private var sequence=0
enum PadClock { static var now:Double { simulatedNow() } }
private func simulatedNow()->Double { now }
struct LocalAddress { static func choose()->Self? { nil } }
struct PairingImage { let rgba:[UInt8];let size:Int }
final class PhoneServer {
    let gate:InputGate
    let qr:PairingImage?=nil
    var flags:Int {gate.flags}
    var secondsLeft:Double {0}
    init(queue:DispatchQueue,motion:Bool,screen:PlayScreen,sport:Int) {
        gate=InputGate(motion:motion,screen:screen,sport:sport)
        current=gate
    }
    func start(on _:LocalAddress?) {}
    func stop() {current=nil}
    func setState(_ screen:PlayScreen,sport:Int){gate.setState(screen,sport:sport)}
}

@_cdecl("sim_frame") public func frame(_ delta:Double,_ action:Int32,_ keys:Int32,_ turn:Double,_ pitch:Double,_ side:Int32) -> Int32 {
    now+=delta
    guard let gate=current else {return -1}
    if action == -2 {gate.detach();return 0}
    if action == -1 {gate.attach(now);sequence=0;return 0}
    if action == -3 {gate.check(now);return 0}
    sequence+=1
    _=gate.heartbeat(now)
    let r=turn * 42.0 * .pi / 180.0
    let p=(pitch * 22.0-35.0) * .pi / 180.0
    let sign=Double(side)
    let x=gate.motion ? -sign*cos(r)*cos(p) : turn
    let y=gate.motion ? -sign*sin(r)*cos(p) : pitch
    let z=gate.motion ? sin(p) : 0
    guard let packet=PadFrame("p|\(gate.serial)|\(sequence)|\(Int(now*1e6))|\(x)|\(y)|\(z)|\(keys)|\(action)|100") else{return -2}
    return gate.accept(packet,now:now) ? Int32(gate.flags) : -3
}
@_cdecl("sim_status") public func status() -> Int32 {
    guard let gate=current else{return -1}
    return Int32(100*gate.screen.rawValue+10*gate.sport+gate.flags)
}
