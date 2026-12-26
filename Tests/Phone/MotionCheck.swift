import Foundation
import Network

// Explicitly test-only. Production invitations do not accept localhost.
extension NativeInvite {
    init?(loopback: String) {
        let pieces = loopback.split(separator:"|")
        guard pieces.count == 4, pieces[0] == "ALTITUDE1", pieces[1] == "127.0.0.1",
              let n = UInt16(pieces[2]), let port = NWEndpoint.Port(rawValue:n),
              LinkTransport.validHex(pieces[3], length:64) else { return nil }
        self.ip = .loopback
        self.port = port
        self.key = String(pieces[3])
    }
}

@main final class MotionCheck {
    static var host = PhoneServer(queue:.main,motion:true,screen:.menu,sport:0)
    static var pad = MotionSession()
    static var angle=0.0, pitch=0.0, side=1.0
    static var feeding=true
    static let strict = CommandLine.arguments.contains("--strict")
    static let diagnostic = CommandLine.arguments.contains("--timing")
    static var timer = DispatchSource.makeTimerSource(flags:strict ? [.strict] : [], queue:.main)
    static var lastSource = -Double.infinity
    static var frames:[ReceivedSample]=[]
    static var current: Double { PadClock.now }
    static let start=PadClock.now
    static func log(_ msg:String) { print(String(format:"%.3f",current-start),msg);fflush(stdout) }
    static func require(_ ok:Bool,_ msg:String) {
        if !ok {
            log("FAIL \(msg) flags=\(host.gate.flags) phase=\(pad.phase) problem=\(host.gate.problem) axes=\(host.gate.axes) angles=\(angle),\(pitch),\(side) lastRawAgeMs=\((current-host.gate.lastRaw)*1000)")
            exit(2)
        }
    }
    static func wait(_ ms:Int) async { try? await Task.sleep(nanoseconds:UInt64(ms)*1_000_000) }
    @MainActor
    static func until(_ name:String, seconds:Double=2.5, _ test:()->Bool) async {
        let at=current
        while !test() && current-at<seconds {await wait(3)}
        require(test(),name)
    }
    static func gravity(_ t:Double,_ roll:Double,_ elevation:Double,_ sign:Double) -> MotionSample {
        let a=roll * .pi/180, p=elevation * .pi/180
        return MotionSample(stampMicros:Int(t*1e6),x:-sign*cos(a)*cos(p),y:-sign*sin(a)*cos(p),z:sin(p))
    }
    static func sample() {
        guard feeding else { return }
        let t=current
        if diagnostic && t-start<0.80 { log("send timer gap=\((t-lastSource)*1000)ms last raw age=\((t-host.gate.lastRaw)*1000)ms serial=\(host.gate.serial) x=\(angle) y=\(pitch)") }
        lastSource=t
        pad.update(gravity:gravity(current,angle,pitch,side))
    }
    @MainActor static func recenter() async {
        angle=0;pitch=0
        await wait(125)
        pad.tap(8)
        await until("fresh calibration") { pad.display.centered && !pad.display.lost }
        require(host.gate.take(current)==8,"calibration edge")
        require(host.gate.axes.neutral,"neutral at calibration")
    }

    @MainActor static func run() async {
        let short = CommandLine.arguments.contains("--quick")
        log("SYNTH sensor strict=\(strict) QoS=\(qos_class_self().rawValue)")
        let duration = CommandLine.arguments.contains("--long") ? 1800 : (short ? 3 : 120)
        let rate = 60
        host.start(on: LocalAddress(ip:.loopback,mask:[255,0,0,0]))
        await until("QR ready") { host.qr != nil }
        guard let qr=host.qr, let payload=Scanner.read(qr), let invitation = NativeInvite(loopback: payload) else { log("FAIL native QR read");exit(3) }
        require(NativeInvite(payload)==nil, "production scanner rejects localhost")
        require(NativeInvite("ALTITUDE1|8.8.8.8|8400|"+LinkTransport.secret())==nil,"public IP rejected")
        require(NativeInvite("ALTITUDE1|192.168.0.12|8400|"+LinkTransport.secret()) != nil,"private IP accepted")
        host.gate.onSample = { if diagnostic && $0.raw && current-start<0.8 { log("raw \($0.frame.x),\($0.frame.y),\($0.frame.z) -> \($0.axes.steer),\($0.axes.pitch)") } }
        let pair=current
        pad.start(invitation)
        timer.setEventHandler { sample() }
        timer.schedule(deadline: .now(), repeating: .nanoseconds(1_000_000_000/rate), leeway: .microseconds(250))
        timer.resume()
        await until("connect via actual TLS") { pad.phase == .online && host.gate.online }
        await recenter()
        log("PASS native-exact client loopback secure connect and center \(Int((current-pair)*1000))ms including 125ms test wait. Synthetic gravity, not iPhone.")
        host.setState(.play,sport:0)
        await wait(100)
        for s in [1.0,-1.0] {
            if s<0 {
                host.setState(.menu,sport:3)
                side=s;await wait(95);await recenter()
                host.setState(.play,sport:3);await wait(100)
            }
            for a in [30.0,-30,0] {
                angle=a;pitch=0;await wait(80)
                let x=host.gate.axes.steer
                let y=host.gate.axes.pitch
                require(a==0 ? x==0 : x*a>16,"correct turn direction")
                require(y==0,"no pitch when turning")
                pitch=14;await wait(80)
                require(abs(x-host.gate.axes.steer)<0.002,"pitch crosstalk")
                require(host.gate.axes.pitch>0.52,"pitch up")
                pitch = -14;await wait(80)
                require(host.gate.axes.pitch < -0.52,"pitch down")
            }
            pitch=0
        }
        host.gate.onSample=nil
        log("PASS both landscape orientations, independent axes and return to center")
        for _ in 0..<20 {
            pad.pedal(1,pressed:true);await until("gas down"){host.gate.axes.throttle==1}
            pad.pedal(2,pressed:true);await until("both down"){host.gate.axes.brake==1&&host.gate.axes.throttle==1}
            pad.pedal(1,pressed:false);pad.pedal(2,pressed:false)
            await until("both released"){host.gate.axes.neutral}
        }
        log("PASS 20 native press/release pairs")
        for i in 0..<10 {
            pad.pedal(1,pressed:true)
            await until("held before change"){host.gate.axes.throttle==1}
            let sport=i%5
            host.setState(.menu,sport:sport)
            require(host.gate.axes.neutral && !host.gate.calibrated,"clear on change")
            await until("phone sees switch"){pad.display.sport==sport && !pad.display.centered}
            await recenter()
            host.setState(.play,sport:sport)
            await until("ready again"){pad.display.live}
            await wait(50)
            require(host.gate.axes.neutral,"no stale inputs")
        }
        log("PASS 10 sport changes on one secure connection")
        for i in 0..<3 {
            pad.pedal(1,pressed:true)
            await until("press before fault"){host.gate.axes.throttle==1}
            let fired=current
            if i==0 {feeding=false}
            else {pad.suspend()}
            await until("cleared in 500ms",seconds:0.49){host.gate.lost&&host.gate.axes.neutral}
            let elapsed=Int((current-fired)*1000)
            host.setState(.lost,sport:4)
            if i==0 { feeding=true } else { pad.resume() }
            await until("regain") { pad.phase == .online && host.gate.online && pad.display.lost }
            await wait(90)
            require(host.gate.lost && host.gate.axes.neutral && !host.gate.calibrated,"stays lost on reconnect")
            pad.tap(3);await wait(80)
            require(host.gate.take(current)==0,"ignore resume without calibration")
            await recenter()
            await wait(100)
            pad.tap(3);await wait(30)
            require(host.gate.take(current)==3,"explicit continue")
            host.setState(.play,sport:4)
            await until("screen play"){pad.display.live}
            await wait(90)
            log("PASS fault \(i == 0 ? "sensor silence":"app suspension") \(elapsed) ms to observe neutral+lost, no spontaneous resume")
        }
        frames.reserveCapacity((duration+2)*rate)
        host.gate.onSample = { if $0.raw { frames.append($0) } }
        let began=current
        while current-began<Double(duration) {
            let elapsed=current-began
            angle=31*sin(elapsed*2.75);pitch=13*sin(elapsed*1.59)
            await wait(6)
        }
        host.gate.onSample=nil
        var intervals=[Double](), rtt=[Double]()
        var countLong=0, discontinuities=0
        for i in frames.indices {
            let s=frames[i]
            rtt.append(s.rttMs)
            if i>0 {
                let delta=(s.received-frames[i-1].received)*1000
                intervals.append(delta)
                if delta>100 { log("GAP >100ms \(delta) ms at \(s.received-began)s");countLong+=1 }
                if s.connection != frames[i-1].connection || s.frame.seq != frames[i-1].frame.seq+1 || s.flags != 3 { discontinuities+=1 }
            }
        }
        require(!intervals.isEmpty,"intervals captured")
        func stats(_ items:[Double]) -> String {
            let ordered=items.sorted()
            func q(_ value:Double)->Double{ordered[max(0,Int(ceil(value*Double(items.count)))-1)]}
            return String(format:"p50=%.3f p95=%.3f p99=%.3f max=%.3f ms",q(0.50),q(0.95),q(0.99),q(1))
        }
        log("SIMULATED \(duration)s at requested \(rate) Hz. Rx n=\(frames.count) \(stats(intervals)), gaps>100ms=\(countLong), discontinuities=\(discontinuities)")
        log("Last echoed challenge elapsed (includes client scheduling, not hand-to-screen): \(stats(rtt))")
        var csv = "index,connection,receive_ms,seq,sample_us,raw,motion,echo_ms,x,y,z,steer,pitch,throttle,brake,action,screen,sport,flags,sensitivity\n"
        for (i,s) in frames.enumerated() {
            let f = s.frame, a = s.axes
            csv += "\(i+1),\(s.connection),\((s.received-began)*1000),\(f.seq),\(f.stampMicros),1,1,\(s.rttMs),\(f.x),\(f.y),\(f.z),\(a.steer),\(a.pitch),\(a.throttle),\(a.brake),\(s.code),\(s.screen.rawValue),\(s.sport),\(s.flags),\(f.sensitivity)\n"
        }
        let dest=ProcessInfo.processInfo.environment["SERIES"] ?? "sample"
        let path="Evidence/Phone/\(dest)-loopback-synthetic.csv"
        require(!FileManager.default.fileExists(atPath:path),"choose a fresh SERIES")
        try! csv.write(toFile:path,atomically:true,encoding:.utf8)
        require(host.gate.online && host.gate.calibrated && !host.gate.lost,"connected throughout final sample")
        pad.stop();host.stop();timer.cancel()
        log("PASS simulation finished. No device, movement latency or Wi-Fi result inferred.")
        exit(0)
    }
    static func main(){Task { @MainActor in await run() };dispatchMain()}
}
