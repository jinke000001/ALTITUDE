import Foundation
import CoreImage
import Darwin

/// Load the exact bundle installed under Assets. A private local interface is required.
/// Only the invitation in RAM reaches the test WebView / test client.
final class Plugin {
    typealias Start = @convention(c) (Int32,Int32,Int32) -> Void
    typealias Close = @convention(c) () -> Void
    typealias Read = @convention(c) (UnsafeMutablePointer<Float>?) -> Int32
    typealias Take = @convention(c) () -> Int32
    typealias State = @convention(c) (Int32,Int32) -> Void
    typealias QR = @convention(c) (UnsafeMutablePointer<UInt8>?,Int32) -> Int32
    typealias Capture = @convention(c) (Int32) -> Void
    typealias Samples = @convention(c) (UnsafeMutablePointer<Double>?,Int32) -> Int32
    let handle: UnsafeMutableRawPointer
    let open: Start, close: Close, poll: Read, take: Take, state: State, qr: QR, capture: Capture, samples: Samples
    private(set) var values = [Float](repeating:0,count:7)

    init() {
        let url = URL(fileURLWithPath:"Assets/Altitude/Phone/Plugins/AltitudePhone.bundle/Contents/MacOS/AltitudePhone")
        let lib = dlopen(url.path, RTLD_LOCAL | RTLD_NOW)!
        self.handle = lib
        open = unsafeBitCast(dlsym(lib,"az_open"),to:Start.self)
        close = unsafeBitCast(dlsym(lib,"az_close"),to:Close.self)
        poll = unsafeBitCast(dlsym(lib,"az_poll"),to:Read.self)
        take = unsafeBitCast(dlsym(lib,"az_take"),to:Take.self)
        state = unsafeBitCast(dlsym(lib,"az_state"),to:State.self)
        qr = unsafeBitCast(dlsym(lib,"az_qr"),to:QR.self)
        capture = unsafeBitCast(dlsym(lib,"az_capture"),to:Capture.self)
        samples = unsafeBitCast(dlsym(lib,"az_samples"),to:Samples.self)
    }

    var flags:Int { Int(poll(&values)) }
    func decode() -> String? {
        let n = Int(qr(nil,0))
        guard (21...256).contains(n) else {return nil}
        var rgba = [UInt8](repeating:0,count:n*n*4)
        guard qr(&rgba,Int32(n*n*4)) == Int32(n) else { return nil }
        let frame = CIImage(bitmapData:Data(rgba),bytesPerRow:4*n,size:CGSize(width:n,height:n),
                            format:.RGBA8,colorSpace:CGColorSpaceCreateDeviceRGB())
        let enlarged = frame.oriented(.downMirrored).transformed(by:.init(scaleX:7,y:7))
        let detector = CIDetector(ofType:CIDetectorTypeQRCode,context:nil,options:[CIDetectorAccuracy:CIDetectorAccuracyHigh])
        return (detector?.features(in:enlarged).first as? CIQRCodeFeature)?.messageString
    }
}
