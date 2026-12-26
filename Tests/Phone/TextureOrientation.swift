import Foundation
@main struct TextureOrientation {
    static func main() {
        for length in [30, 70, 85, 102, 158] {
            guard let image = PairingImage(String(repeating:"a", count:length)) else { exit(3) }
            let size = image.size
            func isBlack(_ x:Int,_ y:Int) -> Bool { image.rgba[4*(x + y*size)]<128 }
            var border=0
            while border<size && !(0..<size).contains(where:{ isBlack($0,border) }) { border+=1 }
            func finder(_ right:Bool,_ top:Bool)->Bool{
                for x in 0..<7 { for y in 0..<7 {
                    let distance = max(abs(x-3),abs(y-3))
                    if isBlack(right ? size-border-1-x : border+x,top ? size-border-1-y : border+y) != (distance != 2) { return false }
                }}
                return true
            }
            let marks = [finder(false,true),finder(true,true),finder(false,false),finder(true,false)]
            print("side",size,"quiet",border,"TL TR BL BR",marks)
            if marks != [true,true,true,false] || border<4 { print("FAIL not bottom-up pixels");exit(2) }
        }
        print("PASS bottom-up texture orientation and quiet zone")
    }
}
