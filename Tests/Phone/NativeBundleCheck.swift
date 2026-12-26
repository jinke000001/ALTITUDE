import Foundation

/// Exercises the exact signed Mach-O bundle in Assets and the iOS transport on the
/// same Mac over the selected private interface. Inputs are explicitly synthetic.
@main final class NativeBundleCheck {
    static let api = Plugin()
    static let pad = MotionSession()
    static var t:Double { ProcessInfo.processInfo.systemUptime }
    static var origin = 0.0
    static var roll = 0.0
    static var elevation = -34.0
    static var side = 1.0
    static var feed = true
    static var active = false
    static var duration = 12
    // Stress a single session across the five sports and two labs. The older
    // rally/axis-only sequence remains available for exact prior comparisons.
    static let multi = CommandLine.arguments.contains("--multi")
    static let sports = [0,1,2,3,4,0,6,5,4,3,0]
    static let gains = [100,80,125,100,80,125,100,80,125,80,100]
    static var since = Double.infinity
    static var priorTime = 0.0
    static var worstSourceGap = 0.0
    static var timerEvent = 0.0, lastDrain = 0.0, lastReceiveTick = 0.0
    static var lastDrainEnd = 0.0
    static var baselineQOS:UInt32 { qos_class_self().rawValue }
    static let timer = DispatchSource.makeTimerSource(flags:[.strict],queue:.main)
    static var rows=[Double](repeating:0,count:20*64)
    static var totalRows=0,missingRows=0,rawCount=0,trackingLoss=0,downCount=0,upCount=0
    static var lastRaw = -Double.infinity
    static var lastCaptureIndex = 0
    static var lastConnection = 0
    static var intervals=[Double]()
    static var echoes=[Double]()
    static var gotGas=false
    static var held=0
    static var series=ProcessInfo.processInfo.environment["SERIES"] ?? "bundle"
    static var rawFile:FileHandle?
    static var quiet=SoakClock()
    static var seenLive=false

    static func log(_ msg:String) { print(String(format:"%9.3f",t-origin),msg);fflush(stdout) }
    // Wall time is an external reference only. Use uptime for comparisons.
    static func anchor(_ label:String,_ mark:Double) {
        let before=t
        let wall=Date().timeIntervalSince1970
        let after=t
        log(String(format:"ANCHOR %@ mark_s=%.9f before_s=%.9f unix_s=%.6f after_s=%.9f",label,mark,before,wall,after))
    }
    static func require(_ ok:Bool,_ msg:String){
        if !ok {
            log("FAIL \(msg), hostFlags=\(api.flags), client=\(pad.phase), state=\(pad.display.screen), issue=\(pad.display.issue)")
            rawFile?.closeFile();pad.stop();api.close();exit(2)
        }
    }
    static func wait(_ ms:Int) async {try? await Task.sleep(nanoseconds: UInt64(ms)*1_000_000)}
    @MainActor static func until(_ label:String,limit:Double=3.0,_ predicate:()->Bool) async {
        let at=t
        while !predicate() {
            require(t-at<limit,label)
            await wait(4)
        }
    }
    static func source() {
        let now=t
        if active && timerEvent>0 && now-timerEvent>0.060 {
            log(String(format:"TIMER gap %.3f ms, main QoS=%d, since prior drain %.1f ms", (now-timerEvent)*1000,baselineQOS,(now-lastDrainEnd)*1000))
        }
        timerEvent=now
        guard feed, pad.phase == .online else { return }
        if active {
            let dt=now-since
            if priorTime>0 { worstSourceGap=max(worstSourceGap,(now-priorTime)*1000) }
            priorTime=now
            let rest = duration>=150 && (dt < SoakClock.edgeSeconds || dt>Double(duration)-SoakClock.edgeSeconds)
            roll = rest ? sin(dt*0.4)*0.58 : 30*sin(dt*2.05)
            elevation = -34 + (rest ? 0.55 : 13)*cos(dt*1.72)
            let wanted = rest ? 0 : dt.truncatingRemainder(dividingBy:6)<3.5 ? 1 : dt.truncatingRemainder(dividingBy:6)<4.6 ? 2 : 0
            if wanted != held {
                if held != 0 { pad.pedal(held,pressed:false) }
                if wanted != 0 { pad.pedal(wanted,pressed:true) }
                held=wanted
            }
        }
        let a=roll * .pi/180, b=elevation * .pi/180
        pad.update(gravity:MotionSample(stampMicros:Int(now*1e6),
              x:-side*cos(a)*cos(b),y:-side*sin(a)*cos(b),z:sin(b)))
    }
    static func clearHands() {
        active = false;roll=0;elevation = -34;priorTime=0
        pad.pedal(1,pressed:false);pad.pedal(2,pressed:false);held=0
    }
    @MainActor static func center() async {
        clearHands()
        await wait(130)
        pad.tap(8)
        await until("center ack"){api.flags==3 && pad.display.centered && !pad.display.lost}
        require(api.take()==8,"one center edge")
        require(api.values[0...3].allSatisfy{$0==0},"center is neutral")
    }
    @MainActor static func pair(_ n:Int,record:Bool) async {
        let at=t
        api.open(1,0,0)
        await until("invite available"){api.flags != 0}
        require(api.flags==8,"QR is the only active status")
        guard let code=api.decode(),let invite=NativeInvite(code) else {require(false,"scanner couldn't decode private invitation");return}
        if record {beginCapture()}
        pad.start(invite)
        await until("connect"){api.flags==1 && pad.phase == .online}
        require(api.qr(nil,0)==0,"one-use QR consumed")
        await center()
        log("SIM pair \(n) \(Int((t-at)*1000)) ms including 130 ms neutral wait. Not camera/Wi-Fi.")
    }
    static func beginCapture(){
        let path="Evidence/Phone/\(series)-native-synthetic.csv"
        require(!FileManager.default.fileExists(atPath:path),"choose a fresh SERIES (no overwrite)")
        let header="index,connection,receive_ms,seq,sample_us,raw,motion,echo_ms,x,y,z,steer,pitch,throttle,brake,action,screen,sport,flags,sensitivity\n"
        require(FileManager.default.createFile(atPath:path,contents:Data(header.utf8)),"write capture")
        rawFile=FileHandle(forWritingAtPath:path)
        rawFile?.seekToEndOfFile()
        let before=t
        api.capture(1)
        let after=t
        log(String(format:"CAPTURE uptime_before_s=%.9f uptime_after_s=%.9f",before,after))
    }
    static func drain() {
        let at=t
        if lastDrain>0 && at-lastDrain>0.105 && active {
            log(String(format:"POLL gap %.3f ms, timer age %.1f ms", (at-lastDrain)*1000,(at-timerEvent)*1000))
        }
        lastDrain=at
        defer {
            lastDrainEnd=t
            if lastDrainEnd-at>0.025 {
                log(String(format:"DRAIN slow %.3f ms",(lastDrainEnd-at)*1000))
            }
        }
        var fragment = ""
        while true {
            let count=Int(api.samples(&rows,Int32(20*64)))
            for i in 0..<count {
                let k=i*20
                let ix=Int(rows[k])
                if ix != lastCaptureIndex+1 {missingRows+=ix-lastCaptureIndex-1}
                lastCaptureIndex=ix
                let id=Int(rows[k+1])
                if lastConnection != 0 && lastConnection != id {trackingLoss+=1}
                lastConnection=id
                let rx=rows[k+2]
                lastReceiveTick=rx
                if rows[k+5]==1 {
                    rawCount+=1
                    if lastRaw.isFinite {
                        intervals.append(rx-lastRaw)
                        if rx-lastRaw>100 {log("GAP >100 ms index=\(ix), gap=\(rx-lastRaw) ms")}
                    }
                    lastRaw=rx
                    if rows[k+7]>=0 {echoes.append(rows[k+7])}
                    if duration>=150 && rows[k+16]==2 && rows[k+18]==3 {
                        quiet.observe(stampMicros:rows[k+4],activeStart:since,duration:duration,
                                      x:rows[k+11],y:rows[k+12],held:rows[k+13]>0 || rows[k+14]>0)
                    }
                }
                if rows[k+13]==1 && !gotGas {downCount+=1;gotGas=true}
                if rows[k+13]==0 && gotGas {upCount+=1;gotGas=false}
                if Int(rows[k+18]) & 4 != 0 {trackingLoss+=1}
                for j in 0..<20 {
                    if j != 0 {fragment.append(",")}
                    let v=rows[k+j]
                    if v == v.rounded(), abs(v) < 9e15 {fragment += String(Int(v))}
                    else {fragment += String(v)}
                }
                fragment.append("\n")
                totalRows+=1
            }
            if count<64 {break}
        }
        if !fragment.isEmpty {rawFile?.write(Data(fragment.utf8))}
    }

    @MainActor static func change(_ number:Int) async {
        clearHands()
        let sport=multi ? sports[number] : (number%2==0 ? 0 : 5)
        api.state(0,Int32(sport))
        await until("switch \(number) clears calibration") {api.flags==1 && pad.display.sport==sport && !pad.display.centered}
        require(api.values[0...3].allSatisfy{$0==0},"switch clears old keys")
        side = multi ? (number%2==0 ? 1 : -1) : (sport==0 ? 1 : -1)
        if multi {pad.sensitivity=gains[number]}
        await center()
        await wait(92)
        pad.tap(3)
        await until("start signal after calibration"){api.take()==3}
        api.state(2,Int32(sport))
        await until("play after switch"){pad.display.live}
        await wait(40)
        require(api.flags==3 && api.values[0...3].allSatisfy{$0==0},"fresh session after switch")
        active=true
        log("SIM change \(number), sport \(sport), same connection, sensitivity \(pad.sensitivity), grip side \(Int(side))")
    }
    @MainActor static func fault(_ i:Int) async {
        await wait(80)
        roll=22
        pad.pedal(1,pressed:true)
        await until("pressed pre-fault"){api.flags==3 && api.values[2]==1 && api.values[0]>0.3}
        let at=t
        let kind=i%3
        if kind == 0 { feed=false }
        else if kind == 1 { pad.suspend() }
        else {
            // Block only the simulated phone's UI thread. The plug-in runs on
            // a separate serial queue, just as it does for Unity.
            usleep(360000)
        }
        await until("fault neutral",limit:0.48){api.flags & 4 != 0 && api.values[0...3].allSatisfy{$0==0}}
        let elapsed=(t-at)*1000
        require(elapsed<500,"fault took too long")
        api.state(5,0)
        roll=0
        if kind==0 {feed=true}
        if kind==1 {pad.resume()}
        await until("reconnect without new QR"){api.flags==5 && pad.display.lost}
        await wait(85)
        require(api.flags==5 && api.values[0...3].allSatisfy{$0==0},"still neutral before explicit action")
        await center()
        await wait(100)
        pad.tap(3)
        await until("explicit resume"){api.take()==3}
        api.state(2,0)
        await until("resumed"){pad.display.live}
        log("SIM fault \(i+1) / \(["sensor gap","suspend","360ms phone event-loop pause"][kind]) -> neutral observed \(Int(elapsed)) ms")
    }
    static func describe(_ a:[Double])->String {
        let sorted=a.sorted()
        if sorted.isEmpty{return "unavailable"}
        func q(_ p:Double)->Double{ sorted[max(0,Int(ceil(Double(sorted.count)*p))-1)] }
        return String(format:"p50=%.3f p95=%.3f p99=%.3f max=%.3f ms",q(0.5),q(0.95),q(0.99),q(1))
    }
    @MainActor static func run() async{
        origin=t
        anchor("begin",origin)
        duration=CommandLine.arguments.contains("--soak") ? 1800 : (CommandLine.arguments.contains("--two") ? 120 : 12)
        let rounds = duration==1800 || CommandLine.arguments.contains("--pairings") ? 10 : 1
        log("TEST ONLY. Same-host private-address native client, actual C ABI and encrypted transport; simulated gravity and touch, no iPhone.")
        log("Timer QoS=\(baselineQOS) strict 60 Hz. Producer and sink on same Mac.")
        timer.setEventHandler{source()}
        timer.schedule(deadline:.now(), repeating:.nanoseconds(16_666_667), leeway:.microseconds(250))
        timer.resume()
        for i in 1...rounds {
            await pair(i,record:multi && i==rounds)
            if i<rounds {
                pad.stop();api.close();await wait(80)
                require(api.flags==0,"closed after pair")
            }
        }
        api.state(2,0)
        await until("first play"){pad.display.live}
        await wait(120)
        since=t
        anchor("active",since)
        if !multi {beginCapture()}
        active=true
        var switches=0
        let spacing=duration>150 ? Double(duration-120)/11 : Double(duration)/11
        let initial=duration>150 ? 60.0 : 0
        while t-since<Double(duration) {
            await wait(50)
            drain()
            if api.flags != 3 || pad.phase != .online {
                log(String(format:"LOSS age=%.2f ms echo=%.2f ms sourceAgo=%.2f ms lastRx=%.2f ms duration=%.2f ms",
                     api.values[4],api.values[5],(t-priorTime)*1000,lastReceiveTick,(t-since)*1000))
                require(false,"lost outside injected faults")
            }
            if switches<10 && t-since>=initial+spacing*Double(switches+1) {
                switches+=1
                await change(switches)
                lastDrain=t
            }
        }
        anchor("end",t)
        clearHands()
        await wait(90)
        drain()
        api.capture(0)
        rawFile?.closeFile();rawFile=nil
        log("SIM elapsed=\(t-since)s raw=\(rawCount), rows=\(totalRows), missingRows=\(missingRows), disconnectsOrLostSamples=\(trackingLoss), gasDown=\(downCount), gasUp=\(upCount), switch=\(switches)")
        log("SIM intervals "+describe(intervals)+" count>100ms=\(intervals.filter{$0>100}.count), worst synthetic source gap=\(worstSourceGap) ms")
        log("SIM last challenge echo incl. scheduling. Not hand-to-screen. "+describe(echoes))
        if duration>=150 {
            log("SIM source clock, first quiet interval "+quiet.start.summary)
            log("SIM source clock, last quiet interval "+quiet.end.summary)
            require(quiet.start.passed && quiet.end.passed,"neutral over two full minute windows")
        }
        require(trackingLoss==0 && missingRows==0 && downCount==upCount && switches==10,"soak integrity")
        for i in 0..<9 { await fault(i) }
        pad.stop();api.close();timer.cancel()
        require(api.flags==0 && api.qr(nil,0)==0,"clean shutdown")
        anchor("stop",t)
        log("PASS native synthetic regression only. iPhone, actual movement response, Wi-Fi and user comfort remain unverified.")
        exit(0)
    }
    static func main(){Task { @MainActor in await run() };dispatchMain()}
}
