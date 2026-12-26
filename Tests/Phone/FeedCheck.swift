import Foundation
import CoreImage

/// This process sees an in-memory copy of the actual pixels handed to Unity's
/// Texture2D constructor. No persistence, clipboard, network log or command arguments.
@main final class FeedCheck {
    static let pad=MotionSession()
    static let timer=DispatchSource.makeTimerSource(flags:[.strict],queue:.main)
    static var roll=0.0,pitch=0.0,sendSample=true
    static var movingSince:Double?
    // Test-only: hit the pedal immediately on the new screen, before the
    // next timer can send a released attitude. No change to MotionSession.
    static func prepareFirstPress(_ mask:Int){
        guard pad.phase == .online, pad.display.screen == 3 else {
            print("wrong-screen");fflush(stdout);return
        }
        pad.onChanged={phase,screen in
            guard phase == .online, screen.screen == 2 else {return}
            pad.onChanged={_,_ in}
            for bit in [1,2] where mask & bit != 0 {pad.pedal(bit,pressed:true)}
            print(pad.pedals == mask ? "first-press" : "not-held");fflush(stdout)
        }
        print("armed");fflush(stdout)
    }
    static var t:Double {ProcessInfo.processInfo.systemUptime}
    static func sample() {
        guard sendSample else {return}
        if let start=movingSince {
            roll=30*sin((t-start)*2.3)
            pitch=13*cos((t-start)*1.7)
        }
        let a=roll * Double.pi / 180, b=(pitch - 35) * Double.pi / 180
        pad.update(gravity:MotionSample(stampMicros:Int(t*1e6),x:-cos(a)*cos(b),y:-sin(a)*cos(b),z:sin(b)))
    }
    static func apply(_ command:String) {
        let f=command.split(separator:" ")
        if f.isEmpty { return }
        switch f[0] {
        case "pedal": pad.pedal(Int(f[1])!,pressed:f[2]=="1")
        case "first": prepareFirstPress(Int(f[1])!)
        case "tap": pad.tap(Int(f[1])!)
        case "grip": roll=Double(f[1])!;pitch=Double(f[2])!;sample()
        case "sample": sendSample=f[1]=="1"
        case "wave": movingSince=f[1]=="1" ? t:nil;roll=0;pitch=0
        case "suspend": pad.suspend()
        case "resume": pad.resume()
        default: pad.stop();timer.cancel();exit(0)
        }
    }

    static func main() {
        guard let w=FileHandle.standardInput.readData(ofLength:1).first else {exit(2)}
        let size=Int(w)
        guard (21...255).contains(size) else {exit(2)}
        let data=FileHandle.standardInput.readData(ofLength:size*size*4)
        guard data.count==size*size*4 else {exit(2)}
        let frame=CIImage(bitmapData:data,bytesPerRow:size*4,size:CGSize(width:size,height:size),format:.RGBA8,
                          colorSpace:CGColorSpaceCreateDeviceRGB())
        let big=frame.oriented(.downMirrored).transformed(by:.init(scaleX:7,y:7))
        let qr=CIDetector(ofType:CIDetectorTypeQRCode,context:nil,options:[CIDetectorAccuracy:CIDetectorAccuracyHigh])
        guard let text=(qr?.features(in:big).first as? CIQRCodeFeature)?.messageString else {exit(3)}
        if CommandLine.arguments.contains("--read-touch") {
            guard let url=URL(string:text), url.scheme=="http",let host=url.host,LinkTransport.privateLAN(host),
                  let port=url.port,port>=1024,let key=url.fragment,LinkTransport.validHex(key[...],length:64) else {exit(4)}
            FileHandle(fileDescriptor:3).write(Data(text.utf8))
            exit(0)
        }
        guard let invite=NativeInvite(text) else {exit(3)}
        pad.start(invite)
        timer.setEventHandler {sample()}
        timer.schedule(deadline:.now(),repeating:.nanoseconds(16_666_667),leeway:.microseconds(200))
        timer.resume()
        DispatchQueue.global().async {
            while let command=readLine(){DispatchQueue.main.async{apply(command)}}
            DispatchQueue.main.async{apply("end")}
        }
        dispatchMain()
    }
}
