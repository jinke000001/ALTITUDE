// Draw the measured road in world XZ and the matched keyboard traces.
// No source images or route schematic are used to produce this chart.
import AppKit

let wd = URL(fileURLWithPath: CommandLine.arguments[1])
func csv(_ file: String) throws -> [[String]] {
    let text = try String(contentsOf: wd.appendingPathComponent(file + ".csv"), encoding: .utf8)
    return text.split(separator: "\n").dropFirst().map { $0.components(separatedBy: ",") }
}
struct Sample {
    let s, x, y, z: Double
    init(_ r: [String]) { s = Double(r[0])!; x = Double(r[1])!; y = Double(r[2])!; z = Double(r[3])! }
}
let road = try csv("plan").map(Sample.init).filter { $0.s >= 0 && $0.s <= 14560 }
let laps = try csv("laps").filter { $0[0] == "0" && $0[1] == "True" }
let windows = try csv("windows")
let keys = try csv("keys3").map { (Double($0[1])!,Double($0[4])!, Double($0[7])!) }
let width = 1840, height = 1420
let img = NSBitmapImageRep(bitmapDataPlanes:nil, pixelsWide:width, pixelsHigh:height, bitsPerSample:8,
                samplesPerPixel:4, hasAlpha:true, isPlanar:false, colorSpaceName:.deviceRGB, bytesPerRow:0,bitsPerPixel:0)!
NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep:img)!
func color(_ value:Int) -> NSColor {
    NSColor(srgbRed:Double(value >> 16 & 255)/255, green:Double(value >> 8 & 255)/255,
            blue:Double(value & 255)/255, alpha:1)
}
let ink=color(0xF3F5F1), fog=color(0xA2B5B6), base=color(0x0C1921), dark=color(0x10242C)
let grid=color(0x20363F), dim=color(0x55757F), amber=color(0xFFB462), orange=color(0xFA7651), ice=color(0x70E5D3)
func p(_ x:Double, _ y:Double) -> NSPoint { NSPoint(x:x, y:Double(height)-y) }
func rect(_ x:Double,_ y:Double,_ w:Double,_ h:Double,_ c:NSColor) {
    c.setFill(); NSBezierPath(rect:NSRect(x:x,y:Double(height)-y-h,width:w,height:h)).fill()
}
func line(_ points:[NSPoint], _ c:NSColor, _ w:Double) {
    guard points.count>1 else {return}
    let path=NSBezierPath()
    path.move(to:points[0])
    for t in points.dropFirst() {path.line(to:t)}
    path.lineWidth=w;path.lineCapStyle = .round;path.lineJoinStyle = .round;c.setStroke();path.stroke()
}
func circle(_ center:NSPoint,_ radius:Double,_ c:NSColor) {
    c.setFill()
    NSBezierPath(ovalIn:NSRect(x:center.x-radius,y:center.y-radius,width:radius*2,height:radius*2)).fill()
}
func text(_ s:String,_ x:Double,_ y:Double,_ size:Double,_ c:NSColor,_ weight:NSFont.Weight = .regular,_ align:Double=0) {
    let label=NSAttributedString(string:s,attributes:[.font:NSFont.systemFont(ofSize:size,weight:weight),.foregroundColor:c])
    let d=label.size()
    label.draw(at:p(x-align*d.width, y+d.height*0.5))
}
func point(_ a:Sample) -> NSPoint { p(175+a.x*0.175, 1062-a.z*0.175) }
func number(_ i:Int) -> NSPoint {point(road[i])}
func top(_ a:NSPoint) -> Double {Double(height)-a.y}
func fmt(_ d:Double, _ dec:Int=2) -> String { String(format:"%.*f",dec,d) }
func label(_ station:Int,_ name:String,_ caption:String,_ dx:Double,_ dy:Double, _ c:NSColor=ink) {
    let a=number(station)
    let x=a.x+dx,y=top(a)+dy
    let align:Double = dx < 0 ? 1:0
    let q:Double = dx < 0 ? 13 : -13
    line([a,p(x+q,y)],dim,2)
    circle(a,10,base);circle(a,6,c)
    text(name,x,y-12,23,c,.semibold,align)
    text(caption,x,y+18,18,fog,.regular,align)
}
rect(0,0,1840,1420,base)
text("折云山    /    回声公路",64,61,43,ink,.bold)
text("东坡长线",493,61,40,amber,.semibold)
text("ALTITUDE      ·      ROUTE STUDY      /      R24",1770,64,20,fog,.medium,1)
line([p(65,113),p(1772,113)],dim,1)
rect(64,150,1030,1085,dark)
for ix in 0...5 {
    let x=175+Double(ix)*175
    line([p(x,150),p(x,1235)],grid,1)
}
for iz in -1...5 {
    let y=1062-Double(iz)*175
    if y<1235 {line([p(64,y),p(1094,y)],grid,1)}
}
text("N",112,197,20,fog,.semibold,0.5)
line([p(112,266),p(112,226)],fog,2)
line([p(105,242),p(112,226),p(119,242)],fog,2)
let map = road.map(point)
line(map,base,14)
line(Array(map[0...12770]),amber,7)
line(Array(map[12770...]),ice,7)
for (s,_,braking) in keys where braking>0 && s>0 && s<12770 {
    circle(number(Int(s)),3.8,orange)
}
label(0,"起点    1,000 m","东山口",-24,64)
label(1890,"01   双回头弯","1.89 km   /   右 149°",95,72,amber)
label(3434,"花岗岩坡","3.43 km   /   右 149°",78,65)
label(5668,"风口","5.67 km   /   短上坡",90,-35)
label(6680,"02   下坡急右","6.68 km   /   右 152°",120,25,amber)
label(8084,"03   回声壁","8.08 km   /   左 148°",-70,-44,amber)
label(8784,"折返","8.78 km   /   右 172°",105,36)
label(11788,"望桥弯","11.79 km   /   右 152°",135,-7)
label(12770,"原短线起点","12.77 km",-55,64,ice)
label(14560,"赤弓桥终点","14.56 km   /   66 m",13,-119,ice)
text("水平投影",107,318,21,ink,.medium)
for (j,v) in [("新增路段与接入段",amber),("积极制动位置",orange),("原 1.79 km 短线",ice)].enumerated() {
    let y=365+Double(j)*40
    line([p(110,y),p(143,y)],v.1,6)
    text(v.0,161,y,19,fog)
}
let barX:Double=842,barY:Double=1184
line([p(barX,barY),p(barX+175,barY)],fog,3)
for j in 0...2 {let x=barX+Double(j)*87.5;line([p(x,barY-5),p(x,barY+5)],fog,2)}
text("1 km",barX+175,barY-24,17,fog,.regular,1)

// Right panel. Score follows the production +1 s hit cost.
let left:Double=1150
text("14.56 km",left,198,58,ink,.bold)
text("933.87 m  落差",left+332,202,33,amber,.medium)
text("新增 68 弯    /    最小半径 31.7 m    /    最大下坡 11.3%",left,259,21,fog)
line([p(left,303),p(1771,303)],dim,1)
text("模拟键盘全程对照",left,359,30,ink,.semibold)
text("每 133 ms 决策一次   ·   无附加延迟   ·   每撞一次加 1 秒",left,402,20,fog)
for (s,x,a) in [("操作",left,0.0),("行驶用时",1460.0,1.0),("碰撞",1595.0,1.0),("计时成绩",1770.0,1.0)] {
    text(s,x,462,19,fog,.medium,a)
}
for (j,v) in [("quick","积极制动"),("lift","弯中松油"),("brake","保守制动"),("floor","持续满油")].enumerated() {
    let r=laps.first{$0[2]==v.0}!
    let y=515+Double(j)*55
    let c = j==0 ? ice:ink
    text(v.1,left,y,23,c,.medium)
    for (i,x) in [(8,1460.0),(9,1595.0),(10,1770.0)] {
        let d=Double(r[i])!
        let cs=Int((d*100).rounded(.toNearestOrAwayFromZero))
        let t=i==9 ? r[i] : String(format:"%d:%02d.%02d",cs/6000,cs/100%60,cs%100)
        text(t,x,y,24,c,i==10 ? .semibold:.regular,1)
    }
}
line([p(left,732),p(1771,732)],dim,1)
text("同速接近急弯，制动能省多少时间",left,785,30,ink,.semibold)
text("从入弯前 65 m 开始对比，到出弯后 65 m 结束。",left,832,20,fog)
text("仅改变油刹规则，方向键判断保持一致。",left,864,20,fog)
for (s,x,a) in [("位置",left,0.0),("制动出弯",1458.0,1.0),("松油出弯",1622.0,1.0),("净省时",1770.0,1.0)] {
    text(s,x,926,19,fog,.medium,a)
}
for (i,s) in ["1890","6680","8084"].enumerated() {
    let rows=windows.filter{$0[1]==s}
    let a=rows.first{$0[17]=="quick"}!,b=rows.first{$0[17]=="lift"}!
    let y=980+Double(i)*63
    text("0"+String(i+1),left,y,24,amber,.semibold)
    text(fmt(Double(a[11])!,1)+" km/h",1458,y,23,ink,.medium,1)
    text(fmt(Double(b[11])!,1)+" km/h",1622,y,23,ink,.medium,1)
    text(fmt(Double(b[15])!-Double(a[15])!)+" s",1770,y,24,ice,.semibold,1)
}
text("三处松油均撞护栏两次，净省时包含罚时。",left,1176,20,fog)
text("各弯从起点重新跑到对比位置，保留进弯前的车身状态。",left,1213,19,fog)
line([p(64,1282),p(1770,1282)],dim,1)
text("数据来自离线车辆模型与模拟输入。地图按 XZ 坐标等比例绘制，地名为设计提案。",64,1337,23,ink,.medium)
text("非实机画面，未验证真人或手机操作。",1770,1338,20,fog,.medium,1)
let payload=img.representation(using:.png,properties:[:])!
try payload.write(to:wd.appendingPathComponent("road.png"), options:.withoutOverwriting)
