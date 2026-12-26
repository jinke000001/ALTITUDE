// Original tileable groomer grooves. This program reads no source image.
// One repeat covers 2.8 m across by 7.2 m down the hill.
import Foundation
import CoreGraphics
import ImageIO
import UniformTypeIdentifiers

var failed=false
let side=1024,mask=side-1,count=side*side
let folder=URL(fileURLWithPath:CommandLine.arguments[1],isDirectory:true)
let twoPi=2*Double.pi
func sat(_ a:Double)->Double {max(0,min(1,a))}
func mix(_ a:Double,_ b:Double,_ t:Double)->Double {a+(b-a)*t}
func ramp(_ a:Double)->Double {a*a*(3-2*a)}
func pixel(_ x:Int,_ y:Int)->Int{(x&mask)+side*(y&mask)}
func grain(_ x:Int,_ y:Int,_ seed:Int=0)->Double {
    var k=(UInt32(x) &* 2246822519) ^ (UInt32(y) &* 3266489917) ^ (UInt32(seed) &* 1013904223)
    k = (k ^ (k >> 15)) &* 0x7feb352d
    k = (k ^ (k >> 16)) &* 0x846ca68b
    k ^= k >> 16
    return Double(k)/Double(UInt32.max)*2-1
}
func noise(_ u:Double,_ v:Double,_ a:Int,_ b:Int,_ seed:Int)->Double {
    let x=u*Double(a),y=v*Double(b),i=Int(x),j=Int(y)
    let t=ramp(x-Double(i)),w=ramp(y-Double(j))
    let x1=(i+1)%a,y1=(j+1)%b
    let lo=mix(grain(i,j,seed),grain(x1,j,seed),t)
    let hi=mix(grain(i,y1,seed),grain(x1,y1,seed),t)
    return mix(lo,hi,w)
}
func byte(_ x:Double)->UInt8 {UInt8(max(0,min(255,x.rounded())))}
let space=CGColorSpace(name:CGColorSpace.sRGB)!
let bitmap=CGBitmapInfo(rawValue:CGImageAlphaInfo.noneSkipLast.rawValue)
func save(_ name:String,_ pixels:[UInt8]) {
    let target=folder.appendingPathComponent(name+".jpg")
    guard !FileManager.default.fileExists(atPath:target.path) else{print("Choose a new output folder");exit(2)}
    let provider=CGDataProvider(data:Data(pixels) as CFData)!
    let image=CGImage(width:side,height:side,bitsPerComponent:8,bitsPerPixel:32,
                      bytesPerRow:4*side,space:space,bitmapInfo:bitmap,provider:provider,
                      decode:nil,shouldInterpolate:false,intent:.defaultIntent)!
    let writer=CGImageDestinationCreateWithURL(target as CFURL,UTType.jpeg.identifier as CFString,1,nil)!
    CGImageDestinationAddImage(writer,image,[kCGImageDestinationLossyCompressionQuality:0.986] as CFDictionary)
    precondition(CGImageDestinationFinalize(writer))
    // Verify the encoded texture, including the wrap seam in both directions.
    let source=CGImageSourceCreateWithURL(target as CFURL,nil)!
    let check=CGImageSourceCreateImageAtIndex(source,0,nil)!
    precondition(check.width==side && check.height==side)
    var raw=[UInt8](repeating:0,count:count*4)
    raw.withUnsafeMutableBytes{buf in
        let ctx=CGContext(data:buf.baseAddress,width:side,height:side,bitsPerComponent:8,
                          bytesPerRow:side*4,space:space,bitmapInfo:bitmap.rawValue)!
        ctx.draw(check,in:CGRect(x:0,y:0,width:side,height:side))
    }
    for channel in 0...2{
        var mean=0.0,totalX=0.0,totalY=0.0,seamX=0.0,seamY=0.0
        for y in 0..<side{for x in 0..<side{
            func value(_ x:Int,_ y:Int)->Double {Double(raw[4*pixel(x,y)+channel])}
            let h=value(x,y),dx=abs(h-value(x-1,y)),dy=abs(h-value(x,y-1))
            mean+=h;totalX+=dx;totalY+=dy
            if x==0{seamX+=dx}
            if y==0{seamY+=dy}
        }}
        mean/=Double(count)
        let rx=seamX*Double(side)/totalX,ry=seamY*Double(side)/totalY
        print(String(format:"%@ channel %d mean %.2f, seam / regular step: x %.3f y %.3f",name,channel,mean,rx,ry))
        if name=="SkiSnowN" && channel<2 && abs(mean-128)>=3{failed=true;print("FAIL normal map bias")}
        if rx>=1.75 || ry>=1.75{failed=true;print("FAIL wrap ratio")}
    }
    print("\(name) \(side)x\(side) JPEG")
}

var height=[Double](repeating:0,count:count)
var snow=[UInt8](repeating:255,count:count*4)
var normal=snow
for y in 0..<side{for x in 0..<side{
    let u=Double(x)/Double(side),v=Double(y)/Double(side)
    let dune=noise(u,v,7,13,1),dust=noise(u,v,29,59,2)
    let fine=noise(u,v,191,411,3),salt=grain(x,y,4)
    let drift=0.135*noise(u,v,4,5,5)+0.053*noise(u,v,33,37,6)
    let phase=twoPi*(64*u+0.28+drift+0.024*fine+0.018*salt)
    let ridge=pow(0.5+0.5*cos(phase),1.64)-0.415
    let pressure=sat(0.71+0.42*dune-0.23*dust)
    let grainHeight=0.00019*salt+0.00029*fine
    let profile=0.00128*ridge*pressure+0.00092*dust+0.00155*dune
    let crystal=17*pow(max(0,salt),18)
    let level=207+17.8*ridge*pressure+3.7*dune+2.1*dust+4.6*fine+7.4*salt+crystal
    let p=pixel(x,y);height[p]=profile+grainHeight
    snow[4*p]=byte(level-1.8);snow[4*p+1]=byte(level+1.7)
    snow[4*p+2]=byte(level+5.6-1.5*ridge)
}}
for y in 0..<side{for x in 0..<side{
    let dx=(height[pixel(x-1,y)]-height[pixel(x+1,y)])*Double(side)/5.6
    let dy=(height[pixel(x,y+1)]-height[pixel(x,y-1)])*Double(side)/14.4
    let m=1/sqrt(1+6.25*(dx*dx+dy*dy))
    let p=pixel(x,y)*4
    normal[p]=byte(127.5+127.5*dx*2.5*m)
    normal[p+1]=byte(127.5+127.5*dy*2.5*m)
    normal[p+2]=byte(127.5+127.5*m)
}}
save("SkiSnow",snow)
save("SkiSnowN",normal)

exit(failed ? 1:0)
