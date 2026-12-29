import Foundation

/// Offline receiver replay. Regenerate fresh beats and rebuild the delivered
/// button mask, since packets that failed authentication and suppressed keys
/// never enter a trace. Never expose a network listener or execute a command.
@main final class Replay {
    static var row = 0, passed = 0, skipped = 0, events = 0, segments = 0
    static var previousIndex = 0, previousConnection = 0, last = -1.0
    static var game: InputGate?
    static var needsCenter = false
    static var expectedEvent = 0, actualEvent = -1
    static var expectedFlags = 0, actualFlags = -1
    static var expectedAxes = Axes(), actualAxes = Axes()

    static func require(_ ok:Bool,_ label:String) {
        if !ok { print("FAIL row \(row) · \(label)");exit(2) }
    }
    static func consume(_ values:[Double]) {
        func column(_ i:Int)->Int {
            let v=values[i]
            require(v==v.rounded() && abs(v)<9.1e15, "invalid numeric field")
            return Int(v)
        }
        let ix=column(0), id=column(1), at=values[2]/1000.0
        let motion=column(6)==1
        guard let screen=PlayScreen(rawValue:column(16)) else {require(false,"invalid screen");return}
        let sport=column(17)
        expectedEvent=column(15)
        expectedFlags=column(18)
        expectedAxes=Axes(steer:values[11],pitch:values[12],throttle:values[13],brake:values[14])
        if ix==1 || game==nil {
            segments+=1
            previousConnection=id
            previousIndex=0
            last = -1
            needsCenter = expectedFlags==3 && expectedEvent != 8
            game=InputGate(motion:motion,screen:screen,sport:sport)
            game!.allowSwitch=motion
            game!.routeMask=31
            game!.attach(at,negotiated:motion,length:true,wing:true)
        }
        let g=game!
        require(ix==previousIndex+1 && at>=last && id>=previousConnection ,"missing rows or mixed sessions")
        previousIndex=ix
        last=at
        if id != previousConnection {
            g.detach()
            g.attach(at,negotiated:g.allowSwitch,length:true,wing:true)
            previousConnection=id
            needsCenter=false
        }
        g.setState(screen,sport:sport)
        if motion != g.motion {
            _=g.heartbeat(at)
            require(expectedFlags != 3 && expectedAxes.neutral,"a mode change requires a released sample")
            require(g.selectInput(motion,challenge:g.serial,now:at),"mode change during active play")
        }
        if needsCenter && expectedEvent != 8 {
            skipped+=1
            return
        }
        needsCenter=false
        _=g.heartbeat(at)
        let key=column(13)+2*column(14)
        let sense=Int((values[19]*100).rounded())
        let kind=expectedEvent==12 ? "v\(sport)" : "p"
        let line="\(kind)|\(g.serial)|\(column(3))|\(column(4))|\(values[8])|\(values[9])|\(values[10])|\(key)|\(expectedEvent)|\(sense)"
        guard let f=PadFrame(line) else {require(false,"invalid sample");return}
        require(g.accept(f,now:at),"frame rejected")
        actualEvent=g.take(at)
        actualFlags=g.flags
        actualAxes=g.axes
        require(actualEvent==expectedEvent,"recorded action \(expectedEvent), replay \(actualEvent)")
        require(actualFlags==expectedFlags,"recorded state \(expectedFlags), replay \(actualFlags)")
        require(abs(actualAxes.steer-expectedAxes.steer)<1e-8 && abs(actualAxes.pitch-expectedAxes.pitch)<1e-8,"projected turn or pitch differs")
        require(actualAxes.throttle==expectedAxes.throttle && actualAxes.brake==expectedAxes.brake,"delivered pedals differ")
        passed+=1
        if expectedEvent != 0 {events+=1}
    }

    static func main() {
        let header="index,connection,receive_ms,seq,sample_us,raw,motion,echo_ms,x,y,z,steer,pitch,throttle,brake,action,screen,sport,flags,sensitivity"
        require(readLine()?.trimmingCharacters(in:CharacterSet(charactersIn:"\u{FEFF}\r"))==header,"invalid PhoneLink header")
        while let line=readLine() {
            row+=1
            require(line.utf8.count<=1024,"unexpected length")
            let f=line.split(separator:",",omittingEmptySubsequences:false)
            let values=f.compactMap{Double($0)}
            require(f.count==20 && values.count==20 && values.allSatisfy{$0.isFinite && abs($0)<9.1e15},"invalid numeric record")
            require((0.6...1.401).contains(values[19]),"invalid sensitivity")
            consume(values)
        }
        print("Receiver replay only. No device, wall time, game physics, camera or latency measurement.")
        print("rows=\(row) captures=\(segments) verified=\(passed) events=\(events) unverifiedBeforeFirstCenter=\(skipped)")
        require(passed>0,"no calibration context")
        print(skipped==0 ? "PASS recorded steering, pitch, delivered pedals, actions and receiver flags" : "PARTIAL · leading calibrated data without a baseline was not compared")
    }
}
