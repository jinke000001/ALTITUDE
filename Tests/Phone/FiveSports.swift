import AppKit
import SwiftUI
import WebKit

/// Same Mac only, simulated movement on the real local page and native transport.
/// Never store a URL, QR, invitation or raw page error.
@main final class FiveSports {
    static let api=Plugin(),pad=MotionSession()
    static let series=ProcessInfo.processInfo.environment["SERIES"] ?? "five"
    static let title=["雨夜拉力","高山滑雪","山地车速降","峡谷轻型机","翼装飞行","校准","驾驶练习"]
    static let route=["回声公路","雪碗回转","金松木道","逆流","穿石门","双轴练习","试车场"]
    static let left=["刹车","刹车","减速","减速","减速","左键","刹车"]
    static let right=["油门","收身","压车","加速","开伞","右键","油门"]
    static var orientation=1.0,roll=0.0,pitch=0.0
    static let timer=DispatchSource.makeTimerSource(flags:[.strict],queue:.main)
    static var window:NSPanel!,web:WKWebView!,motion=true
    static var t:Double {ProcessInfo.processInfo.systemUptime}
    static var errors=0
    static var neutral:Bool {api.values[0...3].allSatisfy{$0==0}}
    static func log(_ s:String){print(s);fflush(stdout)}
    static func check(_ ok:Bool,_ reason:String) {
        if !ok {errors+=1;log("FAIL "+reason)}
    }
    static func require(_ ok:Bool,_ reason:String) {
        if !ok {log("FAIL "+reason+" flags=\(api.flags) axes=\(Array(api.values[0...3]))");pad.stop();api.close();exit(3)}
    }
    static func wait(_ ms:Int) async {try? await Task.sleep(nanoseconds:UInt64(ms)*1_000_000)}
    @MainActor static func until(_ name:String,_ ok:()->Bool) async {
        let at=t
        while !ok() {require(t-at<2.5,name);await wait(6)}
    }
    @MainActor static func js(_ statement:String) async -> String {
        do {
            let result=try await web.evaluateJavaScript("String((()=>{"+statement+"})())")
            return result as? String ?? ""
        } catch {
            require(false,"WebKit code=\((error as NSError).code)")
            return ""
        }
    }
    @MainActor static func action(_ n:Int,_ id:String) async {
        await wait(106)
        if motion {pad.tap(n)} else {_=await js("document.getElementById('\(id)').click()")}
        await until("missing \(id) action \(n)"){api.take()==Int32(n)}
        require(api.take()==0,"one action edge")
    }
    @MainActor static func feed(){
        guard motion && pad.phase == .online else {return}
        let a=roll * .pi/180,b=(pitch-34) * .pi/180
        pad.update(gravity:MotionSample(stampMicros:Int(t*1e6),
             x:-orientation*cos(a)*cos(b),y:-orientation*sin(a)*cos(b),z:sin(b)))
    }
    @MainActor static func input(_ sign:Int,_ keys:Int) async {
        if motion {
            roll=Double(sign)*25;pitch=Double(sign)*14
            pad.pedal(1,pressed:keys & 1 != 0)
            pad.pedal(2,pressed:keys & 2 != 0)
        } else {
            _=await js("x=\(sign)*0.6;y=\(sign)*0.62;gas=\(keys & 1);brake=\(keys & 2);send()")
        }
    }
    @MainActor static func set(_ screen:Int,_ sport:Int) async {
        api.state(Int32(screen),Int32(sport))
        if motion {
            await until("native state \(screen) / \(sport)") {pad.display.screen==screen && pad.display.sport==sport}
        } else {
            let begin=t
            while await js("return screen===\(screen)&&sport===\(sport)") != "true" {
                require(t-begin<2,"WebKit state \(screen) / \(sport)")
                await wait(12)
            }
        }
        await wait(54)
    }
    @MainActor static func setup() async {
        api.open(motion ? 1:0,0,0)
        await until("invite ready"){api.flags != 0}
        require(api.flags==8,"private interface")
        guard let code=api.decode() else {require(false,"QR read failed");return}
        if motion {
            guard let invite=NativeInvite(code) else {require(false,"invalid invitation");return}
            pad.start(invite)
            await until("native connect"){api.flags==1 && pad.phase == .online}
            log("SIM native · arm64 Mac plug-in + Swift iOS networking + simulated gravity 60 Hz")
        } else {
            guard let url=URL(string:code) else {require(false,"touch invitation failed");return}
            let cfg=WKWebViewConfiguration()
            cfg.websiteDataStore = .nonPersistent()
            let frame=NSRect(x:20,y:40,width:844,height:390)
            web=WKWebView(frame:frame,configuration:cfg)
            window=NSPanel(contentRect:frame,styleMask:[.nonactivatingPanel,.borderless],backing:.buffered,defer:false)
            window.hidesOnDeactivate=false
            window.contentView=web
            window.orderBack(nil)
            web.load(URLRequest(url:url))
            await until("macOS WebKit connect"){api.flags==1}
            await wait(86)
            let info=await js("return [window.isSecureContext,typeof DeviceMotionEvent,typeof DeviceOrientationEvent,typeof navigator.wakeLock].join(' / ')")
            log("SIM WebKit macOS · local HTTP. SecureContext / Motion / Orientation / WakeLock = "+info)
            check(await js("return location.hash.length===0")=="true","remove invitation fragment")
        }
        require(api.qr(nil,0)==0,"single-use QR")
    }
    @MainActor static func snap(_ name:String,compact:Bool=false) async -> (Double,Double) {
        let file="Evidence/Phone/\(series)-\(motion ? "swiftui" : "webkit")-\(name).png"
        do {
            if !motion {
                let img=try await web.takeSnapshot(configuration:nil)
                let bitmap=NSBitmapImageRep(data:img.tiffRepresentation!)!
                try bitmap.representation(using:.png,properties:[:])!.write(to:URL(fileURLWithPath:file),options:.withoutOverwriting)
                return (0,0)
            }
            let size=compact ? CGSize(width:630,height:260) : CGSize(width:752,height:366)
            let panel=ControllerPanel(display:pad.display,level:1,tap:{_ in},pedal:{_,_ in},adjust:{},disconnect:{})
                .frame(width:size.width,height:size.height).environment(\.locale,Locale(identifier:"zh-Hans")).preferredColorScheme(.dark)
            let render=ImageRenderer(content:panel)
            render.isOpaque=true
            let rep=NSBitmapImageRep(cgImage:render.cgImage!)
            try rep.representation(using:.png,properties:[:])!.write(to:URL(fileURLWithPath:file),options:.withoutOverwriting)
            guard !compact,pad.display.live,pad.display.sport != 5 else {return (0,0)}
            var px=0,py=0,total=0
            for y in 38...194 {
                for x in 296...456 {
                    guard let c=rep.colorAt(x:x,y:y)?.usingColorSpace(.sRGB) else {continue}
                    let r=c.redComponent,g=c.greenComponent,b=c.blueComponent
                    if g>0.82 && g-r>0.18 && b>0.62 && b<0.84 {px+=x;py+=y;total+=1}
                }
            }
            require(total>=65 && total<160,"rendered marker count \(total)")
            return (Double(px)/Double(total),Double(py)/Double(total))
        } catch {require(false,"snapshot failed or existing SERIES");return (0,0)}
    }
    @MainActor static func test() async {
        await setup()
        for (i,s) in [0,1,2,3,4,6,5,0,1,2,3,4].enumerated() {
            if i>0 {await action(2,"right")}
            await set(0,s)
            require(api.flags==1 && neutral,"switch clears calibration and all controls")
            orientation=i%2==0 ? 1:-1
            await input(0,0)
            if i==0 {_=await snap("menu")}
            if !motion {
                check(await js("return $('go').disabled&&$('center').classList.contains('attention')")=="true","menu \(s) center prioritized")
                check(await js("return $('aux').hidden===\(s>=5)")=="true","menu \(s) mode availability")
            }
            if i==0 {await action(9,"aux")}
            await action(8,"center")
            await until("center acknowledgement"){api.flags==3 && neutral}
            await action(3,"go")
            await set(s==5 ? 2:1,s)
            let observed:String
            if motion {
                let v=SportLabel.all[pad.display.sport]
                observed=[v.name,v.route,v.left,v.right].joined(separator:"|")
            } else {
                observed=await js("return [$('route').textContent.replace(/ +\\/ +/,'|'),$('brake').firstElementChild.textContent,$('gas').firstElementChild.textContent].join('|')")
            }
            let expected=[title[s],route[s],left[s],right[s]].joined(separator:"|")
            check(observed==expected,"received \(observed), expected \(expected)")
            await input(1,1)
            await until("right + pull back + right pedal"){api.flags==3 && api.values[0]>0.55 && api.values[1]>0.55 && api.values[2]==1 && api.values[3]==0}
            api.state(2,Int32(s))
            require(api.flags==3 && api.values[2]==1,"preserve pedal across start")
            await wait(82)
            let high=Array(api.values[0...3])
            if motion {require(pad.display.steer>550 && pad.display.pitch>550,"echoed positive axes")}
            var plus=(0.0,0.0)
            if i<7 {plus=await snap("\(s)-pull")}
            if motion && i<7 && (s==2 || s==4) {_=await snap("\(s)-compact",compact:true)}
            await input(-1,2)
            await until("left + push + left pedal"){api.flags==3 && api.values[0] < -0.55 && api.values[1] < -0.55 && api.values[2]==0 && api.values[3]==1}
            await wait(90)
            let low=Array(api.values[0...3])
            if motion {
                require(pad.display.steer < -550 && pad.display.pitch < -550,"echoed negative axes")
                if i<7 && s != 5 {
                    let minus=await snap("\(s)-push")
                    let dx=Int(plus.0-minus.0),dy=Int(plus.1-minus.1)
                    log("SIM rendered right+pull minus left+push = \(dx), \(dy) px")
                    check(dx>45 && dy>30,"reticle must move right and down when pulling back")
                }
            }
            await input(-1,3)
            await until("independent pedal masks"){api.flags==3 && api.values[2]==1 && api.values[3]==1}
            await input(0,0)
            await until("return to neutral"){api.flags==3 && neutral}
            await action(4,"pause")
            await set(3,s)
            await action(3,"go")
            await set(2,s)
            if s != 5 {await action(5,"reset")}
            await input(1,1)
            await until("held before menu"){api.flags==3 && api.values[2]==1 && api.values[1]>0.5}
            await set(4,s)
            if motion {require(pad.pedals==0,"result deactivates native pedals")}
            else {require(api.flags==3 && neutral,"result clears touch")}
            await input(0,0)
            await action(6,"go")
            await set(2,s)
            await action(4,"pause")
            await set(3,s)
            await action(7,"right")
            await set(0,s)
            require(api.flags==3 && neutral,"menu arrives at rest")
            log("SIM \(i) · sport \(s) · \(observed) · right+pull \(high), left+push \(low) · menu,center,start,pause,resume,result,retry,menu")
        }
        await set(2,4)
        await input(-1,3)
        await until("active before forced sport change"){api.flags==3 && api.values[1] < -0.55 && api.values[2]==1 && api.values[3]==1}
        await set(0,0)
        require(api.flags==1 && neutral,"sport change while held")
        await input(0,0)
        await action(8,"center")
        await until("last sport centered"){api.flags==3 && neutral}
        log("SIM 1 pairing / 11 menu changes + 1 forced switch while both pedals held; all switch neutral checks passed")
        if motion {pad.stop()} else {window.orderOut(nil);window=nil;web=nil}
        api.close()
        require(api.flags==0 && api.qr(nil,0)==0,"no residual QR after closing")
    }
    @MainActor static func run() async {
        timer.setEventHandler{feed()}
        timer.schedule(deadline:.now(),repeating:.nanoseconds(16_666_667),leeway:.microseconds(240))
        timer.resume()
        motion=true;await test()
        await wait(160)
        motion=false;await test()
        timer.cancel()
        log("\(errors==0 ? "PASS" : "FAIL") \(errors) failures. Synthetic. No iPhone, iOS Safari or in-game display measurement.")
        exit(errors==0 ? 0:2)
    }
    @MainActor static func main(){
        let app=NSApplication.shared
        app.setActivationPolicy(.accessory)
        Task { @MainActor in await run() }
        DispatchQueue.main.asyncAfter(deadline:.now()+95){log("FAIL five-sport watchdog");exit(5)}
        app.run()
    }
}
