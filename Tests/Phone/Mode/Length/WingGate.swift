import Foundation

/// Full, partial and legacy route capabilities. No WebView, sockets or device.
@main enum WingGate {
    static var checks=0
    static func check(_ ok:Bool,_ label:String){
        checks+=1
        if !ok {print("FAIL",label);exit(2)}
    }
    static func main(){
        let invalid=[["0"],["16"],["01"],["-1"],["31"],["3","3"],[""],["+1"]]
        let badWing=[["0"],["01"],["1","1"],[""],["17"],["+1"],["yes"]]
        for mask in 0...31 {
            let low=mask & 15
            let base=low>0 ? [String(low)] : []
            let wing=mask>=16 ? ["1"] : []
            check(PadDisplay.negotiatedRoutes(dual:true,base:base,wing:wing)==mask,"matching offer")
            check(PadDisplay.negotiatedRoutes(dual:false,base:base,wing:wing)==0,"single-mode offer")
            for list in invalid {
                check(PadDisplay.negotiatedRoutes(dual:true,base:list,wing:wing)==0,"unknown length")
            }
            for list in badWing {
                check(PadDisplay.negotiatedRoutes(dual:true,base:base,wing:list)==low,"malformed wing preserves old routes")
            }
            for native in [true,false] {
                for first in [true,false] {
                    let gate=InputGate(motion:native,screen:.menu,sport:0)
                    gate.routeMask=mask;gate.allowSwitch=true
                    var t=0.0,seq=0
                    func offer(_ code:Int) {
                        t+=0.115;seq+=1;_=gate.heartbeat(t)
                        let gravity=gate.motion ? "-0.8|0|-0.6" : "0|0|0"
                        let body="p|\(gate.serial)|\(seq)|\(seq)|\(gravity)|0|\(code)|100"
                        check(gate.accept(PadFrame(body)!,now:t),"valid input")
                    }
                    for current in [first,!first] {
                        gate.attach(t,negotiated:native,length:true,wing:current)
                        let allowed=current ? mask:low
                        check(gate.lengthEnabled==(allowed != 0),"no legacy privilege leakage after reconnect")
                        for motion in (native ? [true,false]:[false]) {
                            if gate.motion != motion {
                                _=gate.heartbeat(t)
                                check(gate.selectInput(motion,challenge:gate.serial,now:t),"switch in menu")
                            }
                            for sport in 0...6 {
                                gate.setState(.menu,sport:sport)
                                offer(8)
                                check(gate.calibrated && gate.take(t)==8 && gate.axes.neutral,"fresh center")
                                for screen in 0...5 {
                                    gate.setState(PlayScreen(rawValue:screen)!,sport:sport)
                                    offer(11)
                                    let ok=screen==0 && (allowed & (1<<sport)) != 0
                                    check(gate.take(t)==(ok ? 11:0) && gate.take(t)==0,"screen or mask mismatch")
                                    check(!gate.lost && gate.axes.neutral && gate.calibrated != ok,"selection disarm")
                                    if ok {offer(8);check(gate.take(t)==8 && gate.calibrated,"fresh center after length")}
                                }
                            }
                            gate.setState(.menu,sport:0)
                        }
                        gate.detach()
                    }
                }
            }
        }
        print("PASS",checks,"header validation, all masks and layouts, switches, legacy fallback and reconnect.")
    }
}
