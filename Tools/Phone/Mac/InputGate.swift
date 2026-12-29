import Foundation

enum PlayScreen: Int {
    case menu, countdown, play, pause, result, lost
    var live: Bool { self == .play || self == .countdown }

    func allows(_ action: PadAction, sport: Int = -1) -> Bool {
        switch action {
        case .none, .calibrate, .suspend: return true
        case .prev, .mode: return self == .menu
        case .length: return self == .menu && (0...4).contains(sport)
        case .vehicle: return self == .menu && (sport == 0 || sport == 3)
        case .next: return self == .menu || (self == .result && sport == 1)
        case .ok: return self == .menu || self == .pause || self == .lost || self == .result
        case .pause: return live
        case .reset: return live || self == .pause
        case .retry: return self != .menu
        case .menu: return true
        }
    }
}

enum PadAction: Int {
    case none, prev, next, ok, pause, reset, retry, menu, calibrate, mode, suspend, length, vehicle
    var needsCenter: Bool {
        switch self {
        case .ok, .retry, .reset: return true
        default: return false
        }
    }
}

struct PadFrame {
    let tick: Int
    let seq: Int
    let stampMicros: Int
    let x, y, z: Double
    let keys: Int
    let action: PadAction
    let vehicleSport: Int?
    let sensitivity: Double

    init?(_ text: String) {
        let f = text.split(separator: "|", omittingEmptySubsequences: false)
        // Keep the legacy packet strict. Only the bundled touch page can
        // submit the expanded mask, and only while that pedal is held.
        guard f.count == 10, let tick = Int(f[1]), tick > 0,
              let seq = Int(f[2]), seq > 0, let stamp = Int(f[3]), stamp >= 0,
              let x = Double(f[4]), let y = Double(f[5]), let z = Double(f[6]),
              abs(x) <= 1.01, abs(y) <= 1.01, abs(z) <= 1.01,
              let keys = Int(f[7]),
              let raw = Int(f[8]), let action = PadAction(rawValue: raw),
              let sense = Int(f[9]), (60...140).contains(sense) else { return nil }
        if action == .vehicle {
            // Explicit menu intent, scoped to the sport shown on the phone.
            // Plain p/p2 frames still reject action 12.
            guard f[0] == "v0" || f[0] == "v3",
                  stamp > 0, keys == 0, x == 0, y == 0, z == 0 else { return nil }
            vehicleSport = f[0] == "v0" ? 0 : 3
        } else {
            guard (f[0] == "p" && (0...3).contains(keys)) ||
                  (f[0] == "p2" && (4...7).contains(keys)) else { return nil }
            vehicleSport = nil
        }
        self.tick = tick
        self.seq = seq
        self.stampMicros = stamp
        self.x = x
        self.y = y
        self.z = z
        self.keys = keys
        self.action = action
        self.sensitivity = Double(sense) * 0.01
    }

    var validGravity: Bool {
        stampMicros > 0 && (0.92...1.08).contains(x*x + y*y + z*z)
    }
}

struct Axes {
    var steer = 0.0
    var pitch = 0.0
    var throttle = 0.0
    var brake = 0.0
    var trick = false
    var neutral: Bool { steer == 0 && pitch == 0 && throttle == 0 && brake == 0 && !trick }
}

/// Use Core Motion's fused gravity, not integrated angular speed or magnetic heading.
/// Portrait-frame gravity x determines which side of the phone is up.
/// Angle on the screen is independent from the screen's inclination.
struct NeutralGrip {
    let side, roll, pitch: Double
    init?(_ f: PadFrame) {
        guard f.validGravity, abs(f.x) >= 0.42, abs(f.y) < abs(f.x) else { return nil }
        let s = f.x < 0 ? 1.0 : -1.0
        side = s
        roll = atan2(-s * f.y, -s * f.x)
        pitch = atan2(f.z, hypot(f.x, f.y))
    }

    func project(_ f: PadFrame) -> (Double, Double)? {
        guard f.validGravity, hypot(f.x, f.y) > 0.19, -side * f.x > -0.15 else { return nil }
        let turned = atan2(-side * f.y, -side * f.x) - roll
        let pulled = atan2(f.z, hypot(f.x, f.y)) - pitch
        func normalized(_ angle: Double, full: Double, dead: Double) -> Double {
            let magnitude = max(0, abs(angle) * 180 / .pi - dead)
            return copysign(min(1.0, magnitude / (full - dead) * f.sensitivity), angle)
        }
        return (normalized(turned, full: 42, dead: 0.85), normalized(pulled, full: 22, dead: 1.1))
    }
}

struct ReceivedSample {
    let connection: Int
    let received: Double
    let frame: PadFrame
    let raw: Bool
    let axes: Axes
    let code: Int
    let screen: PlayScreen
    let sport: Int
    let rttMs: Double
    let motion: Bool
    let flags: Int
}

/// All timestamps are monotonic Mac seconds. Hand-to-screen time is deliberately
/// absent; network echo time cannot tell us when the display showed the input.
final class InputGate {
    // Transport is immutable. A native touch session always uses the original
    // encrypted connection; a browser can never obtain motion privileges.
    let native: Bool
    var allowSwitch=false
    var routeMask=0
    var selectedRoutes: Int?
    private var reportsRoute=false
    private var acceptedRoutes=0
    var lengthEnabled: Bool { acceptedRoutes != 0 }
    private(set) var dual=false
    private(set) var motion: Bool
    var onSample: ((ReceivedSample) -> Void)?
    private(set) var screen: PlayScreen
    private(set) var sport: Int
    private(set) var axes = Axes()
    private(set) var online = false
    private(set) var calibrated = false
    private(set) var lost = false
    private(set) var lastPacket: Double = -.infinity
    private(set) var rttMs = -1.0
    private(set) var serial = 0
    private(set) var problem = 0
    private(set) var connection = 0
    private(set) var lastRaw: Double = -.infinity
    // An unreleased sample keeps the sensor watchdog alive, but the
    // suppressed zero axes are not evidence that the player is centered.
    var lastControlSample: Double { waitingRelease ? -.infinity : lastRaw }
    private var lastSeq = 0
    private var lastStamp = -1
    private var floorTick = 1
    private var menuTick = 1
    private var echoTick = 0
    private var waitingRelease = true
    private var nextActionTime = -Double.infinity
    private var actions: [(PadAction, Double)] = []
    private var grip: NeutralGrip?
    private var ticks = [Double](repeating: -.infinity, count: 16)
    private let maxActionAge = 0.22
    private let maxSilence = 0.22
    private let maxEcho = 0.16

    var flags: Int { (online ? 1 : 0) | (calibrated ? 2 : 0) | (lost ? 4 : 0) }

    init(motion: Bool, screen: PlayScreen, sport: Int) {
        self.native = motion
        self.motion = motion
        self.screen = screen
        self.sport = sport
    }

    func attach(_ time: Double, negotiated: Bool = false, length: Bool = false, wing: Bool = false, route: Bool = false) {
        dual = native && allowSwitch && negotiated
        // A reconnect may be an older client. Limit access to the bits
        // negotiated for this connection, including after an input switch.
        reportsRoute = route && selectedRoutes != nil && (!native || dual)
        let canChoose = (1...31).contains(routeMask) && length && (!native || dual)
        acceptedRoutes = canChoose ? routeMask & (wing ? 31 : 15) : 0
        if !dual { motion = native }
        connection += 1
        online = true
        invalidate(recenter: true)
        lastPacket = time
        lastSeq = 0
        lastStamp = -1
        lastRaw = -.infinity
        rttMs = -1
        echoTick = serial
        problem = 0
    }

    /// Apply only an authenticated choice scoped to the current screen.
    /// State transitions advance floorTick and invalidate queued old frames.
    @discardableResult
    func selectInput(_ useMotion:Bool, challenge:Int, now:Double) -> Bool {
        check(now)
        guard online && dual && !screen.live && motion != useMotion,
              challenge>=floorTick, challenge<=serial, serial-challenge<ticks.count,
              (0..<maxEcho).contains(now-ticks[challenge % ticks.count]) else { return false }
        motion=useMotion
        invalidate(recenter:true)
        lastRaw = -.infinity
        nextActionTime = -.infinity
        lastStamp = -1
        problem = 0
        return true
    }

    func detach() {
        guard online else { return }
        lost = true
        online = false
        invalidate(recenter: true)
    }

    func setState(_ next: PlayScreen, sport newSport: Int) {
        guard screen != next || sport != newSport, (0...6).contains(newSport) else { return }
        // Preserve a deliberate pedal press across the start signal.
        if !(screen == .countdown && next == .play && sport == newSport) {
            invalidate(recenter: sport != newSport)
        }
        screen = next
        sport = newSport
    }

    private func invalidate(recenter: Bool) {
        floorTick = serial + 1
        actions.removeAll(keepingCapacity: true)
        axes = Axes()
        waitingRelease = true
        if recenter { calibrated = false; grip = nil }
    }

    func check(_ time: Double) {
        guard online else { return }
        if time - lastPacket >= maxSilence {
            detach()
        } else if motion && calibrated && time - lastRaw >= maxSilence {
            lost = true
            problem = 3
            invalidate(recenter: true)
        }
    }

    func heartbeat(_ time: Double) -> String {
        check(time)
        serial += 1
        ticks[serial % ticks.count] = time
        let head = "h|\(serial)|\(screen.rawValue)|\(sport)|\(calibrated ? 1 : 0)|\(lost ? 1 : 0)|\(Int(axes.steer * 1000))|\(Int(axes.pitch * 1000))|\(problem)"
        let message = dual ? head+"|2|"+(motion ? "1" : "0") : head
        guard reportsRoute, let selectedRoutes else { return message }
        // Two extra bytes on the existing heartbeat only. The uplink,
        // sampling cadence and legacy response format remain identical.
        let full = selectedRoutes & acceptedRoutes & (1 << sport) != 0
        return message + (sport >= 5 ? "|0" : full ? "|2" : "|1")
    }

    func take(_ time: Double) -> Int {
        check(time)
        while !actions.isEmpty {
            let (action, at) = actions.removeFirst()
            if time - at < maxActionAge {
                if action == .length || action == .vehicle {
                    // After a delayed poll insist on a new heartbeat and at
                    // least one 60 Hz frame before accepting a menu edge.
                    // Apply this barrier only to menu actions. The attached
                    // controller can still switch input method immediately.
                    menuTick = serial + 1
                    nextActionTime = max(nextActionTime, time + 1.0 / 60.0)
                }
                return action.rawValue
            }
        }
        return 0
    }

    /// Returns false for structurally invalid input; stale messages are silently discarded.
    @discardableResult
    func accept(_ f: PadFrame, now: Double) -> Bool {
        check(now)
        guard f.tick >= floorTick, f.tick <= serial, serial - f.tick < ticks.count,
              f.seq > lastSeq, f.stampMicros >= lastStamp,
              (0..<maxEcho).contains(now - ticks[f.tick % ticks.count]) else { return true }
        let trick = (f.keys & 4) != 0
        if trick && (native || screen != .play || (sport != 0 && sport != 3)) { return false }
        if let selected = f.vehicleSport,
           native || screen != .menu || selected != sport || !online || lost { return true }
        if f.action == .suspend { detach(); return true }
        if !motion && f.z != 0 { return false }
        if f.tick > echoTick {
            echoTick = f.tick
            rttMs = (now - ticks[f.tick % ticks.count]) * 1000
        }
        lastPacket = now
        online = true
        lastSeq = f.seq
        let raw = f.stampMicros > lastStamp && (!motion || f.validGravity)
        lastStamp = f.stampMicros
        if raw { lastRaw = now }
        var event = PadAction.none
        defer {
            onSample?(ReceivedSample(connection: connection, received: now, frame: f, raw: raw,
                                     axes: axes, code: event.rawValue, screen: screen, sport: sport,
                                     rttMs: rttMs, motion: motion, flags: flags))
        }

        let released = f.keys == 0 && (motion || (f.x == 0 && f.y == 0))
        if released { waitingRelease = false; if problem == 1 { problem = 0 } }
        if f.action != .none && screen.allows(f.action, sport: sport) &&
            f.tick >= menuTick && now >= nextActionTime && actions.count < 6 {
            // Do not coalesce a vehicle choice and another queued menu command.
            // A vehicle change preserves the current center and route.
            if f.action == .vehicle && (!raw || !actions.isEmpty) { return true }
            if let (first, at) = actions.first,
               first == .length || first == .vehicle, now - at < maxActionAge {
                return true
            }
            if f.action == .length {
                guard acceptedRoutes & (1 << sport) != 0, !lost, released else { return true }
                // Same sport, different start. Drop queued starts and disarm
                // until the new selection is explicitly centered.
                invalidate(recenter: true)
            }
            if f.action == .calibrate {
                guard released else { problem = 1; return true }
                if motion {
                    guard now - lastRaw < 0.10, let zero = NeutralGrip(f) else { problem = 2; return true }
                    grip = zero
                }
                calibrated = true
                lost = false
                problem = 0
                axes = Axes()
                actions.removeAll(keepingCapacity: true)
                floorTick = serial + 1
            }
            let relay = f.action == .next && screen == .result
            if (!f.action.needsCenter && !relay) || (f.action == .ok && screen == .menu && !lost) || (calibrated && !lost && !waitingRelease) {
                event = f.action
                actions.append((event, now))
                nextActionTime = now + 0.085
            }
        }

        guard calibrated, !lost, !waitingRelease else { axes = Axes(); return true }
        if motion {
            guard let (x,y) = grip?.project(f) else {
                problem = 2
                lost = true
                invalidate(recenter: true)
                return true
            }
            axes.steer = x
            axes.pitch = y
        } else {
            axes.steer = min(1, max(-1, f.x * f.sensitivity))
            axes.pitch = min(1, max(-1, f.y * f.sensitivity))
        }
        axes.throttle = screen.live && (f.keys & 1) != 0 ? 1 : 0
        axes.brake = screen.live && (f.keys & 2) != 0 ? 1 : 0
        axes.trick = trick
        return true
    }
}
