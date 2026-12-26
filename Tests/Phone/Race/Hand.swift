// This file is compiled only with the command-line peer. The real transport
// and phone MotionSession are used without edits. Simulate rotating a grip
// at up to 185 degrees per second. Pedals are strictly pressed or released.
extension FeedCheck {
    static var desired=0.0
    static var last:Double?
    static func sensorStep() {
        let now=t
        let limit=185.0 * min(1.0/30.0,max(0,now-(last ?? now)))
        last=now
        roll+=min(limit,max(-limit,desired-roll))
    }
    static func drive(_ command:String) {
        if command=="switch" {
            desired=0
            if !pad.switchInput(){exit(25)}
            return
        }
        let f=command.split(separator:" ")
        if f.count==2,f[0]=="tap",let key=Int(f[1]),[1,2,3,4,7,8].contains(key) {
            pad.tap(key)
            return
        }
        guard f.count==3,f[0]=="d",let turn=Double(f[1]),turn.isFinite,abs(turn)<=1,
              let press=Int(f[2]),(0...2).contains(press) else {pad.stop();timer.cancel();exit(26)}
        desired=turn*42
        if !pad.display.motion {pad.steer(turn,0)}
        let prior=pad.pedals
        for bit in [1,2] where prior & bit != 0 && press != bit {pad.pedal(bit,pressed:false)}
        if press != 0 && press != prior {pad.pedal(press,pressed:true)}
    }
}
