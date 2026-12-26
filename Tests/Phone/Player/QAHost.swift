// Local test-only build. A fixed finite state machine with no peer, screen, code,
// IPC, clipboard, listener, credentials, graphics, filesystem writer or key events.
import Foundation

enum PadClock {
    static var now: Double { ProcessInfo.processInfo.systemUptime }
}
final class QAHost {
    let queue: DispatchQueue
    let gate: InputGate
    var secondsLeft: Double {0}
    var flags: Int {gate.flags}
    private var timer: DispatchSourceTimer?
    private enum Step {case find,openMap,chooseFull,showFull,afterFull,chooseShort,afterShort,center,go,awaitGo,play,pause,change,offline,returning,advance,finish,idle,waitForFocus,waitForEnter}
    private var step:Step = .find
    private var since = 0.0
    private var startTime=0.0
    private var seq=0
    private var lastKey = -Double.infinity
    private var previousStamp=0
    private var target=0, changes=0
    private var interruption=false
    private var lastPoll=0.0,lastTick=0.0
    private var pauseDelivered=false,hasFocused=false
    private var sentChoice=false
    private let focusTest:Bool
    private let mask:Int
    private var wantsLong:Bool { target<5 && mask & (1<<target) != 0 }
    private var didStart=false
    private var forceStop=false
    init(queue:DispatchQueue,motion:Bool,screen:PlayScreen,sport:Int,
         args:[String]=ProcessInfo.processInfo.arguments) {
        focusTest=args.contains("-altPadManualFocus")
        mask=args.firstIndex(of:"-altPadRouteMask").flatMap { i in
            i+1<args.count ? Int(args[i+1]) : nil
        } ?? 0
        self.queue=queue
        self.gate=InputGate(motion:motion,screen:screen,sport:sport)
    }
    static func permitted(_ mode:Int32,_ screen:Int32,args:[String],app:String,identifier:String)->Bool {
        func single(_ flag:String)->String? {
            guard args.filter({$0==flag}).count==1,let i=args.firstIndex(of:flag),i+1<args.count else{return nil}
            return args[i+1]
        }
        let batch=args.contains("-batchmode")
        if batch {
            guard args.filter({$0=="-batchmode"}).count==1, single("-altPadRouteMask")=="31",
                  single("-altTell")=="0",!args.contains("-altPadManualFocus"),
                  !args.contains("-altShots"),!args.contains("-altMovie") else {return false}
        }
        guard mode==2,screen==0,identifier=="local.zheyun.altitude.padqa",
              single("-altGuest")=="1",single("-altRecord")=="1",single("-altPadQA")=="1",
              single("-altTell")==((batch) ? "0":"1"),!args.contains("-altRun"),let out=single("-altOut"),
              let value=single("-altPadRouteMask"),let mask=Int(value),(1...31).contains(mask),String(mask)==value,
              args.filter({$0=="-altPadManualFocus"}).count<=1 else{return false}
        let dir=URL(fileURLWithPath:app).deletingLastPathComponent()
        let tag=dir.lastPathComponent
        guard app.hasSuffix("/ALTITUDE.app"),tag.hasPrefix("player-"),
              tag.range(of:"^player-[a-zA-Z0-9-]+$",options:.regularExpression) != nil,
              dir.deletingLastPathComponent().path.hasSuffix("/.work/Phone") else{return false}
        let project=dir.deletingLastPathComponent().deletingLastPathComponent().deletingLastPathComponent()
        let proof=project.appendingPathComponent("Evidence/Phone/"+tag+"-synthetic")
        return out==proof.path && proof.resolvingSymlinksInPath().path==out
    }
    static func permitted(_ mode:Int32,_ screen:Int32)->Bool {
        permitted(mode,screen,args:ProcessInfo.processInfo.arguments,app:Bundle.main.bundlePath,identifier:Bundle.main.bundleIdentifier ?? "")
    }
    func start() {
        guard !didStart else{return}
        didStart=true
        let now=PadClock.now
        begin(now)
        if forceStop {return}
        let task=DispatchSource.makeTimerSource(queue:queue)
        task.setEventHandler { [weak self] in self?.tick(PadClock.now) }
        task.schedule(deadline:.now(),repeating:.nanoseconds(16_666_667),leeway:.milliseconds(1))
        timer=task
        task.resume()
    }
    func begin(_ now:Double) {
        startTime=now
        since=now
        lastPoll=now
        lastTick=now
        guard mask>0, mask & gate.routeMask == mask,gate.selectedRoutes==0 else { stop();return }
        gate.attach(now,negotiated:true,length:true,wing:true,route:true)
    }
    private func transition(_ next:Step,at now:Double){
        since=now;step=next;sentChoice=false
    }
    // A source test may stall during terrain replacement. Hold only neutral
    // frames until the host polls again. A real unplanned pause never gets
    // an automated continue. The operator must return to the game and Enter.
    func polled(_ now:Double){
        if now-lastPoll>0.13 {since=now}
        lastPoll=now
    }
    func consumed(_ action:Int,at now:Double) {
        switch (step,action) {
        case (.openMap,7):transition(.chooseFull,at:now)
        case (.chooseFull,11):transition(.showFull,at:now)
        case (.showFull,7):transition(.afterFull,at:now)
        case (.chooseShort,11):transition(.afterShort,at:now)
        case (.go,3):transition(.awaitGo,at:now)
        case (.pause,4):pauseDelivered=true
        default:break
        }
    }
    func stop() {
        timer?.cancel()
        timer=nil
        gate.detach()
        forceStop=true
    }
    func setState(_ next:PlayScreen,sport:Int) {
        if gate.screen.live && next == .pause {
            if !pauseDelivered {transition(.waitForEnter,at:lastTick)}
            pauseDelivered=false
        }
        gate.setState(next,sport:sport)
    }
    func tick(_ now:Double) {
        if forceStop {return}
        lastTick=now
        let elapsed=now-since
        if now-startTime>240 {stop();return}
        func to(_ next:Step) {transition(next,at:now)}
        if step == .offline {
            // The fixed Player captures one image at 680ms in each state.
            // Reconnect before that image and remain uncalibrated for 2s.
            if elapsed>0.42 && gate.screen == .lost {
                gate.attach(now,negotiated:true,length:true,wing:true,route:true)
                to(.center)
            }
            return
        }
        guard gate.online else{stop();return}
        let reply=gate.heartbeat(now).split(separator:"|")
        guard reply.count==12,let route=Int(reply[11]) else {stop();return}
        // Never proceed unless Mac acknowledges a submitted length. If a
        // player loads the wrong course the synthetic run must fail closed.
        if now-lastPoll<0.13 && elapsed>0.27 {
            let chosen=target<5 ? (wantsLong ? 2:1) : 0
            switch step {
            case .showFull,.afterFull,.go,.awaitGo,.play,.pause:
                if gate.sport != target || route != chosen { stop();return }
            case .afterShort:
                if gate.sport != target || route != 1 { stop();return }
            default:break
            }
        }
        seq+=1
        var turn=0.0,pitch=0.0,keys=0,event=0
        func tap(_ code:Int,_ gap:Double=0.32) {
            if now-lastKey>gap {event=code;lastKey=now}
        }
        func once(_ code:Int){
            if !sentChoice && now-lastKey>0.20 {tap(code,0.20);sentChoice=true}
        }
        if now-lastPoll<0.13 {
        switch step {
        case .find:
            if gate.screen == .menu && elapsed>0.55 {
                if gate.sport != target {tap(2,0.75)}
                else if wantsLong {
                    if !gate.calibrated {tap(8)} else {to(target==0 ? .openMap : .chooseFull)}
                } else {to(.center)}
            }
        case .openMap:
            if elapsed>0.36 {once(7)}
        case .chooseFull:
            if elapsed>0.30 {once(11)}
        case .showFull:
            if elapsed>1.60 && !gate.calibrated {once(7)}
        case .afterFull:
            if elapsed>1.15 {to(.center)}
        case .chooseShort:
            if elapsed>0.42 {once(11)}
        case .afterShort:
            if elapsed>1.05 && !gate.calibrated {
                target+=1;changes=0;to(.advance)
            }
        case .center:
            let waitForCenter=(target==0 && gate.screen == .lost && changes==1 && interruption) ? 2.0 : 0.28
            if elapsed>waitForCenter && !gate.calibrated {tap(8)}
            if gate.calibrated && !gate.lost {to(.go)}
        case .go:
            if gate.screen == .play {to(.play)}
            else if gate.screen != .countdown && elapsed>(target==0 && gate.screen == .lost ? 1.1:0.24) {tap(3)}
        case .awaitGo:
            if gate.screen == .play {
                if focusTest && !hasFocused && target==0 {to(.waitForFocus)}
                else {to(.play)}
            }
        case .waitForFocus:
            // Operator now moves focus away once. No synthetic start signal.
            break
        case .waitForEnter:
            if gate.screen.live {
                hasFocused=true
                to(.awaitGo)
            }
        case .play:
            guard gate.screen == .play else {break}
            if elapsed<0.30 {break}
            if elapsed<1.0 {
                keys=1
                turn=elapsed<0.65 ? 0.55:-0.55
                pitch=elapsed<0.65 ? -0.45:0.45
            } else if elapsed<1.32 {keys=2}
            if target==0 && changes==1 && !interruption && elapsed>0.93 {
                interruption=true
                gate.detach()
                to(.offline)
                return
            }
            if elapsed>1.55 && now-lastKey>0.35 {tap(4);to(.pause)}
        case .pause:
            if gate.screen == .pause && elapsed>(target==0 ? 1.1 : 0.27) {
                if changes<2 {to(.change)}
                else {to(.returning)}
            } else if gate.screen == .play && elapsed>0.8 {tap(4)}
        case .change:
            if gate.screen == .pause && elapsed>0.15 {
                if gate.selectInput(!gate.motion,challenge:gate.serial,now:now) {
                    changes+=1
                    to(.center)
                }
                return
            }
        case .returning:
            if gate.screen == .pause && elapsed>0.2 {tap(7)}
            if gate.screen == .menu {
                if wantsLong {to(.chooseShort)}
                else {target+=1;changes=0;to(.advance)}
            }
        case .advance:
            if gate.screen == .menu && elapsed>0.40 {
                if gate.sport != target {tap(2,0.80)}
                else if target==5 {to(.finish)}
                else {to(.find)}
            }
        case .finish:
            if elapsed>0.42 && !gate.calibrated {tap(8)}
            if gate.calibrated {to(.idle)}
        case .offline,.idle:
            break
        }
        }
        let a=turn*40*Double.pi/180,b=(pitch*22-35)*Double.pi/180
        let x=gate.motion ? -cos(a)*cos(b):turn
        let y=gate.motion ? -sin(a)*cos(b):pitch
        let z=gate.motion ? sin(b):0
        let stamp=max(Int(now*1e6),previousStamp+1)
        previousStamp=stamp
        let body="p|\(gate.serial)|\(seq)|\(stamp)|\(x)|\(y)|\(z)|\(keys)|\(event)|100"
        guard let f=PadFrame(body),gate.accept(f,now:now) else{stop();return}
    }
}
