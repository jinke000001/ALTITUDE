// WebKit runs only supplied HTML in a non-persistent store. No actual QR, link,
// LAN, camera access, active app selection or key events are involved.
import AppKit
import WebKit

@main final class Trial {
    static var failed=0
    @MainActor static func wait(_ ms:Int) async {try? await Task.sleep(nanoseconds:UInt64(ms)*1_000_000)}
    @MainActor static func run() async throws {
        let source=try String(contentsOfFile:CommandLine.arguments[1],encoding:.utf8)
        let prefix=ProcessInfo.processInfo.environment["SERIES"]!
        let dir=URL(fileURLWithPath:"Evidence/Phone")
        for compact in [false,true] {
            let frame=NSRect(x:8,y:8,width:compact ? 568:360,height:compact ? 240:696)
            let config=WKWebViewConfiguration()
            config.websiteDataStore = .nonPersistent()
            let web=WKWebView(frame:frame,configuration:config)
            let panel=NSPanel(contentRect:frame,styleMask:[.nonactivatingPanel,.borderless],backing:.buffered,defer:false)
            panel.level = .normal
            panel.hidesOnDeactivate=false
            panel.contentView=web
            panel.orderBack(nil)
            func evaluate(_ plain:String) async throws -> Bool {
                let value=try await web.evaluateJavaScript("Boolean((()=>{"+plain+"})())")
                return value as? Bool == true
            }
            for state in ["empty","blocked","used","retry","late","online"] {
                let name=(compact ? "wide":"tall")+"-"+state
                func check(_ ok:Bool,_ text:String) {
                    print(ok ? "PASS":"FAIL",name,text)
                    if !ok {failed+=1}
                }
                web.loadHTMLString(source.replacingOccurrences(of:"__SITUATION__",with:state),baseURL:nil)
                await wait(170)
                for _ in 0..<20 {
                    if (try? await evaluate("return window.testSituation==='\(state)' && document.readyState==='complete'"))==true {break}
                    await wait(35)
                }
                guard try await evaluate("return window.testSituation==='\(state)'&&!document.hidden&&!location.hash.length&&window.testing") else {
                    check(false,"test load")
                    continue
                }
                if state=="retry" {
                    _=try await evaluate("attempt=4;disconnect();clearTimeout(retry);return true")
                }
                if state=="late" {
                    _=try await evaluate("window.jump=123000;attempt=5;disconnect();clearTimeout(retry);return true")
                }
                await wait(60)
                check(try await evaluate("return window.pageErrors===0"),"no uncaught constructor or page error")
                let text="const t=[$('detail').textContent,$('message').textContent].join(' ');"
                switch state {
                case "empty":
                    check(try await evaluate(text+"return mockCalls===0&&expired&&t.includes('T')&&t.includes('系统相机')"),"missing pairing path")
                case "blocked":
                    check(try await evaluate(text+"return mockCalls===1&&expired&&t.includes('M')&&t.includes('K')"),"blocked website alternative")
                case "used":
                    check(try await evaluate(text+"return expired&&t.includes('T')&&t.includes('新码')"),"used code recovery")
                case "retry":
                    check(try await evaluate("const b=$('again'),r=b.getBoundingClientRect();return !b.hidden&&document.elementFromPoint(r.x+r.width/2,r.y+r.height/2)===b"),"reconnect button reachable")
                    check(try await evaluate(text+"return !expired&&t.includes('T')"),"offers rescan")
                case "late":
                    check(try await evaluate(text+"return expired&&ws===null&&t.includes('T')"),"time limit stops reconnect")
                default:
                    check(try await evaluate("return seen&&!expired&&!$('sheet').hidden&&$('connection').textContent.includes('触控')"),"connect remains touch")
                    if !compact {
                        check(try await evaluate("return $('portraitHelp').textContent.includes('M')&&$('portraitHelp').textContent.includes('竖排方向锁定')"),"upright and native directions")
                    }
                }
                check(try await evaluate("return mockCalls<3&&!location.hash.length"),"no excess attempts")
                let snapshot=try await web.takeSnapshot(configuration:nil)
                guard let tiff=snapshot.tiffRepresentation,let bitmap=NSBitmapImageRep(data:tiff),
                      let png=bitmap.representation(using:.png,properties:[:]) else {exit(4)}
                try png.write(to:dir.appendingPathComponent(prefix+"-"+name+".png"),options:.withoutOverwriting)
            }
            panel.orderOut(nil)
        }
        print("Tested offline WebKit error states. Failures",failed,"No real Safari, network, QR or iPhone.")
        exit(failed==0 ? 0:2)
    }
    @MainActor static func main() {
        let app=NSApplication.shared
        app.setActivationPolicy(.accessory)
        Task { @MainActor in
            do {try await run()} catch {print("FAIL WebKit fixture");exit(4)}
        }
        DispatchQueue.main.asyncAfter(deadline:.now()+18){print("FAIL WebKit timeout");exit(5)}
        app.run()
    }
}
