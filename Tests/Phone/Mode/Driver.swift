// Extra test-only commands inserted in the local sensor simulator. The
// production WebSocket frames and encrypted handshakes stay unchanged.
extension FeedCheck {
    static var touchStart:Double?
    static func dualSample(){
        guard let start=touchStart else{return}
        pad.steer(0.72*sin((t-start)*2.3),0.62*cos((t-start)*1.7))
    }
    static func dual(_ fields:[Substring])->Bool {
        switch fields[0] {
        case "switch":
            print(pad.switchInput() ? "requested" : "disabled")
            fflush(stdout)
        case "stick":
            pad.steer(Double(fields[1])!,Double(fields[2])!)
        case "touch-wave":
            touchStart=fields[1]=="1" ? t:nil
            if touchStart==nil {pad.steer(0,0)}
        default:return false
        }
        return true
    }
}
