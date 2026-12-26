import Foundation
import Network
import Security

/// Shared with the loopback test. The only source of real device input is Core Motion.
struct MotionSample {
    let stampMicros: Int
    let x, y, z: Double
    static let none = MotionSample(stampMicros: 0, x: 0, y: 0, z: 0)
    init(stampMicros: Int, x: Double, y: Double, z: Double) {
        self.stampMicros = stampMicros
        self.x = x
        self.y = y
        self.z = z
    }
}

enum PadConnection: Equatable {
    case idle, connecting, online, reconnecting, suspended, unavailable, expired
}

struct PadDisplay: Equatable {
    var screen = 0
    var sport = 0
    var centered = false
    var lost = false
    var steer = 0
    var pitch = 0
    var issue = 0
    var dual = false
    var routeMask = 0
    // 0 means a practice site or an older paired host with no route report.
    var reportedRoute = 0
    static func negotiatedRoutes(dual:Bool, base:[String], wing:[String]) -> Int {
        guard dual else { return 0 }
        var mask = 0
        if !base.isEmpty {
            guard base.count == 1, let n = Int(base[0]), (1...15).contains(n),
                  String(n) == base[0] else { return 0 }
            mask = n
        }
        if wing == ["1"] { mask |= 16 }
        return mask
    }
    var offersLength: Bool { screen == 0 && (0...4).contains(sport) && routeMask & (1 << sport) != 0 }
    var motion = true
    var live: Bool { (screen == 1 || screen == 2) && centered && !lost }
    init() {}
    init?(_ payload:[Int], mask:Int, reportsRoute:Bool) {
        guard (0...31).contains(mask) else { return nil }
        var fields=payload
        var selected=0
        if reportsRoute {
            guard fields.count==11 else { return nil }
            selected=fields.removeLast()
        }
        self.init(fields)
        routeMask=mask
        if reportsRoute {
            guard sport<5 ? (1...2).contains(selected) : selected==0,
                  selected != 2 || mask & (1 << sport) != 0 else { return nil }
            reportedRoute=selected
        }
    }
    init?(_ fields: [Int]) {
        if fields.count==10 {
            guard fields[8]==2,(0...1).contains(fields[9]) else {return nil}
            dual=true
            motion=fields[9]==1
        }
        guard (fields.count == 8 || fields.count == 10), (0...5).contains(fields[1]), (0...6).contains(fields[2]),
              (0...1).contains(fields[3]), (0...1).contains(fields[4]),
              (-1000...1000).contains(fields[5]),(-1000...1000).contains(fields[6]),
              (0...3).contains(fields[7]) else { return nil }
        screen = fields[1]; sport = fields[2]; centered = fields[3] == 1
        lost = fields[4] == 1; steer = fields[5]; pitch = fields[6]; issue = fields[7]
    }
}

/// One main-queue socket per scanned invitation. No discovery, accounts, servers,
/// plaintext fallback or persistent pairing state.
final class MotionSession {
    var onChanged: (PadConnection, PadDisplay) -> Void = { _,_ in }
    private(set) var phase: PadConnection = .idle
    private(set) var display = PadDisplay()
    private var target: NativeInvite?
    private var clientID = ""
    private var connection: NWConnection?
    private var timer: DispatchSourceTimer?
    private var touchTimer:DispatchSourceTimer?
    private var stick=(x:0.0,y:0.0)
    private var switchingUntil = -Double.infinity
    private var dual = false
    private var routeMask = 0
    private var reportsRoute = false
    private var nextTry = 0.0
    private var retries = 0
    private var offlineSince = 0.0
    private var pending = 0
    private var tick = 0, sequence = 0
    private var lastHeartbeat = 0.0
    private var lastFrame = 0.0
    private var sensorTime = -Double.infinity
    private var sample = MotionSample.none
    private var held = 0
    private var clock: Double { ProcessInfo.processInfo.systemUptime }

    var sensitivity = 100
    var pedals: Int { held }

    func start(_ invite: NativeInvite) {
        stop()
        target = invite
        clientID = String(LinkTransport.secret().prefix(32))
        restartClock()
    }

    func suspend() {
        guard target != nil else { return }
        held = 0
        if let peer = connection, tick > 0 {
            let released = encode(action: 10)
            LinkTransport.send(released, to: peer) { _ in peer.cancel() }
            DispatchQueue.main.asyncAfter(deadline: .now() + 0.12) { peer.cancel() }
            connection = nil
        }
        resetLink()
        timer?.cancel(); timer = nil
        setPhase(.suspended)
    }

    func resume() {
        guard target != nil && (phase == .suspended || phase == .unavailable) else { return }
        restartClock()
    }

    func stop() {
        if target != nil { suspend() }
        target = nil
        clientID = ""
        setPhase(.idle)
    }

    private func restartClock() {
        timer?.cancel()
        let t = DispatchSource.makeTimerSource(queue: .main)
        timer = t
        t.setEventHandler { [weak self] in self?.check() }
        t.schedule(deadline: .now(), repeating: .milliseconds(50), leeway: .milliseconds(2))
        offlineSince = clock
        retries = 0
        nextTry = clock
        setPhase(.connecting)
        t.resume()
    }

    private func setPhase(_ value: PadConnection) {
        phase = value
        onChanged(phase, display)
    }

    private func resetLink() {
        connection?.cancel()
        connection = nil
        tick = 0; sequence = 0; pending = 0
        dual=false
        switchingUntil = -.infinity
        stopStick()
        held = 0
        sample = .none
        sensorTime = -.infinity
        display = PadDisplay()
    }

    private func check() {
        guard target != nil else { return }
        let time = clock
        if connection == nil {
            if time - offlineSince >= 120 { expire(); return }
            if time >= nextTry { connect() }
        } else if time - lastHeartbeat > (tick == 0 ? 4.5 : 0.85) {
            retry()
        } else if tick > 0 && time - lastFrame > 0.055 {
            // Keep a permission prompt visible without reusing sensor values.
            // A stalled or unavailable sensor must never act like fresh data.
            if time - sensorTime > 0.13 {
                held = 0
                sample = MotionSample(stampMicros: sample.stampMicros, x: 0, y: 0, z: 0)
            }
            send(action: 0)
        }
    }

    private func connect() {
        guard let target, connection == nil else { return }
        let ip = target.ip.rawValue.map(String.init).joined(separator: ".")
        guard let url = URL(string: "wss://\(ip):\(target.port.rawValue)/") else { expire(); return }
        let params = LinkTransport.configure(key: target.key)
        let ws=LinkTransport.socket()
        ws.setAdditionalHeaders([("X-Altitude-Input","2")])
        params.defaultProtocolStack.applicationProtocols.insert(ws, at: 0)
        let peer = NWConnection(to: .url(url), using: params)
        connection = peer
        lastHeartbeat = clock
        peer.stateUpdateHandler = { [weak self, weak peer] state in
            guard let self, let peer, peer === self.connection else { return }
            switch state {
            case .ready:
                guard let tls = peer.metadata(definition: NWProtocolTLS.definition) as? NWProtocolTLS.Metadata,
                      sec_protocol_metadata_get_negotiated_tls_ciphersuite(tls.securityProtocolMetadata).rawValue
                        == UInt16(TLS_ECDHE_PSK_WITH_CHACHA20_POLY1305_SHA256) else { self.expire(); return }
                let ws=peer.metadata(definition:NWProtocolWebSocket.definition) as? NWProtocolWebSocket.Metadata
                let available=ws?.additionalServerHeaders?.filter{$0.0.lowercased()=="x-altitude-input"} ?? []
                self.dual=available.count==1 && available[0].1=="2"
                let routes=ws?.additionalServerHeaders?.filter{$0.0.lowercased()=="x-altitude-length"} ?? []
                let wing=ws?.additionalServerHeaders?.filter{$0.0.lowercased()=="x-altitude-wing"} ?? []
                self.routeMask=PadDisplay.negotiatedRoutes(dual:self.dual,base:routes.map{$0.1},wing:wing.map{$0.1})
                let route=ws?.additionalServerHeaders?.filter{$0.0.lowercased()=="x-altitude-route"} ?? []
                self.reportsRoute=self.dual && route.count==1 && route[0].1=="1"
                self.read(peer)
                let version = self.reportsRoute ? "a2r" : self.routeMask & 16 != 0 ? "a2w" : self.routeMask>0 ? "a2l" : self.dual ? "a2" : "a1"
                self.transmit(version+"|motion|\(self.clientID)", peer)
            case .failed, .waiting:
                if peer.currentPath?.unsatisfiedReason == .localNetworkDenied {
                    self.resetLink()
                    self.timer?.cancel()
                    self.timer = nil
                    self.setPhase(.unavailable)
                } else { self.retry() }
            case .cancelled: self.retry()
            default: break
            }
        }
        peer.start(queue: .main)
    }

    private func retry() {
        guard connection != nil else { return }
        if phase == .online { offlineSince = clock }
        resetLink()
        retries += 1
        nextTry = clock + min(1.6, 0.18 * Double(retries))
        setPhase(.reconnecting)
    }

    private func expire() {
        resetLink()
        timer?.cancel(); timer = nil
        target = nil
        clientID = ""
        setPhase(.expired)
    }

    private func read(_ peer: NWConnection) {
        peer.receiveMessage { [weak self, weak peer] data, context, _, error in
            guard let self, let peer, peer === self.connection else { return }
            guard error == nil, let data, data.count < 256,
                  let metadata = context?.protocolMetadata(definition: NWProtocolWebSocket.definition) as? NWProtocolWebSocket.Metadata,
                  metadata.opcode == .text, let message = String(data: data, encoding: .utf8) else { self.retry(); return }
            if message == "wait" { self.retry(); return }
            let f = message.split(separator: "|", omittingEmptySubsequences: false)
            let values = f.dropFirst().compactMap { Int($0) }
            guard f.count == (self.reportsRoute ? 12 : self.dual ? 11 : 9), f[0]=="h", values.count==f.count-1,
                  let status = PadDisplay(values,mask:self.routeMask,reportsRoute:self.reportsRoute),
                  status.dual==self.dual, values[0] > self.tick else {
                self.expire(); return
            }
            let switched = self.display.motion != status.motion
            if switched {
                self.stopStick()
                self.sample = .none
                self.sensorTime = -.infinity
                self.switchingUntil = -.infinity
            }
            let preserve = status.sport == self.display.sport && self.display.screen == 1 && status.screen == 2
            if !status.live || !preserve && (status.sport != self.display.sport || status.screen != self.display.screen) {
                self.held = 0
                self.stick=(0,0)
            }
            let changed = self.phase != .online || self.display != status
            self.tick = values[0]
            self.display = status
            self.lastHeartbeat = self.clock
            self.retries = 0
            if changed { self.setPhase(.online) }
            if switched && !status.motion { self.startStick() }
            self.read(peer)
        }
    }

    private func transmit(_ text: String, _ peer: NWConnection) {
        if pending >= 8 { retry(); return }
        pending += 1
        LinkTransport.send(text, to: peer) { [weak self, weak peer] error in
            guard let self, let peer, peer === self.connection else { return }
            self.pending -= 1
            if error != nil { self.retry() }
        }
    }

    private func encode(action: Int) -> String {
        sequence += 1
        let s = sample
        return "p|\(tick)|\(sequence)|\(s.stampMicros)|\(s.x)|\(s.y)|\(s.z)|\(held)|\(action)|\(sensitivity)"
    }

    private func send(action: Int) {
        guard phase == .online, tick > 0, let connection else { return }
        lastFrame = clock
        let line = encode(action: action)
        transmit(line, connection)
    }

    func update(gravity value: MotionSample) {
        guard phase == .online, display.motion, value.stampMicros > sample.stampMicros,
              value.x.isFinite, value.y.isFinite, value.z.isFinite else { return }
        sample = value
        sensorTime = clock
        send(action: 0)
    }

    private func stopStick() {
        touchTimer?.cancel()
        touchTimer=nil
        stick=(0,0)
        held=0
    }

    private func startStick() {
        let task=DispatchSource.makeTimerSource(queue:.main)
        task.setEventHandler { [weak self] in self?.touchSample() }
        task.schedule(deadline:.now(),repeating:.nanoseconds(16_666_667),leeway:.milliseconds(1))
        touchTimer=task
        task.resume()
    }

    private func touchSample() {
        guard phase == .online, dual, !display.motion else {return}
        sensorTime=clock
        let x=display.live ? stick.x : 0
        let y=display.live ? stick.y : 0
        sample=MotionSample(stampMicros:Int(sensorTime*1e6),x:x,y:y,z:0)
        send(action:0)
    }

    func steer(_ x:Double,_ y:Double) {
        guard display.live, !display.motion, x.isFinite, y.isFinite else {return}
        stick=(min(1,max(-1,x)),min(1,max(-1,y)))
        if stick==(0,0) || clock-lastFrame>0.008 {touchSample()}
    }

    @discardableResult
    func switchInput()->Bool {
        let t=clock
        guard phase == .online, dual, display.dual, tick>0,
              display.screen != 1, display.screen != 2,
              t>switchingUntil, let peer=connection else {return false}
        held=0
        stick=(0,0)
        switchingUntil = t+0.42
        transmit("s2|"+String(tick)+"|"+(display.motion ? "0":"1"),peer)
        return true
    }

    func pedal(_ mask: Int, pressed: Bool) {
        guard mask == 1 || mask == 2 else { return }
        if pressed && (!display.live || clock - sensorTime > 0.12) { return }
        held = pressed ? held | mask : held & ~mask
        send(action: 0)
    }

    func tap(_ code: Int) {
        guard (1...9).contains(code) || (code==11 && display.offersLength && !display.lost),clock>switchingUntil else { return }
        if code == 8 && clock - sensorTime > 0.10 { return }
        send(action: code)
    }
}
