import Foundation
import Network
import CoreImage
import CoreGraphics
import Darwin

enum PadClock {
    private static let unit: Double = {
        var info = mach_timebase_info_data_t()
        mach_timebase_info(&info)
        return Double(info.numer) / Double(info.denom) * 1e-9
    }()
    static var now: Double { Double(mach_continuous_time()) * unit }
}

/// One IPv4 address on a physical interface. Never bind all addresses or a tunnel.
struct LocalAddress {
    let ip: IPv4Address
    let mask: [UInt8]
    var text: String { ip.rawValue.map(String.init).joined(separator: ".") }

    static func choose() -> LocalAddress? {
        var head: UnsafeMutablePointer<ifaddrs>?
        guard getifaddrs(&head) == 0, let first = head else { return nil }
        defer { freeifaddrs(head) }
        var candidates: [(String, LocalAddress)] = []
        for p in sequence(first: first, next: { $0.pointee.ifa_next }) {
            let item = p.pointee
            let name = String(cString: item.ifa_name)
            let required = UInt32(IFF_UP | IFF_RUNNING)
            guard name.hasPrefix("en"),
                  item.ifa_flags & required == required,
                  item.ifa_flags & UInt32(IFF_LOOPBACK | IFF_POINTOPOINT) == 0,
                  let addr = item.ifa_addr, addr.pointee.sa_family == UInt8(AF_INET),
                  let mask = item.ifa_netmask else { continue }
            func bytes(_ ptr: UnsafeMutablePointer<sockaddr>) -> [UInt8] {
                var n = ptr.withMemoryRebound(to: sockaddr_in.self, capacity: 1) { $0.pointee.sin_addr.s_addr }
                return withUnsafeBytes(of: &n) { Array($0) }
            }
            guard let ip = IPv4Address(Data(bytes(addr))) else { continue }
            let lan = LocalAddress(ip: ip, mask: bytes(mask))
            guard LinkTransport.privateLAN(lan.text) else { continue }
            candidates.append((name, lan))
        }
        return candidates.sorted { $0.0.localizedStandardCompare($1.0) == .orderedAscending }.first?.1
    }

    func allows(_ endpoint: NWEndpoint) -> Bool {
        guard case let .hostPort(host, _) = endpoint, case let .ipv4(peer) = host else { return false }
        let a = [UInt8](ip.rawValue), b = [UInt8](peer.rawValue)
        guard a.count == 4, b.count == 4, mask.count == 4 else { return false }
        if a == [127,0,0,1] { return a == b } // exclusively selected by the local test harness
        return LinkTransport.privateLAN(b.map(String.init).joined(separator: ".")) &&
            a.indices.allSatisfy { a[$0] & mask[$0] == b[$0] & mask[$0] }
    }
}

struct PairingImage {
    let size: Int
    let rgba: [UInt8]

    init?(_ invitation: String) {
        guard let filter = CIFilter(name: "CIQRCodeGenerator") else { return nil }
        filter.setValue(Data(invitation.utf8), forKey: "inputMessage")
        filter.setValue("M", forKey: "inputCorrectionLevel")
        guard let qr = filter.outputImage else { return nil }
        let bounds = qr.extent.insetBy(dx: -4, dy: -4)
        let size = Int(bounds.width)
        guard size <= 256 else { return nil }
        let image = qr.composited(over: CIImage(color: .white).cropped(to: bounds))
        let context = CIContext(options: [.useSoftwareRenderer: true, .cacheIntermediates: false])
        var pixels = [UInt8](repeating: 255, count: size * size * 4)
        pixels.withUnsafeMutableBytes { data in
            context.render(image, toBitmap: data.baseAddress!, rowBytes: size * 4, bounds: bounds,
                           format: .RGBA8, colorSpace: CGColorSpaceCreateDeviceRGB())
        }
        self.size = size
        // Core Image bitmap rows start at the top. Unity treats the first
        // row as y=0 (bottom), so reorder complete rows before crossing the ABI.
        let row = size * 4
        for y in 0..<(size / 2) {
            for x in 0..<row { pixels.swapAt(y * row + x, (size - 1 - y) * row + x) }
        }
        self.rgba = pixels
    }
}
