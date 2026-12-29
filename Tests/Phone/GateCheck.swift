import Foundation
import Network

/// Deterministic tests of the application's own parser and input policy.
/// No listeners, system settings or device access.
@main final class GateCheck {
    static var checks = 0
    static func expect(_ ok: Bool, _ name: String, _ line: UInt = #line) {
        guard ok else { print("FAIL line \(line): \(name)"); exit(2) }
        checks += 1
    }

    static func packet(_ tick:Int, _ seq:Int, _ stamp:Int,
                       _ x:Double=0, _ y:Double=0, _ z:Double=0,
                       keys:Int=0, action:Int=0, sensitivity:Int=100) -> PadFrame {
        PadFrame("p|\(tick)|\(seq)|\(stamp)|\(x)|\(y)|\(z)|\(keys)|\(action)|\(sensitivity)")!
    }
    static func angle(_ tick:Int,_ seq:Int,_ roll:Double,_ pitch:Double,
                      side:Double=1, keys:Int=0, action:Int=0, sense:Int=100) -> PadFrame {
        let a = roll * Double.pi / 180, b = pitch * Double.pi / 180
        return packet(tick,seq,seq,-side*cos(b)*cos(a),-side*cos(b)*sin(a),sin(b),keys:keys,action:action,sensitivity:sense)
    }

    static func parser() {
        for part in ["NaN","Inf","-inf","1.2","-1.2","","nil","1e400"] {
            expect(PadFrame("p|1|2|3|\(part)|0|0|0|0|100")==nil, "invalid axis")
        }
        for entry in [
            "","x|1|2|3|0|0|0|0|0|100","p|1|2|3|0|0|0|0|0|100|",
            "p|1|2|3|0|0|0|4|0|100","p|1|2|3|0|0|0|1|12|100",
            "p2|1|2|3|0|0|0|3|0|100","p2|1|2|3|0|0|0|8|0|100",
            "p|1|2|3|0|0|0|0|12|100","p2|1|2|3|0|0|0|4|12|100",
            "v1|1|2|3|0|0|0|0|12|100","v0|1|2|3|0|0|0|0|3|100",
            "v0|1|2|3|0.1|0|0|0|12|100","v3|1|2|3|0|0|0|1|12|100",
            "p|1|2|3|0|0|0|1|8|141","p|1|2|3|0|0|0|1|8|59",
            "p|1|2|-1|0|0|0|1|8|100","p|1|0|1|0|0|0|1|8|100",
            "p|0|2|1|0|0|0|1|8|100","p|1|2|3|0|0|0|0|0"
        ] { expect(PadFrame(entry)==nil,"invalid input fields") }
        let key = LinkTransport.secret()
        for ip in ["10.2.3.4","192.168.10.99","172.16.1.22","172.31.254.201"] {
            expect(NativeInvite("ALTITUDE1|\(ip)|53001|\(key)") != nil, "private LAN only")
        }
        for ip in ["127.0.0.1","0.0.0.0","169.254.1.1","172.15.1.1","172.32.1.1","192.0.2.1",
                   "198.51.100.1","fe80::1","device.local","012.0.0.1","10.256.1.1","10.128..1"] {
            expect(NativeInvite("ALTITUDE1|\(ip)|53001|\(key)")==nil,"invalid network")
        }
        expect(NativeInvite("ALTITUDE1|10.3.2.9|80|\(key)")==nil,"reserved port")
        expect(NativeInvite("ALTITUDE1|10.3.2.9|50000|\(key.dropLast())")==nil,"invalid length")
        expect(NativeInvite("ALTITUDE1|10.3.2.9|50000|\(key)|")==nil,"extra field")
        let local = LocalAddress(ip:IPv4Address("192.168.84.12")!,mask:[255,255,255,0])
        expect(local.allows(.hostPort(host:.ipv4(IPv4Address("192.168.84.3")!),port:50000)),"same network")
        expect(!local.allows(.hostPort(host:.ipv4(IPv4Address("192.168.85.3")!),port:50000)),"wrong network")
        expect(!local.allows(.hostPort(host:.ipv6(.loopback),port:50000)),"IPv4 only")
        expect(!local.allows(.hostPort(host:.name("device.local",nil),port:50000)),"numeric endpoints only")
        print("PASS domain checks, private address range and local subnet")
    }

    static func filtering() {
        let g = InputGate(motion:false,screen:.menu,sport:0)
        let zero = 1600.0
        func tick(_ ms:Double)->Int {
            _ = g.heartbeat(zero+ms/1000)
            return g.serial
        }
        func at(_ ms:Double)->Double {zero+ms/1000}
        g.attach(zero)
        g.accept(packet(tick(0),1,1,action:2),now:at(2))
        expect(g.take(at(3))==2 && g.take(at(4))==0,"one menu next edge")
        g.accept(packet(tick(90),2,2,action:3),now:at(91))
        expect(g.take(at(92))==3,"menu selection allowed before centering")
        g.setState(.lost,sport:1)
        g.accept(packet(tick(180),3,3,action:3),now:at(181))
        expect(g.take(at(182))==0,"resume needs center")
        g.accept(packet(tick(200),4,4,keys:1,action:8),now:at(201))
        expect(g.flags==1 && g.problem==1 && g.axes.neutral,"no calibration while pressing gas")
        g.accept(packet(tick(212),5,5,0.25,action:8),now:at(213))
        expect(!g.calibrated && g.axes.neutral,"no calibration while steering")
        g.accept(packet(tick(225),6,6,action:8),now:at(226))
        expect(g.flags==3 && g.problem==0 && g.take(at(227))==8,"calibration requires release")
        let floor=g.serial
        g.setState(.countdown,sport:1)
        g.accept(packet(floor,7,7,keys:3),now:at(230))
        expect(g.axes.neutral && g.lastPacket==at(226),"old-screen packet ignored")
        g.accept(packet(tick(240),8,8,keys:3),now:at(241))
        expect(g.axes.neutral,"no inherited pedals")
        g.accept(packet(tick(245),9,9),now:at(246))
        g.accept(packet(tick(250),10,10,0.9,0.6,keys:1,sensitivity:125),now:at(251))
        expect(g.axes.steer==1 && g.axes.pitch==0.75 && g.axes.throttle==1 && g.axes.brake==0,"independent axes")
        let fresh=g.serial
        g.setState(.play,sport:1)
        expect(g.axes.throttle==1,"held during countdown")
        for row in [packet(fresh,10,11),packet(fresh,9,12),packet(fresh,11,9),packet(fresh+2,13,13)] {
            g.accept(row,now:at(265))
            expect(g.axes.throttle==1 && g.lastPacket==at(251),"duplicate, old sequence/stamp, or future heartbeat")
        }
        g.accept(packet(fresh,14,14),now:at(412))
        expect(g.axes.throttle==1 && g.lastPacket==at(251),"stale heartbeat rejected")
        g.accept(packet(tick(420),15,15,action:9),now:at(421))
        expect(g.axes.neutral && g.take(at(422))==0,"no mode switch during play")
        g.accept(packet(tick(440),16,16,keys:2,action:4),now:at(441))
        expect(g.axes.brake==1,"brake")
        g.accept(packet(tick(450),17,17,keys:2,action:4),now:at(451))
        expect(g.take(at(452))==4 && g.take(at(453))==0,"action debounce")
        g.accept(packet(tick(550),18,18,keys:1,action:5),now:at(551))
        g.accept(packet(tick(690),19,19,keys:1),now:at(691))
        expect(g.take(at(780))==0,"old edge expires while connected")
        g.check(at(909))
        expect(g.flags==3 && g.axes.throttle==1,"within watchdog")
        g.check(at(912))
        expect(g.flags==4 && g.axes.neutral && g.take(at(915))==0,"silence clears axes and events")
        let pre=g.serial
        g.attach(at(950))
        g.accept(packet(pre,20,20,keys:1,action:3),now:at(951))
        expect(g.flags==5 && g.lastPacket==at(950) && g.axes.neutral,"no input from old epoch")
        g.accept(packet(tick(960),1,0,keys:1),now:at(961))
        expect(g.flags==5 && g.axes.neutral,"reconnect stays locked")
        g.accept(packet(tick(970),2,1,action:8),now:at(971))
        expect(g.flags==3 && g.take(at(972))==8 && g.axes.neutral,"explicit center after reconnect")
        g.setState(.play,sport:6)
        expect(g.flags==1 && g.axes.neutral,"changing sport discards center")
        g.setState(.menu,sport:7)
        expect(g.screen == .play && g.sport==6,"ignore unsupported sport")
        g.accept(packet(tick(980),3,2,keys:2,action:10),now:at(981))
        expect(g.flags==4 && g.axes.neutral,"background suspension clears input")
        print("PASS menu before calibration, held keys, countdown, stale epochs, action age, watchdog and sport release")
    }

    static func motion() {
        var turns=0, returns=0
        var drift=0.0
        for side in [1.0,-1.0] {
            let g = InputGate(motion:true,screen:.play,sport:5)
            let baseRoll=side*5.7, basePitch = -33.4
            var t=100.0, seq=0
            func step(_ roll:Double,_ pitch:Double,_ key:Int=0,_ action:Int=0) {
                t += 1.0/60
                seq+=1
                _ = g.heartbeat(t)
                g.accept(angle(g.serial,seq,roll + baseRoll,pitch + basePitch,side:side,keys:key,action:action),now:t+0.002)
            }
            g.attach(t)
            step(0,0,0,8)
            expect(g.take(t+0.005)==8 && g.flags==3,"neutral grip")
            for i in 0..<3600 {
                step(0.72*cos(0.1*Double(i)),0.95*sin(0.11*Double(i)))
                drift=max(drift,abs(g.axes.steer),abs(g.axes.pitch))
                expect(g.axes.neutral,"synthetic small movement below deadzone")
            }
            for i in 0..<20 {
                let sign = i.isMultiple(of:2) ? 1.0 : -1.0
                step(30*sign,0,1)
                expect(g.axes.steer*sign>0.69 && g.axes.pitch==0 && g.axes.throttle==1,"turn sign and separation")
                step(0,15*sign,2)
                expect(g.axes.pitch*sign>0.65 && g.axes.steer==0 && g.axes.brake==1,"pitch sign and separation")
                step(30*sign,-15*sign,3)
                expect(g.axes.steer*sign>0.69 && g.axes.pitch*sign < -0.65 && g.axes.throttle==1 && g.axes.brake==1,"two axes plus both pedals")
                turns+=1
                step(0,0)
                if g.axes.neutral { returns+=1 }
            }
            step(20,0,1)
            for j in 1...6 {
                t += 0.04
                _ = g.heartbeat(t)
                let old=angle(g.serial,seq,baseRoll+20,basePitch,side:side)
                g.accept(packet(g.serial,seq+j,seq,old.x,old.y,old.z,keys:1),now:t+0.002)
            }
            expect(g.online && g.problem==3 && g.lost && g.axes.neutral && !g.calibrated,"repeated sensor timestamp cannot keep axes active")
            g.detach();g.attach(t+0.005)
            step(0,0,0,8)
            expect(g.flags==3,"recenter after sensor gap")
            step(0,-56,1)
            expect(g.flags==5 && g.axes.neutral,"nearly flat after calibration pauses controls")
        }
        expect(turns==40 && returns==40,"all returns")
        print("PASS synthetic both landscape orientations, turns=\(turns) returns=\(returns), peak small-angle input=\(drift), stale-sensor and invalid grip lock")
    }

    static func trickPedal() {
        for s in 0...6 {
            let g=InputGate(motion:false,screen:.play,sport:s)
            g.attach(0)
            func press(_ seq:Int,_ mask:Int)->Bool {
                let time=Double(seq)*0.01
                _=g.heartbeat(time)
                let frame=PadFrame("p2|\(g.serial)|\(seq)|\(seq)|0|0|0|\(mask)|0|100")!
                return g.accept(frame,now:time+0.001)
            }
            let allowed=s==0 || s==3
            expect(press(1,4)==allowed && g.axes.neutral,"only the selected sports accept the extra bit, none before calibration")
            if !allowed { continue }
            _=g.heartbeat(0.02)
            g.accept(packet(g.serial,2,2,action:8),now:0.021)
            expect(press(3,7) && g.axes.trick && g.axes.throttle==1 && g.axes.brake==1,"all three pedals independent")
            expect(press(4,4) && !g.axes.neutral && g.axes.throttle==0 && g.axes.brake==0,"trick alone")
            g.check(0.30)
            expect(g.lost && g.axes.neutral,"watchdog releases trick")
        }
        for native in [true,false] {
            let g=InputGate(motion:native,screen:native ? .play : .countdown,sport:0)
            g.attach(0)
            _=g.heartbeat(0.01)
            let f=PadFrame("p2|1|1|1|0|0|0|4|0|100")!
            expect(!g.accept(f,now:0.011) && g.axes.neutral,"native and countdown reject extended pedal")
        }
        print("PASS touch-only trick, legacy mask, sport guards, simultaneous pedals and watchdog")
    }

    static func vehicleSelection() {
        func request(_ g:InputGate,_ sport:Int,_ seq:Int,_ at:Double) {
            _=g.heartbeat(at)
            let frame=PadFrame("v\(sport)|\(g.serial)|\(seq)|\(seq)|0|0|0|0|12|100")!
            expect(g.accept(frame,now:at),"valid request")
        }
        for native in [false,true] {
            for screen in (0...5).compactMap(PlayScreen.init(rawValue:)) {
                for sport in 0...6 {
                    for selected in [0,3] {
                        let g=InputGate(motion:native,screen:screen,sport:sport)
                        g.attach(0)
                        request(g,selected,1,0.01)
                        let allowed = !native && screen == .menu && sport == selected
                        expect(g.take(0.011)==(allowed ? 12 : 0) && g.axes.neutral,"match web menu and sport")
                    }
                }
            }
        }
        let g=InputGate(motion:false,screen:.menu,sport:0)
        g.routeMask=31
        g.attach(0,length:true)
        func edge(_ seq:Int,_ action:Int,_ at:Double) {
            _=g.heartbeat(at)
            g.accept(packet(g.serial,seq,seq,action:action),now:at)
        }
        request(g,0,1,0.01)
        request(g,0,2,0.11)
        edge(3,3,0.15)
        expect(g.take(0.16)==12 && g.take(0.16)==0,"one change only, no queued start")
        edge(4,11,0.22)
        request(g,0,5,0.32)
        expect(g.take(0.32)==11 && g.take(0.32)==0,"length retains priority")
        edge(6,2,0.42)
        request(g,0,7,0.52)
        expect(g.take(0.52)==2 && g.take(0.52)==0,"queued sport change cannot switch vehicle")
        request(g,0,8,0.62)
        g.setState(.menu,sport:3)
        expect(g.take(0.63)==0,"sport swap drops unconsumed action")
        request(g,3,9,0.72)
        g.detach()
        expect(g.take(0.73)==0,"disconnect flushes unconsumed action")
        g.attach(0.80)
        request(g,3,1,0.81)
        expect(g.take(0.81)==0 && g.lost,"reconnect locked")
        edge(2,8,0.90)
        expect(g.take(0.90)==8 && !g.lost,"recenter after reconnect")
        request(g,3,3,1.00)
        expect(g.take(1.00)==12 && g.calibrated && g.axes.neutral,"preserve calibration")
        print("PASS vehicle selection scoping, queue barriers, disconnect, recovery and calibration")
    }

    static func main() {
        print("SIM deterministic gate tests. No phone, radio, elapsed wall time or Unity.")
        parser();filtering();motion();trickPedal();vehicleSelection()
        print("PASS \(checks) assertions")
    }
}
