import Foundation
@main enum FakePlayer {
    static func require(_ ok:Bool,line:Int=#line){
        if !ok {print("FAIL simulated player fixture at line",line);fflush(stdout);exit(2)}
    }
    static func main(){
        let project=FileManager.default.currentDirectoryPath
        let app=project+"/.work/Phone/player-check/ALTITUDE.app"
        let path=project+"/Evidence/Phone/player-check-synthetic"
        let id="local.zheyun.altitude.padqa"
        let args=["ALTITUDE","-altGuest","1","-altPadQA","1","-altRecord","1","-altOut",path,"-altTell","1","-altPadRouteMask","1"]
        require(QAHost.permitted(2,0,args:args,app:app,identifier:id))
        var batch=args+["-batchmode"]
        batch[batch.firstIndex(of:"-altPadRouteMask")!+1]="31"
        require(!QAHost.permitted(2,0,args:batch,app:app,identifier:id))
        batch[batch.firstIndex(of:"-altTell")!+1]="0"
        require(QAHost.permitted(2,0,args:batch,app:app,identifier:id))
        require(!QAHost.permitted(2,0,args:Array(batch.dropLast()),app:app,identifier:id))
        for flags in [["-batchmode"],["-altPadManualFocus"],["-altShots","1"],["-altMovie","1"],["-altTell","1"]] {
            require(!QAHost.permitted(2,0,args:batch+flags,app:app,identifier:id))
        }
        for i in 1..<args.count {
            var missing=args
            missing.remove(at:i)
            if i%2==0 {missing[i-1]="-unrelated"}
            require(!QAHost.permitted(2,0,args:missing,app:app,identifier:id))
        }
        require(!QAHost.permitted(2,0,args:args,app:app,identifier:"local.zheyun.altitude"))
        require(!QAHost.permitted(2,0,args:args,app:project+"/Builds/0.1.31/ALTITUDE.app",identifier:id))
        require(!QAHost.permitted(1,0,args:args,app:app,identifier:id))
        require(!QAHost.permitted(0,0,args:args,app:app,identifier:id))
        require(!QAHost.permitted(2,2,args:args,app:app,identifier:id))
        require(!QAHost.permitted(2,0,args:args+["-altGuest","1"],app:app,identifier:id))
        require(!QAHost.permitted(2,0,args:args+["-altRun","demo"],app:app,identifier:id))
        for invalid in ["0","-1","99","32","01"] {
            var changed=args;changed[changed.count-1]=invalid
            require(!QAHost.permitted(2,0,args:changed,app:app,identifier:id))
        }
        print("PASS QA guards, reserved mode, flags, masks and paths checked")
        let route=[0,1,2,3,4,6,5]
        for (mask,focus) in [(1,false),(1,true),(3,false),(11,true),(15,false),(16,false),(31,true),(31,false)] {
        for initial in route {
            var probe=args
            probe[probe.count-1]=String(mask)
            if focus {probe.append("-altPadManualFocus")}
            let server=QAHost(queue:.main,motion:true,screen:.menu,sport:initial,args:probe)
            let gate=server.gate
            gate.allowSwitch=true;gate.routeMask=mask;gate.selectedRoutes=0
            var atlas=false,long=0,choices=0
            var blocked=0,restored=0
            var renderGap=0.0
            var starts=0,lost=0,pauses=0,resume=0,switches=0,center=0
            var motion=true
            var used=Set<String>()
            var countdown=0.0
            server.begin(0)
            for i in 0..<9900 {
                let now=Double(i)/60
                if now>=renderGap {server.polled(now)}
                server.tick(now)
                if now<renderGap {continue}
                if blocked>0 && restored==0 {
                    require(gate.screen == .pause && gate.axes.neutral && gate.take(now)==0)
                    if i-blocked>150 {server.setState(.play,sport:gate.sport);restored=i}
                    continue
                }
                if focus && blocked==0 && gate.screen == .play && gate.sport==0 && now-countdown>0.15 {
                    server.setState(.pause,sport:0);blocked=i;continue
                }
                if gate.motion != motion {switches+=1;motion=gate.motion}
                if gate.screen == .play && gate.axes.throttle > 0.5 {
                    used.insert(String(gate.sport)+(gate.motion ? "m":"t"))
                }
                if gate.screen == .countdown && now>=countdown {server.setState(.play,sport:gate.sport)}
                if (!gate.calibrated || gate.lost) && (gate.screen == .pause || gate.screen == .play) {
                    if !gate.online {lost+=1}
                    server.setState(.lost,sport:gate.sport)
                }
                let action=gate.take(now)
                server.consumed(action,at:now)
                switch action {
                case 2:
                    server.setState(.menu,sport:route[(route.firstIndex(of:gate.sport)!+1)%7])
                case 11:
                    require(atlas && !gate.calibrated && gate.axes.neutral && gate.screen == .menu && mask & (1<<gate.sport) != 0)
                    long ^= 1<<gate.sport;gate.selectedRoutes=long;choices+=1;renderGap=now+1.45
                case 3:
                    require(gate.calibrated && !gate.lost)
                    if gate.screen == .menu {
                        require(long==(mask & (1<<gate.sport)));atlas=false
                        starts+=1;server.setState(.countdown,sport:gate.sport);countdown=now+3}
                    else {resume+=1;server.setState(.play,sport:gate.sport)}
                case 4:pauses+=1;server.setState(.pause,sport:gate.sport)
                case 7:
                    if gate.screen == .menu {atlas.toggle()} else {atlas=true}
                    server.setState(.menu,sport:gate.sport)
                case 8:center+=1
                case 0:break
                default:require(false)
                }
            }
            print("Synthetic ticks",mask,initial,focus,starts,pauses,resume,switches,lost,center,choices,used.count,gate.sport,gate.screen)
            require((restored>0)==focus && long==0 && choices==2*mask.nonzeroBitCount)
            fflush(stdout)
            require(starts==5 && pauses==15 && resume==11 && switches==10 && lost==1 && center==17+mask.nonzeroBitCount && used.count==10 && gate.sport==5 && gate.screen == .menu && gate.online)
        }
        }
        print("PASS 56 scripted cases incl. double changes on atlas, 1.45 s loading stalls and manual foreground resume. No Player or network.")
    }
}
