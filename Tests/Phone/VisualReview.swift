import SwiftUI
import AppKit

struct Crest: View {
    var body: some View {
        Canvas { c,s in
            func shape(_ p: [(Int,Int)],_ color:Color) {
                var path=Path()
                for (idx, point) in p.enumerated() {
                    let a=CGPoint(x:Double(point.0)*s.width/1024,y:Double(point.1)*s.height/1024)
                    if idx==0 {path.move(to:a)} else {path.addLine(to:a)}
                }
                path.closeSubpath()
                c.fill(path,with:.color(color))
            }
            let sun=Path(ellipseIn:CGRect(x:s.width*0.54,y:s.height*0.265,width:s.width*0.222,height:s.height*0.222))
            c.fill(sun,with:.color(Ink.orange))
            shape([(127,772),(330,394),(366,455),(512,207),(818,698),(733,698),(505,373),(267,772)],Ink.paper)
            shape([(329,772),(512,465),(606,624),(547,617),(513,560),(387,772)],Ink.smoke)
            shape([(476,772),(524,687),(836,687),(887,772)],Ink.orange)
        }.background(LinearGradient(colors:[Ink.panel,Ink.background],startPoint:.topTrailing,endPoint:.bottomLeading))
    }
}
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
        let samples=[
        ("menu",PadDisplay()),
        ("rally",PadDisplay([1,2,0,1,0,-305,120,0])!),
        ("plane",PadDisplay([1,2,3,1,0,420,-360,0])!),
        ("lost",PadDisplay([1,5,4,0,1,0,0,0])!)]
        for (name,state) in samples {
            let view=ControllerPanel(display:state,level:1,tap:{ _ in },pedal:{ _,_ in },adjust:{},disconnect:{})
            try render(view,size:CGSize(width:752,height:366),file:"Evidence/Phone/\(file)-swiftui-\(name).png")
            try render(view,size:CGSize(width:630,height:260),file:"Evidence/Phone/\(file)-compact-\(name).png")
        }
        for (name,phase) in [("intro",PadConnection.idle),("denied",.unavailable),("connected",.online)] {
            let view=Welcome(phase:phase,message:nil,scan:{},resume:{},disconnect:{})
            try render(view,size:CGSize(width:380,height:720),file:"Evidence/Phone/\(file)-portrait-\(name).png")
            try render(view,size:CGSize(width:630,height:260),file:"Evidence/Phone/\(file)-compact-\(name).png")
        }
        if CommandLine.arguments.contains("--icon") {
            try render(Crest(),size:CGSize(width:1024,height:1024),file:"Tools/Phone/iOS/AltitudePad/Artwork.xcassets/AppIcon.appiconset/Altitude.png")
        }
    }
}
