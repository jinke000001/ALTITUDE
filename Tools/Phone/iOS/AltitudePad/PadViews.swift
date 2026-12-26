import SwiftUI

enum Ink {
    static let background = Color(red: 0.024, green: 0.110, blue: 0.137)
    static let panel = Color(red: 0.072, green: 0.188, blue: 0.224)
    static let line = Color(red: 0.21, green: 0.32, blue: 0.35)
    static let paper = Color(red: 0.964, green: 0.965, blue: 0.919)
    static let smoke = Color(red: 0.632, green: 0.769, blue: 0.778)
    static let orange = Color(red: 1.0, green: 0.46, blue: 0.208)
    static let mint = Color(red: 0.61, green: 0.9, blue: 0.76)
}

struct SportLabel {
    let name, route, left, right, reset: String
    init(_ name: String, _ route: String, _ left: String, _ right: String, _ reset: String) {
        self.name = name; self.route = route; self.left = left; self.right = right; self.reset = reset
    }
    static let all = [
        SportLabel("雨夜拉力","回声公路","刹车","油门","回到路上"),
        SportLabel("高山滑雪","雪碗回转","刹车","收身","回到雪道"),
        SportLabel("山地车速降","金松木道","减速","压车","回到赛道"),
        SportLabel("峡谷轻型机","逆流","减速","加速","复飞"),
        SportLabel("翼装飞行","穿石门","减速","开伞","重置位置"),
        SportLabel("校准","双轴练习","左键","右键","重置位置"),
        SportLabel("驾驶练习","试车场","刹车","油门","回到路上")
    ]
}

struct AltitudeMark: View {
    var body: some View {
        HStack(spacing: 9) {
            Rectangle().fill(Ink.orange).frame(width: 9, height: 14)
                .transformEffect(CGAffineTransform(a:1,b:0,c:-0.39,d:1,tx:2,ty:0))
            Text("ALTITUDE").font(.system(size: 14, weight: .heavy)).tracking(2.0)
        }.foregroundStyle(Ink.paper)
    }
}

private struct PadButtonStyle: ButtonStyle {
    func makeBody(configuration: Configuration) -> some View {
        configuration.label.opacity(configuration.isPressed ? 0.7 : 1)
    }
}

struct PadButton: View {
    let title: String
    var icon: String?
    var primary = false
    var accent = false
    var enabled = true
    var perform: () -> Void

    var body: some View {
        Button(action: perform) {
            VStack(spacing: 5) {
                if let icon {
                    Image(systemName: icon).font(.system(size: 22, weight: .medium))
                }
                HStack(spacing: 6) {
                    if !enabled && primary { Image(systemName:"lock.fill").font(.system(size:13)) }
                    Text(title).font(.system(size: 17, weight: .semibold)).lineLimit(1).minimumScaleFactor(0.65)
                }
            }
            .padding(.horizontal, 8)
            .frame(maxWidth: .infinity,maxHeight: .infinity)
            .contentShape(Rectangle())
            .foregroundStyle(!enabled ? Ink.smoke : primary ? Ink.background : (accent ? Ink.mint : Ink.paper))
            .background(!enabled ? Ink.background : primary ? Ink.orange : Ink.panel, in: RoundedRectangle(cornerRadius: 16))
            .overlay { RoundedRectangle(cornerRadius: 16).strokeBorder(primary && enabled ? Ink.orange : Ink.line, lineWidth: 1) }
        }
        .buttonStyle(PadButtonStyle())
        .disabled(!enabled)
        .accessibilityHint(enabled ? "" : "回正后可用")
    }
}

/// Vector illustration of the ridge and bridge. Drawn once with no image assets or web calls.
struct Ridge: View {
    var body: some View {
        Canvas { context, size in
            let w = size.width, h = size.height
            func at(_ x: Double, _ y: Double) -> CGPoint { CGPoint(x: x*w/500, y: y*h/200) }
            func line(_ points: [(Double, Double)], _ color: Color, _ width: CGFloat = 0) {
                var p = Path()
                for (i, xy) in points.enumerated() {
                    if i == 0 { p.move(to: at(xy.0,xy.1)) }
                    else { p.addLine(to: at(xy.0,xy.1)) }
                }
                if width > 0 { context.stroke(p,with: .color(color),lineWidth:width) }
                else { p.closeSubpath();context.fill(p,with:.color(color)) }
            }
            let sun = Path(ellipseIn: CGRect(x:w*0.72,y:h*0.14,width:h*0.32,height:h*0.32))
            context.fill(sun,with:.color(Ink.orange.opacity(0.84)))
            line([(50,200),(146,97),(197,118),(265,47),(279,56),(319,11),(338,39),(352,46),(390,103),(474,41),(500,70),(500,200)],Ink.smoke.opacity(0.95))
            let rock = Color(red:0.22,green:0.34,blue:0.39)
            line([(120,200),(265,47),(244,86),(261,73),(252,95),(309,39),(292,80),(318,29),(327,58),(335,46),(377,99),(388,111),(470,56),(500,84),(500,200)],rock)
            line([(300,127),(317,56),(335,97),(342,82),(371,122),(442,89),(462,74),(500,98),(500,200),(290,199)],Ink.panel.opacity(0.63))
            line([(0,150),(67,104),(140,157),(252,112),(328,161),(380,138),(405,151),(461,122),(500,101),(500,200),(0,200)],Ink.background.opacity(0.63))
            line([(0,119),(80,140),(185,124),(291,159),(305,175),(330,187),(348,200),(0,200)],Ink.background)
            line([(500,128),(455,145),(436,188),(395,200),(500,200)],Ink.background)
            let bridge = Ink.orange.opacity(0.96)
            line([(254,150),(476,150)],bridge,2.3)
            var arch = Path()
            arch.move(to:at(291,180));arch.addQuadCurve(to:at(439,180),control:at(365,124))
            context.stroke(arch,with:.color(bridge),lineWidth:2.2)
            for x in stride(from:294,through:436,by:14) {
                let y = 152 + pow((Double(x)-365)/74, 2)*28
                line([(Double(x),151),(Double(x),y)],bridge,1.3)
            }
        }
        .background(LinearGradient(colors:[Ink.panel, Color(red:0.28,green:0.42,blue:0.42)],startPoint:.topLeading,endPoint:.bottomTrailing))
        .overlay { LinearGradient(colors:[Ink.panel,Ink.panel.opacity(0.75),.clear],startPoint:.leading,endPoint:.trailing) }
        .clipShape(RoundedRectangle(cornerRadius: 17))
    }
}

private struct Crosshair: View {
    let display: PadDisplay
    var body: some View {
        GeometryReader { geo in
            ZStack {
                RoundedRectangle(cornerRadius: 13).fill(Ink.panel)
                Path { p in
                    let x = geo.size.width/2, y = geo.size.height/2
                    p.move(to:.init(x:10,y:y));p.addLine(to:.init(x:geo.size.width-10,y:y))
                    p.move(to:.init(x:x,y:9));p.addLine(to:.init(x:x,y:geo.size.height-9))
                }.stroke(Ink.smoke.opacity(0.48),lineWidth:1)
                Circle().stroke(Ink.line,lineWidth:1).padding(7)
                Circle().fill(Ink.mint).frame(width: 13,height:13)
                    .offset(x: (geo.size.width-26)*Double(display.steer)/2000,
                            y: (geo.size.height-24)*Double(display.pitch)/2000)
            }
        }
        .accessibilityLabel("左右转向，上下俯仰")
    }
}

struct Pedal: View {
    let title: String
    let gas: Bool
    let apply: (Bool) -> Void
    @State private var down = false
    var body: some View {
        ZStack {
            RoundedRectangle(cornerRadius: 24).fill(
                LinearGradient(colors: gas ? [Color.orange.opacity(0.90), Ink.orange, Color(red:0.82,green:0.28,blue:0.11)] : [Ink.line,Ink.panel],
                               startPoint:.topLeading,endPoint:.bottomTrailing))
            if down {
                RoundedRectangle(cornerRadius:24).fill(gas ? Color.white.opacity(0.42) : Color.red.opacity(0.8))
                RoundedRectangle(cornerRadius:24).strokeBorder(Ink.paper,lineWidth:4)
            }
            VStack(spacing: 14) {
                Text(title).font(.system(size:34, weight:.bold))
                HStack(spacing: 4) {
                    ForEach(0..<10,id:\.self) { _ in
                        Rectangle().frame(width: 4,height:11).rotationEffect(.degrees(22))
                    }
                }.opacity(0.5)
            }.foregroundStyle(gas ? Ink.background : Ink.paper)
            #if os(iOS)
            TouchSurface { value in
                down = value
                apply(value)
            }
            #endif
        }
        .accessibilityElement(children:.combine)
        .accessibilityLabel(title)
    }
}

#if os(iOS)
/// One independently tracked touch per pedal. Dragging off a pedal releases it;
/// it cannot be re-engaged without a new touch. App suspension also clears both.
private struct TouchSurface: UIViewRepresentable {
    var set: (Bool) -> Void
    func makeUIView(context: Context) -> PadTouchView {
        let v = PadTouchView()
        v.onChange = set
        return v
    }
    func updateUIView(_ view: PadTouchView, context: Context) { view.onChange = set }
    final class PadTouchView: UIView {
        var onChange: ((Bool) -> Void)?
        weak var owner: UITouch?
        override func touchesBegan(_ touches: Set<UITouch>, with event: UIEvent?) {
            guard owner == nil, let touch = touches.first else { return }
            owner = touch
            onChange?(true)
        }
        override func touchesMoved(_ touches: Set<UITouch>, with event: UIEvent?) {
            if let owner, !bounds.contains(owner.location(in: self)) { release() }
        }
        override func touchesEnded(_ touches: Set<UITouch>, with event: UIEvent?) { release() }
        override func touchesCancelled(_ touches: Set<UITouch>, with event: UIEvent?) { release() }
        private func release() {
            guard owner != nil else { return }
            owner = nil; onChange?(false)
        }
    }
}
#endif

struct Welcome: View {
    let phase: PadConnection
    let message: String?
    let scan, resume, disconnect: () -> Void
    var motion: Bool = true
    var waiting: Bool { phase == .connecting || phase == .reconnecting || phase == .suspended }
    var title: String {
        if message != nil { return "还没连上 Mac" }
        switch phase {
        case .connecting: return "正在连接 Mac"
        case .reconnecting: return "正在恢复连接"
        case .suspended: return "控制已暂停"
        case .expired: return "连接码已失效"
        case .unavailable: return "未获本地网络许可"
        case .online: return motion ? "体感已连接，横握手机" : "触控已连接，横握手机"
        default: return "折云山 · 体感手柄"
        }
    }
    var detail: String {
        if let message { return message }
        switch phase {
        case .reconnecting, .suspended: return "输入已清空。连接恢复后请先回正，再点继续。"
        case .connecting: return "请让两台设备加入同一个 Wi-Fi，并允许本地网络访问。"
        case .online:
            let hold = motion ? "长边水平，屏幕朝自己，与桌面约成 45–60°。" : "松开手指，横过来后点「松手回正」。"
            return hold + "画面不转时，在控制中心检查「竖排方向锁定」。"
        case .expired: return "在 Mac 按 M，再用手柄扫描新码。"
        case .unavailable: return "「设置」→「隐私与安全性」→「本地网络」。也可在 Mac 按 T，用系统相机扫码。"
        default: return "在 Mac 游戏按 M，再点「扫描体感连接码」。相机只识别连接码，不保存画面。"
        }
    }

    var body: some View {
        GeometryReader { geo in
            let narrow = geo.size.width < geo.size.height
            let compact = geo.size.height < 330
            VStack(spacing:compact ? 6 : 17) {
                HStack {
                    AltitudeMark()
                    Spacer()
                    Text("折云山").tracking(3).font(.system(size:14,weight:.semibold)).foregroundStyle(Ink.smoke)
                }.frame(height:22)
                Spacer(minLength:0)
                if narrow && geo.size.height>520 {
                    Ridge().frame(height:min(195,geo.size.height*0.25))
                }
                Text(title).font(.system(size:compact ? 22 : 27,weight:.bold))
                Text(detail).font(.system(size:compact ? 14 : 16,weight:.medium)).lineSpacing(4)
                    .foregroundStyle(Ink.smoke).multilineTextAlignment(.center).frame(maxWidth:470)
                if waiting {ProgressView().tint(Ink.paper)}
                Spacer(minLength:0)
                if phase == .unavailable {
                    PadButton(title:"重新连接",primary:true,perform:resume).frame(height:compact ? 42 : 54)
                }
                if waiting || phase == .online || phase == .unavailable {
                    PadButton(title:"断开连接",perform:disconnect).frame(height:compact ? 42 : 50)
                } else {
                    PadButton(title:"扫描体感连接码",primary:true,perform:scan).frame(height:compact ? 48 : 58)
                }
            }.frame(maxWidth:520).padding(.vertical,compact ? 9 : 20).padding(.horizontal,20)
                .frame(maxWidth:.infinity,maxHeight:.infinity).foregroundStyle(Ink.paper)
        }.background(Ink.background.ignoresSafeArea())
    }
}

// Match the browser hardware dial stick's radial dead zone and progressive response curve.
enum StickTransfer {
    static func axis(_ delta:Double, span:Double)->Double {
        guard delta.isFinite, span>4 else {return 0}
        let dead=max(4,span*0.065)
        guard abs(delta)>dead else {return 0}
        let u=min(1,(abs(delta)-dead)/(span-dead))
        let mag=u*(0.76+0.24*u)
        return copysign(mag,delta)
    }
    static func vector(dx:Double, dy:Double, span:Double)->(Double,Double) {
        guard dx.isFinite, dy.isFinite, span>4 else {return (0,0)}
        let dist=hypot(dx,dy)
        let dead=max(4,span*0.065)
        guard dist>dead else {return (0,0)}
        let u=min(1,(dist-dead)/(span-dead))
        let mag=u*(0.76+0.24*u)
        let ux=dx/dist, uy=dy/dist
        let corner=1+0.48*abs(ux*uy)
        return (max(-1,min(1,ux*mag*corner)), max(-1,min(1,uy*mag*corner)))
    }
}

private struct DialStickView: View {
    let display: PadDisplay
    let steerFocus: Bool
    var body: some View {
        GeometryReader { geo in
            let size = max(120, min(260, min(geo.size.width, geo.size.height) * 0.90))
            let travel = size * 0.245
            let sx = Double(display.steer) / 1000.0
            let sy = Double(display.pitch) / 1000.0
            let norm = max(1.0, hypot(sx, sy))
            let ox = (sx / norm) * min(1.0, hypot(sx, sy)) * travel
            let oy = (sy / norm) * min(1.0, hypot(sx, sy)) * travel
            ZStack {
                RoundedRectangle(cornerRadius: 24)
                    .fill(Color(red: 0.065, green: 0.085, blue: 0.105))
                    .overlay { RoundedRectangle(cornerRadius: 24).strokeBorder(Ink.line.opacity(0.65), lineWidth: 1) }
                ZStack {
                    Circle()
                        .fill(RadialGradient(colors: [Color(white: 0.15), Color(white: 0.07)], center: .center, startRadius: 4, endRadius: size * 0.5))
                        .overlay { Circle().strokeBorder(Color.white.opacity(0.18), lineWidth: 1.5) }
                        .shadow(color: .black.opacity(0.65), radius: 12, y: 6)
                    Canvas { ctx, sz in
                        let c = CGPoint(x: sz.width / 2, y: sz.height / 2)
                        let r = min(sz.width, sz.height) / 2
                        for i in 0..<60 where i % 15 != 0 {
                            let a = Double(i) * .pi / 30.0
                            let major = i % 5 == 0
                            let r0 = r * (major ? 0.83 : 0.87), r1 = r * 0.92
                            var p = Path()
                            p.move(to: CGPoint(x: c.x + r0 * sin(a), y: c.y - r0 * cos(a)))
                            p.addLine(to: CGPoint(x: c.x + r1 * sin(a), y: c.y - r1 * cos(a)))
                            ctx.stroke(p, with: .color(.white.opacity(major ? 0.45 : 0.20)), lineWidth: major ? 1.4 : 0.8)
                        }
                        func tri(_ angle: Double, _ col: Color) {
                            let tip = CGPoint(x: c.x + r * 0.94 * sin(angle), y: c.y - r * 0.94 * cos(angle))
                            let b1 = CGPoint(x: c.x + r * 0.83 * sin(angle - 0.075), y: c.y - r * 0.83 * cos(angle - 0.075))
                            let b2 = CGPoint(x: c.x + r * 0.83 * sin(angle + 0.075), y: c.y - r * 0.83 * cos(angle + 0.075))
                            var p = Path(); p.move(to: tip); p.addLine(to: b1); p.addLine(to: b2); p.closeSubpath()
                            ctx.fill(p, with: .color(col))
                        }
                        tri(.pi / 2, .white); tri(-.pi / 2, .white)
                        tri(0, .white.opacity(steerFocus ? 0.35 : 1.0)); tri(.pi, .white.opacity(steerFocus ? 0.35 : 1.0))
                        let diag: [Double] = [.pi / 4, 3 * .pi / 4, -3 * .pi / 4, -.pi / 4]
                        for d in diag {
                            tri(d, Color.gray.opacity(steerFocus ? 0.25 : 0.6))
                        }
                    }
                    Circle()
                        .fill(RadialGradient(colors: [Color(white: 0.11), Color(white: 0.04)], center: .center, startRadius: 2, endRadius: size * 0.34))
                        .frame(width: size * 0.69, height: size * 0.69)
                    ZStack {
                        Circle()
                            .fill(RadialGradient(colors: [Color(red: 1.0, green: 0.53, blue: 0.30), Ink.orange, Color(red: 0.78, green: 0.25, blue: 0.08)], center: .topLeading, startRadius: 2, endRadius: size * 0.24))
                            .shadow(color: .black.opacity(0.75), radius: 8, y: 4)
                        VStack(spacing: size * 0.022) {
                            ForEach(0..<3, id: \.self) { _ in
                                HStack(spacing: size * 0.022) {
                                    ForEach(0..<3, id: \.self) { _ in
                                        Circle().fill(Color(red: 0.56, green: 0.16, blue: 0.04)).frame(width: size * 0.032, height: size * 0.032)
                                    }
                                }
                            }
                        }
                    }
                    .frame(width: size * 0.43, height: size * 0.43)
                    .offset(x: ox, y: oy)
                }
                .frame(width: size, height: size)
            }
        }
        .accessibilityLabel("左手模拟摇杆")
    }
}

#if os(iOS)
private struct StickSurface:UIViewRepresentable {
    var steer:(Double,Double)->Void
    func makeUIView(context:Context)->StickView {
        let surface=StickView()
        surface.steer=steer
        return surface
    }
    func updateUIView(_ view:StickView,context:Context){view.steer=steer}
    final class StickView:UIView {
        weak var owner:UITouch?
        var steer:((Double,Double)->Void)?
        var zero:CGPoint = .zero
        override func touchesBegan(_ touches:Set<UITouch>,with event:UIEvent?) {
            guard owner==nil,let first=touches.first else {return}
            owner=first
            zero=first.location(in:self)
            steer?(0,0)
        }
        override func touchesMoved(_ touches:Set<UITouch>,with event:UIEvent?) {
            guard let owner, touches.contains(owner) else {return}
            let here=owner.location(in:self)
            let dial=max(120,min(260,min(bounds.width,bounds.height)*0.90))
            let span=max(44,min(74,dial*0.30))
            let (dx,dy)=StickTransfer.vector(dx:here.x-zero.x,dy:here.y-zero.y,span:span)
            steer?(dx,dy)
        }
        override func touchesEnded(_ touches:Set<UITouch>,with event:UIEvent?) {clear()}
        override func touchesCancelled(_ touches:Set<UITouch>,with event:UIEvent?) {clear()}
        override func didMoveToWindow() { if window==nil {clear()} }
        private func clear() {
            guard owner != nil else {return}
            owner=nil
            steer?(0,0)
        }
    }
}
#endif

struct ControllerPanel: View {
    let display: PadDisplay
    let level: Int
    var motionHint: String? = nil
    var gripHint: String? = nil
    let tap: (Int) -> Void
    let pedal: (Int, Bool) -> Void
    let adjust: () -> Void
    let disconnect: () -> Void
    var toggleInput:()->Void = {}
    var steer:(Double,Double)->Void = {_,_ in}

    private var sport: SportLabel { SportLabel.all[display.sport] }
    private var menu: Bool { display.screen == 0 }
    private var routeName: String {
        if display.reportedRoute==1 && display.sport==4 { return "双石门" }
        if display.reportedRoute==2 {
            switch display.sport {
            case 2:return "西坡环线"
            case 4:return "双岸归航"
            default:break
            }
        }
        return sport.route
    }
    private var lineTitle: String {
        if display.reportedRoute==0 { return "选择运动" }
        let full=display.reportedRoute==2
        switch display.sport {
        case 0:return full ? "全程 · 14.56 km" : "短线 · 1.79 km"
        case 1:return full ? "全程 · 6.41 km" : "短线 · 1.15 km"
        case 2:return full ? "全程 · 4.00 km" : "短线 · 0.90 km"
        case 3:return full ? "全程 · 17.14 km" : "短线 · 2.31 km"
        default:return full ? "全程" : "短线"
        }
    }
    private var destination: String {
        guard menu && display.reportedRoute>0 else { return routeName }
        let full=display.reportedRoute==2
        switch display.sport {
        case 0:return full ? "东山口 → 白石村" : "望桥台 → 白石村"
        case 1:return full ? "北脊风口 → 雪鞍站" : "北坡雪碗 → 雪鞍站"
        case 2:return "雪鞍站 → 西桥头"
        case 3:return full ? "回青湖 → 冰川源头" : "回青湖 → 冰川谷口"
        case 4:return "石门崖 → 湖西草甸"
        default:return routeName
        }
    }
    private var finished: Bool { display.screen == 4 }
    private var relay: Bool { display.dual && finished && display.sport == 1 }
    private var sensitivity: String { ["稳健", "标准", "敏捷"][level] }
    private var instruction: String {
        if !display.motion {
            switch display.sport {
            case 1:return "上推压刃 · 下拉减速"
            case 3,4,5:return "下拉抬头 · 上推俯冲"
            case 2:return "左右滑动 · 坡顶松开压车键"
            default:return "左右滑动 · 松手回中"
            }
        }
        switch display.sport {
        case 1: return "左右换刃 · 前倾压刃，后仰减速"
        case 2: return "左右转向 · 坡顶松开压车键起跳"
        case 3: return "左右滚转 · 后拉抬头，前推俯冲"
        case 4,5: return "左右转向 · 后拉抬头，前推俯冲"
        default: return "像转方向盘一样左右转动手机"
        }
    }
    private var connectionText:String {
        let input = display.motion ? "体感" : "触控"
        let state = display.lost ? "已重连" : "已连接"
        return input+state+" · "+(display.centered ? "已回正" : "请回正")
    }
    private var primaryTitle: String {
        if !display.centered { return menu ? "回正后出发" : finished ? "回正后重试" : "回正后继续" }
        return menu ? "出发" : finished ? "再来一次" : "继续"
    }
    private var hint: String {
        if let motionHint { return motionHint }
        if !display.centered, let gripHint { return gripHint }
        switch display.issue {
        case 1: return "请先松开两个踏板"
        case 2: return "请横握，松开踏板再点回正"
        case 3: return "动作信号已断，请重新回正"
        default: break
        }
        if !display.centered && !display.motion { return "松开手指后，点回正" }
        if !display.centered { return menu && !display.lost ? "选好运动后，横握手机点回正" : "横握，松开踏板后点回正" }
        if relay { return "雪鞍站换车 · 金松木道" }
        return menu ? instruction : finished ? "看看成绩，再跑一次" : "确认准备好，再继续"
    }

    var body: some View {
        GeometryReader { geo in
            let compact = geo.size.height < 320
            let gap: CGFloat = compact ? 7 : 10
            VStack(spacing:gap) {
                HStack(spacing:14) {
                    AltitudeMark()
                    Text(sport.name + "  /  " + (display.live ? instruction : display.reportedRoute==0 && display.offersLength ? "看 Mac 确认线路" : routeName))
                        .font(.system(size:13,weight:.medium)).minimumScaleFactor(0.76).foregroundStyle(Ink.smoke)
                    Spacer(minLength: 2)
                    Circle().fill(display.centered ? Ink.mint : Ink.orange).frame(width:7,height:7)
                    Text(connectionText).layoutPriority(1)
                        .font(.system(size:13,weight:.medium))
                        .foregroundStyle(display.centered ? Ink.mint : Ink.orange)
                }.lineLimit(1).frame(height:22)
                if display.live {
                    HStack(spacing:gap) {
                        if display.motion {
                            Pedal(title:sport.left,gas:false) { pedal(2,$0) }
                        } else {
                            DialStickView(display:display,steerFocus:display.sport==0||display.sport==6)
                                #if os(iOS)
                                .overlay { StickSurface(steer:steer) }
                                #endif
                                .frame(width:geo.size.width*0.44)
                        }
                        VStack(spacing:gap) {
                            if display.motion { Crosshair(display:display) }
                            else {
                                VStack(spacing:4){
                                    Image(systemName:"dial.medium").font(.title3)
                                    Text(display.sport==4 ? "到伞区再长按" : "左手摇杆")
                                        .font(.system(size:12,weight:.medium)).lineLimit(1).minimumScaleFactor(0.75)
                                }.foregroundStyle(Ink.smoke).frame(maxHeight:.infinity)
                            }
                            PadButton(title:"暂停"){tap(4)}.frame(height: compact ? 40 : 48)
                            if display.sport != 5 {
                                if display.screen == 1 {
                                    Text("准备出发").font(.system(size:15,weight:.medium)).foregroundStyle(Ink.smoke)
                                        .frame(height: compact ? 40 : 48)
                                } else {
                                    PadButton(title:sport.reset){tap(5)}.frame(height: compact ? 40 : 48)
                                }
                            }
                            PadButton(title:"回正",accent:true){tap(8)}.frame(height: compact ? 40 : 48)
                        }.frame(width:geo.size.width*(display.motion ? 0.22 : 0.16))
                        if display.motion {
                            Pedal(title:sport.right,gas:true) { pedal(1,$0) }
                        } else {
                            HStack(alignment:.bottom,spacing:gap) {
                                Pedal(title:sport.left,gas:false) { pedal(2,$0) }
                                    .frame(height:max(72,(geo.size.height-44)*0.76))
                                Pedal(title:sport.right,gas:true) { pedal(1,$0) }
                                    .frame(height:max(82,(geo.size.height-44)*0.90))
                            }
                        }
                    }
                } else {
                    HStack(spacing:gap) {
                        PadButton(title:menu ? "上一项" : relay ? "接力骑行" : "重试",
                                  icon:menu ? "chevron.left" : relay ? "bicycle" : "arrow.clockwise",
                                  accent:relay,enabled:menu || display.centered) { tap(menu ? 1 : relay ? 2 : 6) }
                            .frame(width:geo.size.width*0.19)
                        ZStack(alignment:.leading) {
                            Ridge()
                            VStack(alignment:.leading,spacing:5) {
                                Text((!display.centered && gripHint != nil) || display.issue == 2 ? "请调整握姿" : display.issue == 3 ? "动作信号中断" : display.lost ? "连接已恢复" : menu ? lineTitle : finished ? "已完赛" : "已暂停")
                                    .font(.system(size:13,weight:.semibold)).foregroundStyle(Color(red:1,green:0.75,blue:0.56))
                                Text(destination).font(.system(size:compact ? 24 : 32,weight:.bold)).lineLimit(1).minimumScaleFactor(0.7)
                                Text(hint).font(.system(size:14,weight:.medium)).lineLimit(1).minimumScaleFactor(0.7)
                                    .foregroundStyle(!display.centered && gripHint != nil ? Color(red:1,green:0.79,blue:0.47) : Ink.paper)
                            }.padding(.horizontal, 15).foregroundStyle(Ink.paper)
                        }
                        PadButton(title:menu ? "下一项" : "山图", icon:menu ? "chevron.right" : "house") { tap(menu ? 2 : 7) }
                            .frame(width:geo.size.width*0.19)
                    }
                    HStack(spacing: gap) {
                        let tight=display.offersLength && geo.size.width<720
                        if menu && display.sport<5 { PadButton(title:tight ? "计时/自由":"计时 / 自由"){tap(9)} }
                        if display.offersLength {
                            PadButton(title:tight ? "短线/全程":"短线 / 全程",accent:true,enabled:!display.lost){tap(11)}
                        }
                        if menu && display.dual { PadButton(title:"山图",accent:true){tap(7)} }
                        if display.dual {
                            PadButton(title:display.motion ? "改用触控" : "改用体感",accent:true){toggleInput()}
                        }
                        PadButton(title:(tight ? "灵敏度·":"灵敏度 · ") + sensitivity){adjust()}
                        PadButton(title:"断开连接"){disconnect()}
                    }.frame(height: compact ? 42 : 48)
                    HStack(spacing:gap) {
                        PadButton(title:display.centered ? "重新回正" : "松手回正",primary:!display.centered,
                                  accent:true,enabled:motionHint == nil){tap(8)}
                        PadButton(title:primaryTitle,primary:true,enabled:display.centered) { tap(finished ? 6 : 3) }
                    }.frame(height: compact ? 48 : 61)
                }
            }.padding(.vertical,compact ? 6 : 11).padding(.horizontal,14)
        }.background(Ink.background.ignoresSafeArea())
    }
}
