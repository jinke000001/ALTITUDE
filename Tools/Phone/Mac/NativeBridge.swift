import Foundation

/// No editor methods, callbacks, file paths or commands cross the C boundary.
/// The game polls a complete snapshot on its own thread, even while timeScale is zero.
private let receiver = DispatchQueue(label: "local.altitude.phone", qos: .userInteractive)
private var host: PhoneServer?
private var trace: TraceBuffer?
// One-shot capability, consumed before listening. Legacy C# never sets it.
private var nextRouteMask: Int?
private var nextSelection: Int?

@_cdecl("az_open")
public func az_open(_ motion: Int32, _ screen: Int32, _ sport: Int32) {
    receiver.sync {
        host?.stop()
        let next = PhoneServer(queue: receiver, motion: motion != 0,
                               screen: PlayScreen(rawValue: Int(screen)) ?? .menu,
                               sport: (0...6).contains(sport) ? Int(sport) : 0)
        // The old C# bridge opens motion=1. Advertise version 2 only when
        // the game explicitly understands dynamic input-source bit 128.
        next.gate.allowSwitch = motion==2
        next.gate.routeMask = nextRouteMask ?? 0
        next.gate.selectedRoutes = nextSelection
        nextRouteMask = nil
        nextSelection = nil
        host = next
        next.gate.onSample = { sample in trace?.push(sample) }
        next.start(on: LocalAddress.choose())
    }
}

@_cdecl("az_close")
public func az_close() {
    receiver.sync {
        host?.stop()
        host = nil
        nextRouteMask = nil
        nextSelection = nil
        trace = nil
    }
}

@_cdecl("az_state")
public func az_state(_ screen: Int32, _ sport: Int32) {
    if screen == -1 {
        receiver.sync {
            if host == nil {
                nextRouteMask = (0...15).contains(sport) ? Int(sport) : nil
                nextSelection = nil
            }
        }
        return
    }
    if screen == -2 {
        // Require the matching low bits from this Open. A stale or malformed
        // extension cannot remove the previously selected ordinary routes.
        receiver.sync {
            if host == nil, let base = nextRouteMask, base < 16, Int(sport) == base + 16 {
                nextRouteMask = Int(sport)
            }
        }
        return
    }
    if screen == -3 {
        // Negotiated at open only. Updating the selection never changes the
        // authorization mask, sends a new packet, or blocks the input stream.
        receiver.sync {
            let value = Int(sport)
            guard (0...31).contains(value) else { return }
            if let host {
                if host.gate.selectedRoutes != nil && value & ~host.gate.routeMask == 0 {
                    host.gate.selectedRoutes = value
                }
            } else if let mask = nextRouteMask, value & ~mask == 0 {
                nextSelection = value
            }
        }
        return
    }
    guard let screen = PlayScreen(rawValue: Int(screen)), (0...6).contains(sport) else { return }
    receiver.sync { host?.setState(screen, sport: Int(sport)) }
}

@_cdecl("az_poll")
public func az_poll(_ out: UnsafeMutablePointer<Float>?) -> Int32 {
    guard let out else { return 0 }
    return receiver.sync {
        guard let host else {
            out.update(repeating: 0, count: 7)
            out[4] = -1
            out[5] = -1
            return 0
        }
        let gate = host.gate
        let now = PadClock.now
        gate.check(now)
        let axes = gate.axes
        out[0] = Float(axes.steer)
        out[1] = Float(axes.pitch)
        out[2] = Float(axes.throttle)
        out[3] = Float(axes.brake)
        let sample = gate.lastControlSample
        out[4] = sample.isFinite ? Float((now - sample) * 1000) : -1
        out[5] = Float(gate.rttMs)
        out[6] = Float(host.secondsLeft)
        // Preserve the seven-float polling buffer used by existing builds.
        return Int32(host.flags | (gate.dual && !gate.motion ? 128 : 0) | (axes.trick ? 256 : 0))
    }
}

@_cdecl("az_take")
public func az_take() -> Int32 {
    receiver.sync { Int32(host?.gate.take(PadClock.now) ?? 0) }
}

@_cdecl("az_qr")
public func az_qr(_ ptr: UnsafeMutablePointer<UInt8>?, _ capacity: Int32) -> Int32 {
    receiver.sync {
        guard let image = host?.qr else { return 0 }
        if let ptr {
            guard capacity >= image.rgba.count else { return 0 }
            _ = image.rgba.withUnsafeBytes { memcpy(ptr, $0.baseAddress!, $0.count) }
        }
        return Int32(image.size)
    }
}

// Optional, explicit QA capture. No files and no network identifiers. Continuously
// drain from C# during capture; a monotonically increasing index exposes overruns.
private final class TraceBuffer {
    static let width = 20, size = 1024
    let origin = PadClock.now
    var values = [Double](repeating: 0, count: width * size)
    var read = 0, written = 0

    func push(_ s: ReceivedSample) {
        let i = written % Self.size * Self.width
        written += 1
        read = max(read, written - Self.size)
        values[i] = Double(written)
        values[i+1] = Double(s.connection)
        values[i+2] = (s.received - origin) * 1000
        values[i+3] = Double(s.frame.seq)
        values[i+4] = Double(s.frame.stampMicros)
        values[i+5] = s.raw ? 1 : 0
        values[i+6] = s.motion ? 1 : 0
        values[i+7] = s.rttMs
        values[i+8] = s.frame.x
        values[i+9] = s.frame.y
        values[i+10] = s.frame.z
        values[i+11] = s.axes.steer
        values[i+12] = s.axes.pitch
        values[i+13] = s.axes.throttle
        values[i+14] = s.axes.brake
        values[i+15] = Double(s.code)
        values[i+16] = Double(s.screen.rawValue)
        values[i+17] = Double(s.sport)
        // The legacy trace stores connection state only. Gameplay captures
        // the action separately in axes.csv after applying the input guards.
        values[i+18] = Double(s.flags)
        values[i+19] = s.frame.sensitivity
    }

    func take(_ ptr: UnsafeMutablePointer<Double>, maxRows: Int) -> Int {
        let n = max(0, min(written - read, maxRows))
        values.withUnsafeBufferPointer { src in
            guard let src = src.baseAddress else { return }
            for r in 0..<n {
                let offset = (read + r) % Self.size * Self.width
                ptr.advanced(by: r * Self.width).update(from: src.advanced(by: offset), count: Self.width)
            }
        }
        read += n
        return n
    }
}

@_cdecl("az_capture")
public func az_capture(_ enabled: Int32) {
    receiver.sync { trace = enabled != 0 ? TraceBuffer() : nil }
}

@_cdecl("az_samples")
public func az_samples(_ ptr: UnsafeMutablePointer<Double>?, _ count: Int32) -> Int32 {
    guard let ptr, count >= TraceBuffer.width else { return 0 }
    return receiver.sync { Int32(trace?.take(ptr, maxRows: Int(count) / TraceBuffer.width) ?? 0) }
}
