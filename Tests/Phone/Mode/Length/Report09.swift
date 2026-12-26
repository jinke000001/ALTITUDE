import Foundation

@main enum Report09 {
    static var checked=0,beatCount=0,frames=0
    static func test(_ ok:Bool,_ name:String,line:Int=#line) {
        checked+=1
        if !ok {print("FAIL",line,name);exit(2)}
    }
    static func main(){
        for requested in [true,false] {
            for announced in [true,false] {
                for native in [true,false] {
                    for mask in 0...31 {
                        let g=InputGate(motion:native,screen:.menu,sport:0)
                        g.routeMask=mask;g.allowSwitch=true
                        g.selectedRoutes=announced ? 0:nil
                        var now=0.0,serial=0
                        for eligible in [requested,!requested] {
                            g.attach(now,negotiated:native,length:true,wing:true,route:eligible)
                            let negotiated=announced&&eligible
                            for sport in 0...6 {
                                for screen in 0...5 {
                                    for full in [false,true] {
                                        for reverse in [false,true] {
                                            let id=reverse ? 6-sport:sport
                                            g.setState(PlayScreen(rawValue:screen)!,sport:id)
                                            if announced {g.selectedRoutes=full ? mask:0}
                                            now+=0.00004;serial+=1
                                            let raw=g.heartbeat(now);beatCount+=1
                                            let fields=raw.split(separator:"|").dropFirst().compactMap{Int($0)}
                                            let count=(native ? 10:8)+(negotiated ? 1:0)
                                            let expected=negotiated && id<5 ? (full && mask & (1<<id) != 0 ? 2:1) : 0
                                            test(fields.count==count && fields[0]==serial,"heartbeat unchanged")
                                            if negotiated {test(fields.last==expected,"incorrect confirmed route")}
                                            if native {
                                                let sample=PadDisplay(fields,mask:mask,reportsRoute:negotiated)
                                                test(sample?.reportedRoute==expected,"display decode")
                                                test(sample?.sport==id && sample?.screen==screen,"wrong sports screen")
                                                test(PadDisplay(fields,mask:mask,reportsRoute:!negotiated)==nil,"capability mismatch")
                                            }
                                        }
                                    }
                                }
                            }
                            g.detach()
                        }
                    }
                }
            }
        }
        for id in 0...6 {
            for value in -3...5 {
                let data=[1,0,id,0,0,0,0,0,2,0,value]
                let expected=id<5 ? (value==1 || value==2) : value==0
                test((PadDisplay(data,mask:31,reportsRoute:true) != nil)==expected,"invalid route number")
                if value==2 {test(PadDisplay(data,mask:0,reportsRoute:true)==nil,"full outside mask")}
            }
        }
        for native in [true,false] {
            let a=InputGate(motion:native,screen:.menu,sport:0)
            let b=InputGate(motion:native,screen:.menu,sport:0)
            func sample(_ g:InputGate,_ n:Int,_ t:Double,_ tap:Int,_ tick:Int){
                let v=native ? "-0.8|0|-0.6" : "0|0|0"
                let actual=tap==0 && n>2 ? (native ? "-0.765|0.235|-0.6" : "0.50|-0.74|0") : v
                let pedals=tap==0 && n>2 ? 1:0
                guard let packet=PadFrame("p|\(tick)|\(n)|\(1000+n)|\(actual)|\(pedals)|\(tap)|100") else{print("FAIL invalid synthetic packet",n);exit(3)}
                test(g.accept(packet,now:t),"sensor sample")
            }
            for g in [a,b] {
                g.allowSwitch=true;g.routeMask=31;g.selectedRoutes=0
                g.attach(0,negotiated:native,length:true,wing:true,route:g===b)
            }
            for n in 1...18001 {
                let now=Double(n)/60
                if n==2 {a.setState(.play,sport:0);b.setState(.play,sport:0)}
                if n%120==0 {b.selectedRoutes=(n/120)%2}
                if n==1 || n==2 || n%2==0 {
                    let legacy=a.heartbeat(now)
                    let enhanced=b.heartbeat(now)
                    test(enhanced.hasPrefix(legacy+"|") && enhanced.utf8.count==legacy.utf8.count+2,"added bytes")
                }
                sample(a,n,now,n==1 ? 8:0,a.serial)
                sample(b,n,now,n==1 ? 8:0,a.serial)
                test(a.take(now)==b.take(now),"action changed")
                test(a.axes.steer==b.axes.steer && a.axes.pitch==b.axes.pitch && a.axes.throttle==b.axes.throttle &&
                     a.axes.brake==b.axes.brake && a.flags==b.flags && a.lastRaw==b.lastRaw,"input changed")
                if n>2 {test(a.axes.throttle==1 && abs(a.axes.steer)>0.15,"stream not active")}
                frames+=1
            }
        }
        print("PASS",checked,"checks",beatCount,"capability beats",frames,"identical sensor rows in paired simulations.")
        print("Exactly 2 extra downstream bytes on each negotiated heartbeat. No real time, physical iPhone or transport claims.")
    }
}
