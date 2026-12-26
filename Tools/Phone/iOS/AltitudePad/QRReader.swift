import AVFoundation
import SwiftUI

/// The camera is active only after an explicit tap and only metadata is requested.
/// No footage, snapshots, decoded text or network addresses are retained.
struct QRReader: UIViewControllerRepresentable {
    var found: (NativeInvite) -> Void
    var failed: (String) -> Void

    func makeUIViewController(context: Context) -> ScannerViewController {
        let view = ScannerViewController()
        view.found = found
        view.failed = failed
        return view
    }
    func updateUIViewController(_ uiViewController: ScannerViewController, context: Context) {}
    static func dismantleUIViewController(_ view: ScannerViewController, coordinator: ()) {
        view.stop()
        view.found = nil
        view.failed = nil
    }
}

final class ScannerViewController: UIViewController, AVCaptureMetadataOutputObjectsDelegate {
    var found: ((NativeInvite) -> Void)?
    var failed: ((String) -> Void)?
    private let capture = AVCaptureSession()
    private let worker = DispatchQueue(label: "local.altitude.pad.camera")
    private lazy var preview = AVCaptureVideoPreviewLayer(session: capture)
    private var finished = false
    private var ready = false

    override func viewDidLoad() {
        super.viewDidLoad()
        view.backgroundColor = .black
        preview.videoGravity = .resizeAspectFill
        view.layer.addSublayer(preview)
        guard AVCaptureDevice.authorizationStatus(for: .video) == .authorized else {
            failure("相机未获许可。在 Mac 按 T，用系统相机扫码玩触控。")
            return
        }
        guard let device = AVCaptureDevice.default(.builtInWideAngleCamera, for:.video, position:.back),
              let input = try? AVCaptureDeviceInput(device: device),
              capture.canAddInput(input) else { failure("相机不可用"); return }
        capture.addInput(input)
        let output = AVCaptureMetadataOutput()
        guard capture.canAddOutput(output) else { failure("无法识别连接码");return }
        capture.addOutput(output)
        guard output.availableMetadataObjectTypes.contains(.qr) else { failure("此设备无法扫码");return }
        output.metadataObjectTypes = [.qr]
        output.setMetadataObjectsDelegate(self,queue:.main)
        ready = true
        let session = capture
        worker.async { session.startRunning() }
    }

    private func failure(_ message: String) {
        // Both viewDidLoad and metadata callbacks arrive on the main queue.
        // Claim the first result synchronously. A second frame cannot race it.
        guard !finished else { return }
        stop()
        DispatchQueue.main.async { [weak self] in self?.failed?(message) }
    }

    override func viewDidLayoutSubviews() {
        super.viewDidLayoutSubviews()
        preview.frame = view.bounds
        guard ready, let scene = view.window?.windowScene, let connection = preview.connection else { return }
        let orientation: UIInterfaceOrientation
        if #available(iOS 26, *) { orientation = scene.effectiveGeometry.interfaceOrientation }
        else { orientation = scene.interfaceOrientation }
        let angle: CGFloat
        switch orientation {
        case .landscapeLeft: angle = 180
        case .landscapeRight: angle = 0
        case .portraitUpsideDown: angle = 270
        default: angle = 90
        }
        if connection.isVideoRotationAngleSupported(angle) { connection.videoRotationAngle = angle }
    }

    func stop() {
        finished = true
        let session = capture
        worker.async { if session.isRunning { session.stopRunning() } }
    }

    func metadataOutput(_ output: AVCaptureMetadataOutput, didOutput objects: [AVMetadataObject], from connection: AVCaptureConnection) {
        guard !finished else { return }
        for item in objects {
            guard let qr = item as? AVMetadataMachineReadableCodeObject, qr.type == .qr, let string = qr.stringValue else { continue }
            guard let invitation = NativeInvite(string) else {
                if string.hasPrefix("http://") || string.hasPrefix("https://") { failure("手柄不打开网页。体感请在 Mac 按 M，再扫新码。触控请用系统相机扫 T 码。") }
                else { failure("请在 Mac 游戏里按 M，再用手柄扫描新码。") }
                return
            }
            stop()
            found?(invitation)
            return
        }
    }
}
