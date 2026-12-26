import Network
import Foundation
import CoreImage

/// The simulated scanner sends the decoded invitation only to an inherited
/// anonymous IPC channel. Never write pairing data to terminal, disk or logs.
enum Scanner {
    static func read(_ image: PairingImage) -> String? {
        let size = image.size
        let frame = CIImage(bitmapData: Data(image.rgba), bytesPerRow: size * 4,
                            size: CGSize(width: size, height: size), format: .RGBA8,
                            colorSpace: CGColorSpaceCreateDeviceRGB())
        let enlarged = frame.oriented(.downMirrored).transformed(by: CGAffineTransform(scaleX: 7, y: 7))
        let detector = CIDetector(ofType: CIDetectorTypeQRCode, context: nil,
                                  options: [CIDetectorAccuracy:CIDetectorAccuracyHigh])
        return (detector?.features(in: enlarged).first as? CIQRCodeFeature)?.messageString
    }
}

