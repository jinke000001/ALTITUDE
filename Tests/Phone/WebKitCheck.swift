import AppKit
import WebKit

@main final class Smoke {
    static var api:Plugin!
    static var web:WKWebView!
    static var window:NSPanel!
    static let start=ProcessInfo.processInfo.systemUptime
    static var time:Double {ProcessInfo.processInfo.systemUptime-start}
    static func log(_ msg:String){print(String(format:"%.3f",time),msg);fflush(stdout)}
    static func check(_ result:Bool, _ name:String) {
        if !result {log("FAIL "+name+" flags=\(api.flags)");api.close();exit(3)}
    }
    static func wait(_ ms:Int) async {try? await Task.sleep(nanoseconds:UInt64(ms)*1_000_000)}
    @MainActor static func until(_ name:String,_ ok:()->Bool) async {
        let at=time
        while !ok() {check(time-at<3.0,name);await wait(5)}
    }
    @MainActor static func js(_ statement:String) async -> String {
        do {
            let result=try await web.evaluateJavaScript("String((()=>{"+statement+"})())")
            return result as? String ?? ""
        } catch {
            let e=error as NSError
            let detail=e.userInfo["WKJavaScriptExceptionMessage"] as? String ?? ""
            // No URL, query string, session secret, or raw page error in logs.
            log("WebKit error code=\(e.code) syntax=\(detail.contains("SyntaxError")) undefined=\(detail.contains("ReferenceError"))")
            check(false,"script execution")
            return ""
        }
    }
    @MainActor static func tap(_ id:String,code:Int32) async {
        await wait(115)
        _ = await js("document.getElementById('\(id)').click()")
        await until("button "+id) {api.take()==code}
    }
    @MainActor static func snap(_ name:String) async throws {
        let img=try await web.takeSnapshot(configuration:nil)
        guard let tiff=img.tiffRepresentation, let bitmap=NSBitmapImageRep(data:tiff),
              let png=bitmap.representation(using:.png,properties:[:]) else {exit(4)}
        let prefix=ProcessInfo.processInfo.environment["SERIES"] ?? "webkit"
        try png.write(to:URL(fileURLWithPath:"Evidence/Phone/\(prefix)-wk-\(name).png"))
    }
    @MainActor static func run() async {
        api=Plugin()
        api.open(0,0,0)
        api.capture(1)
        await until("browser QR ready"){api.flags != 0}
        check(api.flags==8,"local interface available")
        guard let code=api.decode(),let url=URL(string:code) else {check(false,"read QR from ABI");return}
        let config=WKWebViewConfiguration()
        config.websiteDataStore = .nonPersistent()
        let frame=NSRect(x:20,y:40,width:844,height:390)
        web=WKWebView(frame:frame,configuration:config)
        window=NSPanel(contentRect:frame,styleMask:[.nonactivatingPanel,.borderless],backing:.buffered,defer:false)
        window.level = .normal
        window.hidesOnDeactivate=false
        window.contentView=web
        window.orderBack(nil)
        web.load(URLRequest(url:url))
        await wait(450)
        let details=await js("return [document.readyState,document.hidden,document.title==='折云山 · 触控手柄',document.getElementById('connection')?.textContent,typeof ws].join(' / ')")
        log("WebKit status "+details)
        await until("QR → macOS WebKit → same-host local Wi-Fi address") {api.flags==1}
        check(api.decode()==nil,"consumed pairing code")
        check(await js("return location.hash.length")=="0","fragment removed")
        try? await snap("menu")
        await tap("center",code:8)
        await until("centered"){api.flags==3}
        await tap("go",code:3)
        api.state(2,0)
        await wait(180)
        try? await snap("rally")
        // Programmatically inject control states only in this test-only WebView.
        _=await js("gas=1;brake=2;x=-.6;y=.42;send()")
        await until("two axes and pedals"){api.flags==3 && api.values[0] < -0.59 && api.values[1]>0.41 && api.values[2]==1 && api.values[3]==1}
        log("PASS loaded Mac plug-in and macOS WebKit, simulated controls")
        _=await js("neutral();send()")
        await until("released axes"){api.flags==3 && api.values[0...3].allSatisfy{$0==0}}
        let before=time
        _=await js("gas=1;x=.7;send();const curr=ws;const fn=ws.onmessage;ws.onmessage=null;setTimeout(()=>{curr.onmessage=fn},550)")
        await until("pressed before fault"){api.flags==3 && api.values[2]==1}
        await until("drop and clear"){api.flags==4 && api.values[0...3].allSatisfy{$0==0}}
        let elapsed=(time-before)*1000
        check(elapsed<500,"neutral in 500ms")
        log("PASS 550 ms injected silence -> Lost + neutral \(Int(elapsed)) ms")
        api.state(5,0)
        await until("return without spontaneous resume"){api.flags==5}
        await wait(120)
        await tap("center",code:8)
        await until("recenter"){api.flags==3}
        check(api.values[0...3].allSatisfy{$0==0},"neutral after recovery")
        await tap("go",code:3)
        var rows=[Double](repeating:0,count:20*256)
        let n=Int(api.samples(&rows,Int32(20*256)))
        check(n>10,"capture populated")
        check((0..<n).allSatisfy{rows[$0*20+6]==0},"touch samples not mislabeled as motion")
        check((0..<n).allSatisfy{rows[$0*20]==Double($0+1)},"capture continuity")
        log("PASS explicit resume, \(n) local touch records. Not iPhone motion or latency.")
        api.capture(0)
        api.close()
        check(api.flags==0 && api.qr(nil,0)==0,"close resets")
        window.orderOut(nil)
        exit(0)
    }
    @MainActor static func main(){
        let app=NSApplication.shared
        app.setActivationPolicy(.accessory)
        Task { @MainActor in await run() }
        DispatchQueue.main.asyncAfter(deadline:.now()+16){log("FAIL WebKit timeout");exit(5)}
        app.run()
    }
}
