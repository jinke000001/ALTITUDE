import SwiftUI
import CoreMotion
import AVFoundation
import UIKit

// Aiming hint only. Both the receiver and the menu still accept the same
// ranges. Hysteresis avoids flashing at a boundary while the player steadies.
private struct GripAdvice {
    private var low = false
    private var crooked = false
    mutating func note(x:Double, y:Double, z:Double) -> String? {
        let norm = sqrt(x*x+y*y+z*z)
        guard norm.isFinite && norm > 0.9 && norm < 1.1 else { return nil }
        // At 80% gain a full push takes 27.225 degrees. Keep the screen
        // at least 11 degrees away from flat throughout that movement.
        low = abs(z) > norm * (low ? 0.73135 : 0.77715)  // cos 43, cos 39
        crooked = abs(y) > abs(x) * (crooked ? 0.17633 : 0.24933) // tan 10, tan 14
        if low { return "屏幕与桌面成 45–60°" }
        if crooked { return "横握，长边调至水平" }
        return nil
    }
}

/// Camera and motion are both opt-in. The receiving Mac does not receive video,
/// raw camera data, gyro rates, geographic information or a unique device ID.
final class ControllerModel: ObservableObject {
    @Published var phase: PadConnection = .idle
    @Published var display = PadDisplay()
    @Published private(set) var scanning = false
    @Published var message: String?
    @Published var motionHint: String?
    @Published var gripHint: String?
    private var advice = GripAdvice()
    private var lastValidMotion = -Double.infinity
    // Callbacks already queued on the main thread may arrive after stop.
    // Scope both the startup warning and sensor samples to one activation.
    private var motionGeneration: UInt = 0
    @Published var level = 1
    @Published var showDisconnect = false
    let session = MotionSession()
    private let manager = CMMotionManager()
    private var waitingForCamera = false
    // A permission alert can make the app inactive. Only a real background
    // transition revokes that scan request. Never revive it with a late reply.
    private(set) var scanGeneration: UInt = 0

    init() {
        session.onChanged = { [weak self] next, status in
            guard let self else { return }
            if self.phase != next || self.display.motion != status.motion {
                self.phase = next
                if next == .online && status.motion { self.startMotion() }
                else {
                    self.stopMotion()
                    UIApplication.shared.isIdleTimerDisabled = next == .online
                }
            }
            if self.display != status {
                if status.centered && !self.display.centered {
                    UIImpactFeedbackGenerator(style:.light).impactOccurred()
                }
                self.display = status
            }
        }
    }

    func scan() {
        guard !waitingForCamera, !scanning else { return }
        message = nil
        if !manager.isDeviceMotionAvailable {
            message = "体感不可用。在 Mac 按 T，用 iPhone 系统相机扫新码玩触控。"
            return
        }
        scanGeneration &+= 1
        let request = scanGeneration
        waitingForCamera = true
        AVCaptureDevice.requestAccess(for:.video) { [weak self] ok in
            DispatchQueue.main.async {
                guard let self, self.scanGeneration == request else { return }
                self.waitingForCamera = false
                self.scanning = ok
                if !ok { self.message = "相机未获许可。可到「设置」→「隐私与安全性」→「相机」查看，或在 Mac 按 T，用系统相机扫码。"}
            }
        }
    }

    // A dismissed camera may still have metadata queued on the main thread.
    // Capture the generation when the view is made, before any result arrives.
    var pair: (NativeInvite) -> Void {
        let generation = scanGeneration
        return { [weak self] invite in
            guard let self, self.consumeScan(generation) else { return }
            self.message = nil
            self.session.start(invite)
        }
    }

    var scanError: (String) -> Void {
        let generation = scanGeneration
        return { [weak self] issue in
            guard let self, self.consumeScan(generation) else { return }
            self.message = issue
        }
    }

    @discardableResult func consumeScan(_ generation: UInt) -> Bool {
        guard scanning, generation == scanGeneration else { return false }
        scanGeneration &+= 1
        scanning = false
        return true
    }

    func startMotion() {
        guard !manager.isDeviceMotionActive else { return }
        motionGeneration &+= 1
        let generation = motionGeneration
        lastValidMotion = -Double.infinity
        motionHint = "正在读取动作数据"
        DispatchQueue.main.asyncAfter(deadline: .now() + 2) { [weak self] in
            guard let self, self.motionGeneration == generation,
                  self.phase == .online, self.display.motion, !self.lastValidMotion.isFinite else { return }
            self.motionHint = self.display.dual ? "未收到动作，点「改用触控」" : "未收到动作数据，请检查动作权限"
        }
        UIApplication.shared.isIdleTimerDisabled = true
        manager.deviceMotionUpdateInterval = 1.0 / 60.0
        manager.startDeviceMotionUpdates(using:.xArbitraryZVertical,to:.main) { [weak self] reading, error in
            guard let self, self.motionGeneration == generation,
                  self.phase == .online, self.display.motion else { return }
            if error != nil {
                if self.display.dual {
                    self.stopMotion()
                    UIApplication.shared.isIdleTimerDisabled = true
                    self.motionHint = "体感不可用，可改用触控"
                    return
                }
                self.session.stop()
                self.message = "动作数据暂不可用。可在 Mac 按 T，用系统相机扫码。"
                return
            }
            guard let data = reading, self.phase == .online else { return }
            let age = ProcessInfo.processInfo.systemUptime - data.timestamp
            guard age >= -0.02 && age < 0.1 else { return }
            self.lastValidMotion = data.timestamp
            if self.motionHint != nil { self.motionHint = nil }
            let g = data.gravity
            let hint = self.display.centered ? nil : self.advice.note(x:g.x,y:g.y,z:g.z)
            if hint != self.gripHint { self.gripHint = hint }
            self.session.update(gravity:MotionSample(stampMicros:Int(data.timestamp*1e6),x:g.x,y:g.y,z:g.z))
        }
    }

    func stopMotion() {
        motionGeneration &+= 1
        manager.stopDeviceMotionUpdates()
        lastValidMotion = -Double.infinity
        motionHint = nil
        gripHint = nil
        advice = GripAdvice()
        UIApplication.shared.isIdleTimerDisabled = false
    }

    func adjust() {
        level = (level + 1) % 3
        session.sensitivity = [80,100,125][level]
    }

    func tap(_ code: Int) {
        if code == 8 && display.motion && ProcessInfo.processInfo.systemUptime - lastValidMotion >= 0.1 {
            motionHint = "动作数据中断，请稍后再点回正"
            return
        }
        session.tap(code)
    }
    func pedal(_ mask: Int, _ down: Bool) { session.pedal(mask,pressed:down) }

    func transition(_ next: ScenePhase) {
        switch next {
        case .active:
            // Returning from a denied permission alert is not a retry request.
            if phase != .unavailable { session.resume() }
        case .inactive:
            // A first network permission dialog may temporarily inactivate the app.
            if phase == .online { session.suspend() }
        case .background:
            scanGeneration &+= 1
            waitingForCamera = false
            scanning = false
            if phase != .unavailable { session.suspend() }
            stopMotion()
        @unknown default: session.suspend()
        }
    }
}

@main struct AltitudePadApp: App {
    @StateObject private var model = ControllerModel()
    @Environment(\.scenePhase) private var scenePhase

    var body: some Scene {
        WindowGroup {
            GeometryReader { geo in
                let wide = geo.size.width > geo.size.height
                ZStack {
                    Ink.background.ignoresSafeArea()
                    if model.scanning {
                        let request = model.scanGeneration
                        QRReader(found:model.pair, failed:model.scanError)
                            .id(request)
                            .ignoresSafeArea()
                        VStack {
                            Text("在 Mac 按 M，把新码放入画面").font(.headline).padding(12).background(.black.opacity(0.68),in:Capsule())
                            Spacer()
                            PadButton(title:"取消"){model.consumeScan(request)}.frame(width:166,height:46)
                        }.foregroundStyle(Ink.paper).padding(13)
                    } else if model.phase == .online && wide {
                        ControllerPanel(display:model.display,level:model.level,motionHint:model.motionHint,gripHint:model.gripHint,tap:model.tap,
                                        pedal:model.pedal,adjust:model.adjust,disconnect:{model.showDisconnect=true},toggleInput:{model.session.switchInput()},steer:model.session.steer)
                    } else {
                        Welcome(phase:model.phase,message:model.message,scan:model.scan,
                                resume:model.session.resume,disconnect:model.session.stop,motion:model.display.motion)
                    }
                }
                .onChange(of: wide) { _, isWide in
                    if !isWide && model.display.live { model.session.suspend(); model.session.resume() }
                }
                .onChange(of:scenePhase) { _,next in model.transition(next) }
                .confirmationDialog("断开后需在 Mac 重新扫码配对",isPresented:$model.showDisconnect,titleVisibility:.visible) {
                    Button("断开",role:.destructive) {model.session.stop()}
                    Button("取消",role:.cancel) {}
                }
                .preferredColorScheme(.dark)
            }
        }
    }
}
