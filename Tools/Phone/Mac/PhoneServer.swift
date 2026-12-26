import Foundation
import Network
import Security

/// The port selection, Origin gate, page nonce and heartbeat are adapted from
/// the workspace's original Pocket Pad bridge. No system input or access to
/// Unity's Editor interface is needed. Everything below runs on a serial queue.
final class PhoneServer {
    let queue: DispatchQueue
    let gate: InputGate
    private(set) var qr: PairingImage?
    private(set) var fault = 0
    private var lan: LocalAddress?
    private var key = ""
    private var clientID = ""
    private var http: NWListener?
    private var socket: NWListener?
    private var timer: DispatchSourceTimer?
    private var origin = ""
    private var response = Data()
    private var headResponse = Data()
    private var expires = -Double.infinity
    private var resumedUntil = -Double.infinity
    private var current: NWConnection?
    private var peers: [ObjectIdentifier: NWConnection] = [:]
    private var burstStart = -Double.infinity
    private var burstCount = 0
    private var generation = 0
    private let inviteLifetime: Double
    private let resumeLifetime: Double
    private var now: Double { PadClock.now }
    var secondsLeft: Double { qr == nil ? 0 : max(0, expires - now) }
    var flags: Int { gate.flags | (qr == nil ? 0 : 8) | fault }

    init(queue: DispatchQueue, motion: Bool, screen: PlayScreen, sport: Int,
         inviteLifetime: Double = 120, resumeLifetime: Double = 120) {
        self.queue = queue
        self.gate = InputGate(motion: motion, screen: screen, sport: sport)
        self.inviteLifetime = inviteLifetime
        self.resumeLifetime = resumeLifetime
    }

    func start(on address: LocalAddress?) {
        stop()
        fault = 0
        guard let address else { fault = 16; return }
        lan = address
        key = LinkTransport.secret()
        if gate.native { listenForPad(address) }
        else { servePage(address) }
    }

    private func servePage(_ address: LocalAddress) {
        do {
            let listener = try NWListener(using: LinkTransport.configure(local: address.ip))
            http = listener
            listener.newConnectionHandler = { [weak self, weak listener] peer in
                guard let self, let listener, self.http === listener, self.track(peer, timeout: 4.0) else { peer.cancel(); return }
                self.readRequest(peer, Data())
            }
            listener.stateUpdateHandler = { [weak self, weak listener] state in
                guard let self, let listener, self.http === listener else { return }
                switch state {
                case .ready:
                    guard let port = listener.port else { self.stop(64); return }
                    self.origin = "http://\(address.text):\(port.rawValue)"
                    self.listenForPad(address)
                case .failed, .waiting: self.stop(64)
                default: break
                }
            }
            listener.start(queue: queue)
        } catch { stop(64) }
    }

    private func listenForPad(_ address: LocalAddress) {
        let native = gate.native
        let params = LinkTransport.configure(key: native ? key : nil, local: address.ip)
        let ws = LinkTransport.socket()
        let allowedOrigin = origin.lowercased()
        let allowSwitch = native && gate.allowSwitch
        let routeMask = gate.routeMask
        let confirmsRoute = gate.selectedRoutes != nil
        ws.setClientRequestHandler(queue) { _, headers in
            let origins = headers.filter { $0.name.lowercased() == "origin" }
            let valid = native || (origins.count == 1 && origins[0].value.trimmingCharacters(in: .whitespaces).lowercased() == allowedOrigin)
            let asks = headers.filter { $0.name.lowercased() == "x-altitude-input" }
            let both = allowSwitch && asks.count == 1 && asks[0].value == "2"
            var replies:[(name:String,value:String)]? = both ? [("X-Altitude-Input","2")] : nil
            // Older pads reject length masks above 15. Keep that field
            // unchanged and introduce a separate opt-in for the fifth sport.
            let base = routeMask & 15
            if both && base>0 { replies?.append(("X-Altitude-Length",String(base))) }
            if both && routeMask & 16 != 0 { replies?.append(("X-Altitude-Wing","1")) }
            if both && confirmsRoute { replies?.append(("X-Altitude-Route","1")) }
            return NWProtocolWebSocket.Response(status: valid ? .accept : .reject, subprotocol: nil, additionalHeaders:replies)
        }
        params.defaultProtocolStack.applicationProtocols.insert(ws, at: 0)
        do {
            let listener = try NWListener(using: params)
            socket = listener
            listener.newConnectionHandler = { [weak self, weak listener] peer in
                guard let self, let listener, self.socket === listener, self.track(peer, timeout: 10.0) else { peer.cancel(); return }
                self.read(peer)
            }
            listener.stateUpdateHandler = { [weak self, weak listener] state in
                guard let self, let listener, self.socket === listener else { return }
                switch state {
                case .ready:
                    guard let port = listener.port else { self.stop(64); return }
                    self.issueInvitation(address, port: port)
                case .failed, .waiting: self.stop(64)
                default: break
                }
            }
            listener.start(queue: queue)
        } catch { stop(64) }
    }

    private func issueInvitation(_ address: LocalAddress, port: NWEndpoint.Port) {
        let invitation: String
        if gate.native {
            invitation = "ALTITUDE1|\(address.text)|\(port.rawValue)|\(key)"
        } else {
            buildResponse(host: address.text, port: port)
            invitation = origin + "/#" + key
        }
        let request = generation
        let queue = self.queue
        DispatchQueue.global(qos: .userInitiated).async { [weak self] in
            let image = PairingImage(invitation)
            queue.async { [weak self] in
                guard let self, self.generation == request else { return }
                guard let image else { self.stop(64); return }
                self.qr = image
                self.expires = self.now + self.inviteLifetime
                self.startTimer()
            }
        }
    }

    private func buildResponse(host: String, port: NWEndpoint.Port) {
        let endpoint = "ws://\(host):\(port.rawValue)"
        let page = PadAssets.page.replacingOccurrences(of: "__PAD_SOCKET__", with: endpoint)
        let supported = page.replacingOccurrences(of: "__PAD_LENGTH__", with: String(gate.routeMask))
        let body = Data(supported.replacingOccurrences(of: "__PAD_ROUTE__", with: gate.selectedRoutes == nil ? "0" : "1").utf8)
        let policy = "default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; connect-src \(endpoint); frame-ancestors 'none'; base-uri 'none'; form-action 'none'"
        let header = ["HTTP/1.1 200 OK", "Content-Type: text/html; charset=utf-8", "Cache-Control: no-store",
                      "Content-Length: \(body.count)", "Connection: close", "Referrer-Policy: no-referrer",
                      "X-Frame-Options: DENY", "X-Content-Type-Options: nosniff",
                      "Permissions-Policy: camera=(), microphone=(), geolocation=()",
                      "Content-Security-Policy: \(policy)", "", ""].joined(separator: "\r\n")
        headResponse = Data(header.utf8)
        response = headResponse + body
    }

    private func track(_ peer: NWConnection, timeout: Double = 4.0) -> Bool {
        // Mobile browsers like iOS Chrome open multiple parallel preconnect & icon requests.
        guard peers.count < 24, lan?.allows(peer.endpoint) == true else { return false }
        peers[ObjectIdentifier(peer)] = peer
        peer.stateUpdateHandler = { [weak self, weak peer] state in
            guard let self, let peer else { return }
            switch state {
            case .failed, .waiting, .cancelled: self.drop(peer)
            default: break
            }
        }
        peer.start(queue: queue)
        queue.asyncAfter(deadline: .now() + timeout) { [weak self, weak peer] in
            if let self, let peer, self.current !== peer { self.drop(peer) }
        }
        return true
    }

    private func readRequest(_ peer: NWConnection, _ partial: Data) {
        peer.receive(minimumIncompleteLength: 1, maximumLength: 8192) { [weak self, weak peer] data, _, done, error in
            guard let self, let peer, self.peers[ObjectIdentifier(peer)] != nil else { return }
            var input = partial
            if let data { input.append(data) }
            guard error == nil, input.count <= 8192 else { self.drop(peer); return }
            guard input.range(of: Data("\r\n\r\n".utf8)) != nil else {
                if done { self.drop(peer) } else { self.readRequest(peer, input) }
                return
            }
            let lines = String(decoding: input, as: UTF8.self).components(separatedBy: "\r\n")
            let expectedHost = String(self.origin.dropFirst(7)).lowercased()
            let hosts = lines.compactMap { line -> String? in
                let lower = line.lowercased()
                guard lower.hasPrefix("host:") else { return nil }
                return lower.dropFirst(5).trimmingCharacters(in: .whitespaces)
            }
            let first = lines.first ?? ""
            let isGet = first == "GET / HTTP/1.1"
            let isHead = first == "HEAD / HTTP/1.1"
            let valid = (isGet || isHead) && hosts == [expectedHost]
                && !self.response.isEmpty && self.qr != nil && self.now < self.expires
            let payload: Data
            if valid {
                payload = isHead ? self.headResponse : self.response
            } else {
                payload = Data("HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n".utf8)
            }
            // Send with .finalMessage (clean TCP FIN) and allow a short grace before cancel()
            // so the full 30 KB HTML response is ACKed over Wi-Fi without a premature TCP RST.
            peer.send(content: payload, contentContext: .finalMessage, isComplete: true,
                      completion: .contentProcessed { [weak self, weak peer] _ in
                          guard let self, let peer else { return }
                          self.queue.asyncAfter(deadline: .now() + 0.65) { [weak self, weak peer] in
                              if let peer { self?.drop(peer) }
                          }
                      })
        }
    }

    private func read(_ peer: NWConnection) {
        peer.receiveMessage { [weak self, weak peer] data, context, _, error in
            guard let self, let peer, self.peers[ObjectIdentifier(peer)] != nil else { return }
            guard error == nil, let data, data.count <= 256,
                  let meta = context?.protocolMetadata(definition: NWProtocolWebSocket.definition) as? NWProtocolWebSocket.Metadata,
                  meta.opcode == .text, let text = String(data: data, encoding: .utf8) else { self.drop(peer); return }
            let at = self.now
            if self.current !== peer {
                guard self.authorize(peer, message: text, at: at) else { return }
            } else {
                if at - self.burstStart > 1 { self.burstStart = at; self.burstCount = 0 }
                self.burstCount += 1
                guard self.burstCount <= 300 else { self.drop(peer); return }
                if text.hasPrefix("s2|") {
                    let f=text.split(separator:"|",omittingEmptySubsequences:false)
                    guard self.gate.dual, f.count==3, let stamp=Int(f[1]), stamp>0,
                          f[2]=="0" || f[2]=="1" else {self.drop(peer);return}
                    self.gate.selectInput(f[2]=="1",challenge:stamp,now:at)
                    self.sendHeartbeat()
                    self.read(peer)
                    return
                }
                guard let f = PadFrame(text) else { self.drop(peer); return }
                let priorFlags = self.gate.flags
                guard self.gate.accept(f, now: at) else { self.drop(peer); return }
                if f.action == .suspend { self.drop(peer); return }
                if priorFlags != self.gate.flags || f.action == .calibrate || f.action == .length { self.sendHeartbeat() }
            }
            self.read(peer)
        }
    }

    private func authorize(_ peer: NWConnection, message: String, at: Double) -> Bool {
        let fields = message.split(separator: "|", omittingEmptySubsequences: false)
        let route = gate.selectedRoutes != nil && fields.first == (gate.native ? "a2r" : "a1r")
        let wing = gate.routeMask & 16 != 0 && (route || fields.first == (gate.native ? "a2w" : "a1w"))
        let length = route || wing || (gate.routeMask & 15 != 0 && fields.first == (gate.native ? "a2l" : "a1l"))
        let dual = gate.native && gate.allowSwitch && (fields.first=="a2" || length)
        guard fields.count == 3, fields[0] == "a1" || dual || (!gate.native && length),
              LinkTransport.validHex(fields[2], length: 32),
              fields[1] == (gate.native ? "motion" : key) else { reject(peer, "invalid"); return false }
        if gate.native {
            // Authenticate at the transport layer. No unencrypted fallback for Core Motion.
            guard let md = peer.metadata(definition: NWProtocolTLS.definition) as? NWProtocolTLS.Metadata,
                  sec_protocol_metadata_get_negotiated_tls_ciphersuite(md.securityProtocolMetadata).rawValue
                    == UInt16(TLS_ECDHE_PSK_WITH_CHACHA20_POLY1305_SHA256)
            else { reject(peer, "invalid"); return false }
        }
        if clientID.isEmpty {
            guard qr != nil, at < expires else { reject(peer, "expired"); return false }
            clientID = String(fields[2])
            qr = nil
            // Keep the first tab alive in memory. No second HTTP fetch is needed.
            http?.cancel(); http = nil; response = Data(); headResponse = Data()
        } else {
            guard fields[2] == clientID else { reject(peer, "busy"); return false }
            if let previous = current {
                guard !gate.online || at - gate.lastPacket >= 0.22 else { reject(peer, "wait"); return false }
                drop(previous)
            }
            guard at < resumedUntil else { reject(peer, "expired"); return false }
        }
        current = peer
        burstStart = at
        burstCount = 0
        gate.attach(at,negotiated:dual,length:length,wing:wing,route:route)
        sendHeartbeat()
        return true
    }

    private func reject(_ peer: NWConnection, _ reason: String) {
        LinkTransport.send(reason, to: peer) { [weak self, weak peer] _ in
            if let peer { self?.drop(peer) }
        }
    }

    private func sendHeartbeat() {
        guard let peer = current else { return }
        LinkTransport.send(gate.heartbeat(now), to: peer) { [weak self, weak peer] error in
            if let peer, error != nil { self?.drop(peer) }
        }
    }

    func setState(_ screen: PlayScreen, sport: Int) {
        guard gate.screen != screen || gate.sport != sport else { return }
        gate.setState(screen, sport: sport)
        sendHeartbeat()
    }

    private func startTimer() {
        timer?.cancel()
        let t = DispatchSource.makeTimerSource(queue: queue)
        timer = t
        t.setEventHandler { [weak self] in
            guard let self else { return }
            let at = self.now
            if let peer = self.current {
                self.gate.check(at)
                if at - self.gate.lastPacket > 1.35 { self.drop(peer) }
                else { self.sendHeartbeat() }
            } else if at >= (self.clientID.isEmpty ? self.expires : self.resumedUntil) {
                self.stop(32)
            }
        }
        t.schedule(deadline: .now(), repeating: .milliseconds(40), leeway: .milliseconds(2))
        t.resume()
    }

    private func drop(_ peer: NWConnection) {
        guard peers.removeValue(forKey: ObjectIdentifier(peer)) != nil else { return }
        peer.cancel()
        if current === peer {
            current = nil
            gate.detach()
            resumedUntil = now + resumeLifetime
        }
    }

    func stop(_ error: Int = 0) {
        generation += 1
        timer?.cancel()
        timer = nil
        socket?.cancel(); socket = nil
        http?.cancel(); http = nil
        for peer in Array(peers.values) { drop(peer) }
        key = ""; clientID = ""; origin = ""
        response = Data(); headResponse = Data(); lan = nil
        qr = nil
        fault = error
    }
}
