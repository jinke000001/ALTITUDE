import Foundation

@main enum ChoiceGate {
    static var checks=0
    static func check(_ ok:Bool,_ label:String) {
        checks+=1
        if !ok {print("FAIL",label);exit(1)}
    }
    static func offer(_ g:InputGate,_ n:Int,_ action:Int,_ now:Double,keys:Int=0,turn:Double=0,tick:Int?=nil) {
        let t:Int
        if let prior=tick { t=prior }
        else { _=g.heartbeat(now); t=g.serial }
        let x=g.motion ? -0.8:turn, y=g.motion ? 0.0:0.0, z=g.motion ? -0.6:0.0
        let text="p|\(t)|\(n)|\(100000+n)|\(x)|\(y)|\(z)|\(keys)|\(action)|100"
        check(g.accept(PadFrame(text)!,now:now),"sample accepted")
    }
    static func device(native:Bool,sport:Int,mask:Int=15,screen:PlayScreen = .menu,dual:Bool=true,agreed:Bool=true)->InputGate {
        let g=InputGate(motion:native,screen:screen,sport:sport)
        g.allowSwitch=dual;g.routeMask=mask
        g.attach(0,negotiated:dual,length:agreed)
        return g
    }
    static func main() {
        check(PadAction.mode.rawValue==9 && PadAction.suspend.rawValue==10 && PadAction.length.rawValue==11,"stable codes")
        check(PadFrame("p|1|1|1|0|0|0|0|12|100")==nil,"unknown code")
        var accepted=0,denied=0
        for native in [false,true] {
            for mask in -1...16 {
                for screen in (0...5).compactMap(PlayScreen.init(rawValue:)) {
                    for id in 0...6 {
                        for agreed in [false,true] {
                            let g=device(native:native,sport:id,mask:mask,screen:screen,agreed:agreed)
                            offer(g,1,8,0.01)
                            check(g.calibrated && g.take(0.01)==8,"first calibration")
                            offer(g,2,11,0.12)
                            let allowed=agreed && (1...15).contains(mask) && screen == .menu && id<4 && mask & (1<<id) != 0
                            if allowed {
                                accepted+=1
                                check(g.take(0.12)==11 && !g.calibrated && !g.lost && g.online && g.axes.neutral && g.connection==1,"permitted and disarmed")
                            } else {
                                denied+=1
                                check(g.take(0.12)==0 && g.calibrated && !g.lost && g.online,"unsupported path")
                            }
                            check(g.take(0.12)==0,"one edge")
                        }
                    }
                }
            }
            for stay in [false,true] {
                let g=device(native:native,sport:0)
                offer(g,1,8,0.01)
                check(g.take(0.01)==8,"fresh start")
                offer(g,2,11,0.11,keys:1)
                offer(g,3,11,0.21,keys:3)
                check(g.take(0.21)==0 && g.calibrated,"pressed control cannot change route")
                if !native {
                    offer(g,4,11,0.25,turn:0.8)
                    check(g.take(0.25)==0 && g.calibrated,"touch release before route change")
                }
                offer(g,5,3,0.31)
                offer(g,6,11,0.41)
                offer(g,7,3,0.51,tick:g.serial)
                check(!g.calibrated && g.axes.neutral,"cleared old selection")
                if stay {
                    check(g.take(0.51)==11 && g.take(0.51)==0,"old play rejected, stale tick discarded")
                    offer(g,8,8,0.55)
                    check(g.take(0.55)==8 && g.calibrated,"new center")
                    offer(g,9,3,0.66)
                    check(g.take(0.66)==3,"deliberate continue")
                } else {
                    g.setState(.menu,sport:1)
                    check(g.take(0.51)==0 && !g.calibrated,"invalidate across sport change")
                }
            }
            let g=device(native:native,sport:1)
            offer(g,1,11,0.01)
            g.detach()
            check(!g.online && g.lost && g.axes.neutral && g.take(0.01)==0,"disconnect flushes length")
            g.attach(1.2,negotiated:true,length:true)
            offer(g,1,11,1.21)
            check(g.lost && g.take(1.21)==0,"locked after reconnect")
            offer(g,2,8,1.31)
            check(g.take(1.31)==8 && !g.lost,"reconnect recenter")
            offer(g,3,11,1.41)
            check(g.take(1.41)==11 && !g.calibrated,"length available after recovery")
            if native {
                let old=device(native:true,sport:0,dual:false)
                offer(old,1,11,0.01)
                check(old.take(0.01)==0 && !old.lengthEnabled,"old native host cannot negotiate route changes")
                let newer=device(native:true,sport:0)
                offer(newer,1,11,0.01)
                _=newer.heartbeat(0.02)
                check(newer.selectInput(false,challenge:newer.serial,now:0.02),"new input")
                check(newer.take(0.02)==0 && !newer.calibrated && !newer.motion,"channel swap flushes choice")
            }
        }
        check(accepted==64,"64 available cells")
        print("PASS",checks,"checks including",accepted,"allowed and",denied,"blocked source-mask-screen-sport cells. No network.")
    }
}
