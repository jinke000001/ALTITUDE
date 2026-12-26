// ControllerModel fixture using only in-process fakes. Deliberately no camera,
// hardware motion, Network framework, device selection or permission checks.
import Foundation
import Combine

struct NativeInvite {}
enum ScenePhase {case active,inactive,background}
enum MediaKind {case video}
enum AVCaptureDevice {
    static func requestAccess(for:MediaKind,completion:@escaping(Bool)->Void) { fatalError("camera access forbidden") }
}
final class UIApplication {
    static let shared=UIApplication()
    var isIdleTimerDisabled=false
}
enum Feedback {case light}
struct UIImpactFeedbackGenerator {
    init(style:Feedback){}
    func impactOccurred(){}
}
enum Axis {case xArbitraryZVertical}
struct Reading {
    let timestamp=ProcessInfo.processInfo.systemUptime
    let gravity=(x:-0.8,y:0.0,z:-0.6)
}
enum FakeIssue:Error {case stale}
final class CMMotionManager {
    static var instances=[CMMotionManager]()
    init() {Self.instances.append(self)}
    var isDeviceMotionAvailable=true
    var isDeviceMotionActive=false
    var deviceMotionUpdateInterval=1.0/60
    var callbacks=[(Reading?,Error?)->Void]()
    func startDeviceMotionUpdates(using:Axis,to:OperationQueue,withHandler callback:@escaping(Reading?,Error?)->Void) {
        isDeviceMotionActive=true
        callbacks.append(callback)
    }
    func stopDeviceMotionUpdates(){isDeviceMotionActive=false}
}
final class MotionSession {
    var onChanged:(PadConnection,PadDisplay)->Void={_,_ in}
    var updates=0
    var sensitivity=100
    var taps=[Int]()
    func send(_ motion:Bool,_ phase:PadConnection = .online) {
        onChanged(phase,PadDisplay([1,0,0,0,0,0,0,0,2,motion ? 1:0])!)
    }
    func update(gravity:MotionSample){updates+=1}
    func start(_ invite:NativeInvite){}
    func stop(){}
    func suspend(){}
    func resume(){}
    func tap(_ code:Int){taps.append(code)}
    func pedal(_ mask:Int,pressed:Bool){}
}

@main enum ModelCheck {
    static var failures=0
    static func check(_ valid:Bool,_ label:String) {
        if !valid {failures+=1}
        print(valid ? "PASS":"FAIL",label)
    }
    static func later(_ seconds: Double,_ block:@escaping()->Void) {
        DispatchQueue.main.asyncAfter(deadline:.now()+seconds,execute:block)
    }
    static func main(){
        let early=ControllerModel(),ready=ControllerModel(),reconnect=ControllerModel(),twice=ControllerModel()
        let lateData=ControllerModel(),lateFailure=ControllerModel(),unavailable=ControllerModel(),waiting=ControllerModel()
        let cases=[early,ready,reconnect,twice,lateData,lateFailure,unavailable,waiting]
        for m in cases { m.session.send(true) }
        let devices=CMMotionManager.instances
        later(0.05) {
            devices[1].callbacks[0](Reading(),nil)
            devices[6].callbacks[0](nil,FakeIssue.stale)
            check(ready.motionHint==nil && ready.session.updates==1,"valid initial sample")
        }
        later(0.18) {
            for m in cases.prefix(6){m.session.send(false)}
            check(cases.prefix(6).allSatisfy{$0.motionHint==nil && !$0.display.motion},"six immediate touch changes clear motion hints")
        }
        later(0.4) {
            reconnect.session.send(true,.suspended)
            reconnect.session.send(false)
        }
        later(0.75) {
            twice.session.send(true)
            lateData.session.send(true)
            lateFailure.session.send(true)
        }
        later(0.83) {
            devices[4].callbacks[0](Reading(),nil)
            devices[5].callbacks[0](nil,FakeIssue.stale)
            check(lateData.session.updates==0,"old start cannot publish gravity to the next start")
            check(devices[5].isDeviceMotionActive,"late old error does not stop fresh manager")
            devices[4].callbacks[1](Reading(),nil)
            devices[5].callbacks[1](Reading(),nil)
            check(lateData.session.updates==1 && lateFailure.session.updates==1,"fresh callbacks still publish exactly once")
        }
        later(2.22) {
            for (name,m) in [("before first gravity",early),("after first gravity",ready),("after touch reconnect",reconnect)] {
                check(m.motionHint==nil && !m.display.motion && m.phase == .online,"touch recenter enabled "+name+" at 2.22s")
            }
            check(twice.motionHint=="正在读取动作数据","new timer gets its full grace period")
            check(unavailable.motionHint=="体感不可用，可改用触控","failure hint survives old timer")
            check(waiting.motionHint=="未收到动作数据，请检查动作权限","active silent motion still times out")
            devices[7].callbacks[0](Reading(),nil)
            check(waiting.motionHint==nil && waiting.session.updates==1,"legitimate late sample clears warning")
        }
        later(3.0) {
            check(twice.motionHint=="未收到动作数据，请检查动作权限","second motion start times out on its own timer")
            check(lateData.motionHint==nil && lateFailure.motionHint==nil,"no stale alerts on fresh active starts")
            print("Model failures",failures,"in 8 concurrent cases. Real Dispatch timers, fake devices. No iPhone.")
            exit(failures==0 ? 0:2)
        }
        dispatchMain()
    }
}
