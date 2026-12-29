import Network
import Foundation

@main final class Loopback {
    static var server: PhoneServer!
    static var sent = false
    static var previous = ""
    static let bridge = FileHandle(fileDescriptor: 3, closeOnDealloc: false)
    static let timer = DispatchSource.makeTimerSource(queue: .main)
    static func output(_ s: String) { print(s); fflush(stdout) }
    static func run() {
        let secure = CommandLine.arguments.contains("--motion")
        let short = CommandLine.arguments.contains("--short")
        server = PhoneServer(queue: .main, motion: secure, screen: .menu, sport: 0,
                            inviteLifetime: short ? 1.2 : 120, resumeLifetime: short ? 1.2 : 120)
        if CommandLine.arguments.contains("--full-routes") {
            server.gate.routeMask=31
            server.gate.selectedRoutes=31
        }
        let test = LocalAddress(ip: .loopback, mask: [255,0,0,0])
        server.start(on: test)
        timer.setEventHandler {
            if let qr = server.qr, !sent {
                sent = true
                guard let decoded = Scanner.read(qr) else { output("FAIL QR decode");exit(3) }
                output("QR OK")
                bridge.write(Data((decoded + "\n").utf8))
            }
            let t = PadClock.now
            let gate = server.gate
            gate.check(t)
            let a = gate.axes
            let state = "\(server.flags) \(gate.screen.rawValue) \(gate.sport) \(Int(a.steer*100)) \(Int(a.pitch*100)) \(Int(a.throttle)) \(Int(a.brake)) \(gate.problem) \(a.trick ? 1 : 0)"
            if previous != state {
                previous = state
                output("state " + state)
            }
            var code = gate.take(t)
            while code != 0 {
                output("action \(code)")
                code = gate.take(t)
            }
        }
        timer.schedule(deadline:.now(),repeating:.milliseconds(5))
        timer.resume()
        DispatchQueue.global().async {
            while let line = readLine() {
                let f = line.split(separator: " ").compactMap { Int($0) }
                DispatchQueue.main.async {
                    if f.count == 2, let screen = PlayScreen(rawValue: f[0]) { server.setState(screen, sport: f[1]) }
                    else if line == "stop" { server.stop();exit(0) }
                }
            }
            DispatchQueue.main.async { server.stop(); exit(0) }
        }
    }
    static func main() {
        run()
        dispatchMain()
    }
}
