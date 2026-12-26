import SwiftUI
import AppKit
@main struct Preview {
    @MainActor static func render<Content:View>(_ view: Content,size:CGSize,file:String) throws {
        let ui = view.frame(width:size.width,height:size.height).environment(\.locale,Locale(identifier:"zh-Hans")).preferredColorScheme(.dark)
        let r = ImageRenderer(content:ui)
        r.isOpaque=true
        guard let cg=r.cgImage, let ctx=CGContext(data:nil, width:cg.width,height:cg.height,bitsPerComponent:8,
               bytesPerRow:0,space:CGColorSpace(name:CGColorSpace.sRGB)!,bitmapInfo:CGImageAlphaInfo.noneSkipLast.rawValue) else {fatalError()}
        ctx.draw(cg,in:CGRect(origin:.zero,size:size))
        let rep=NSBitmapImageRep(cgImage:ctx.makeImage()!)
        let png=rep.representation(using:.png,properties:[:])!
        try png.write(to:URL(fileURLWithPath:file))
        print("Rendered",file,rep.pixelsWide,rep.pixelsHigh)
    }
    @MainActor static func main() throws{
        _ = NSApplication.shared
        let file=ProcessInfo.processInfo.environment["SERIES"] ?? "review"
        for xy in [-130.0,-84,-3,-1,0,1,3,84,130] {
            let val=StickTransfer.axis(xy,span:84)
            precondition(abs(xy)<=3 ? val==0:abs(val)==1 && xy*val>0)
        }
        precondition(StickTransfer.axis(44,span:3)==0)
        precondition(StickTransfer.axis(.nan,span:66)==0)
        precondition(PadDisplay([1,0,0,0,0,0,0,0,3,0])==nil)
        precondition(PadDisplay([1,0,0,0,0,0,0,0,2,2])==nil)
        let samples=[
            ("motion-menu",PadDisplay([1,0,1,0,0,0,0,0,2,1])!),
            ("touch-menu",PadDisplay([1,0,2,0,0,0,0,0,2,0])!),
            ("touch-rally",PadDisplay([1,2,0,1,0,-630,25,0,2,0])!),
            ("touch-plane",PadDisplay([1,2,3,1,0,530,-420,0,2,0])!),
            ("touch-wing",PadDisplay([1,2,4,1,0,250,670,0,2,0])!),
            ("motion-pause",PadDisplay([1,3,1,0,0,0,0,0,2,1])!),
            ("touch-pause",PadDisplay([1,3,1,0,0,0,0,0,2,0])!),
            ("snow-finish",PadDisplay([1,4,1,1,0,0,0,0,2,1])!),
            ("snow-locked",PadDisplay([1,4,1,0,0,0,0,0,2,0])!),
            ("rally-finish",PadDisplay([1,4,0,1,0,0,0,0,2,0])!),
            ("touch-lab",PadDisplay([1,0,5,1,0,0,0,0,2,0])!),
            ("legacy-snow",PadDisplay([1,4,1,1,0,0,0,0])!),
            ("legacy",PadDisplay([1,0,0,1,0,0,0,0])!)]
        for (name,state) in samples {
            let view=ControllerPanel(display:state,level:1,tap:{ _ in },pedal:{ _,_ in },adjust:{},disconnect:{})
            try render(view,size:CGSize(width:752,height:366),file:"Evidence/Phone/\(file)-\(name).png")
            try render(view,size:CGSize(width:568,height:260),file:"Evidence/Phone/\(file)-compact-\(name).png")
        }
        print("PASS transfer boundaries, v1/v2 display formats and 26 macOS SwiftUI renders. No iPhone.")
    }
}
