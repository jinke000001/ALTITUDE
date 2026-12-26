import Foundation
import Network
import Security

/// Network.framework from Apple provides WebSocket framing and TLS.
/// A native invitation includes 256 random bits in its QR; no CA is installed.
/// Browser touch has a distinct, plain-HTTP invitation for trusted LAN use only.
enum LinkTransport {
    static func privateLAN(_ ip: String) -> Bool {
        let octets = ip.split(separator: ".", omittingEmptySubsequences: false)
        guard octets.count == 4, octets.allSatisfy({ part in
            guard let b = UInt8(part), String(b) == part else { return false }
            return true
        }) else { return false }
        return octets[0] == "10" || (octets[0] == "192" && octets[1] == "168") ||
            (octets[0] == "172" && (16...31).contains(Int(octets[1]) ?? -1))
    }

    static func secret() -> String {
        let key = (0..<32).map { _ in UInt8.random(in: 0...255) }
        return key.map { String(format: "%02x", $0) }.joined()
    }

    static func validHex(_ text: Substring, length: Int) -> Bool {
        text.utf8.count == length && text.utf8.allSatisfy { (48...57).contains($0) || (97...102).contains($0) }
    }

    static func configure(key: String? = nil, local: IPv4Address? = nil) -> NWParameters {
        let tcp = NWProtocolTCP.Options()
        tcp.noDelay = true
        var tls: NWProtocolTLS.Options?
        if let key {
            let options = NWProtocolTLS.Options()
            let security = options.securityProtocolOptions
            let keyBytes = Array(key.utf8).withUnsafeBytes { DispatchData(bytes: $0) }
            let identity = Array("altitude-1".utf8).withUnsafeBytes { DispatchData(bytes: $0) }
            sec_protocol_options_add_pre_shared_key(security, keyBytes as __DispatchData, identity as __DispatchData)
            sec_protocol_options_set_min_tls_protocol_version(security, .TLSv12)
            sec_protocol_options_append_tls_ciphersuite(security, tls_ciphersuite_t(rawValue: UInt16(TLS_ECDHE_PSK_WITH_CHACHA20_POLY1305_SHA256))!)
            tls = options
        }
        let params = NWParameters(tls: tls, tcp: tcp)
        if let local { params.requiredLocalEndpoint = .hostPort(host: .ipv4(local), port: .any) }
        params.prohibitedInterfaceTypes = [.cellular]
        params.serviceClass = .responsiveData
        return params
    }

    static func socket() -> NWProtocolWebSocket.Options {
        let ws = NWProtocolWebSocket.Options()
        ws.maximumMessageSize = 256
        ws.autoReplyPing = true
        return ws
    }

    static func send(_ message: String, to peer: NWConnection, completion: @escaping (NWError?) -> Void) {
        let meta = NWProtocolWebSocket.Metadata(opcode: .text)
        let ctx = NWConnection.ContentContext(identifier: "altitude-pad", metadata: [meta])
        peer.send(content: Data(message.utf8), contentContext: ctx,
                  isComplete: true, completion: .contentProcessed(completion))
    }
}

/// No system URL handler or callback. An invitation is readable only inside the scanner.
/// Never persist or log the invitation, the original frame or the network endpoint.
struct NativeInvite {
    let ip: IPv4Address
    let port: NWEndpoint.Port
    let key: String

    init?(_ text: String) {
        guard text.utf8.count < 128 else { return nil }
        let fields = text.split(separator: "|", omittingEmptySubsequences: false)
        guard fields.count == 4, fields[0] == "ALTITUDE1",
              LinkTransport.privateLAN(String(fields[1])), let addr = IPv4Address(String(fields[1])),
              let n = UInt16(fields[2]), n >= 1024, let port = NWEndpoint.Port(rawValue: n),
              LinkTransport.validHex(fields[3], length: 64) else { return nil }
        self.ip = addr
        self.port = port
        self.key = String(fields[3])
    }
}
