import Foundation
import AVFoundation
import AppKit
import CoreGraphics
import CoreVideo

// ============================================================================
// Bộ dựng Video Quảng Bá (Promo Trailer) 100% CHUYỂN ĐỘNG 3D THỜI GIAN THỰC
// cho game RETURN 72 (1280x720 @ 30 FPS, H.264 High Profile + Stereo AAC 48kHz)
// Nguồn hình: 1.350 khung hình 3D 30fps quay trực tiếp từ engine Unity (T01..T08)
// ============================================================================

let W = 1280
let H = 720
let FPS: Int32 = 30
let TOTAL_SEC: Double = 45.0
let TOTAL_FRAMES = Int(TOTAL_SEC * Double(FPS))

let rootURL = URL(fileURLWithPath: FileManager.default.currentDirectoryPath)
let tempSilentVideoURL = rootURL.appendingPathComponent("Logs/promo_video_only.mp4")
let audioWavURL = rootURL.appendingPathComponent("Logs/promo_trailer_audio.wav")
let finalOutputURL = rootURL.appendingPathComponent("Builds/RETURN72_Promo_Trailer.mp4")

struct LiveShot {
    let code: String
    let frameCount: Int
    let tStart: Double
    let tEnd: Double
    let tag: String
    let headline: String
    let subline: String
    let isFinale: Bool
}

// Tổng cộng đúng 45.0 giây = 1.350 khung hình 3D chuyển động liên tục @ 30 FPS:
// T01 (5.0s) + T02 (5.5s) + T03 (6.0s) + T04 (5.5s) + T05 (6.0s) + T06 (5.5s) + T07 (5.5s) + T08 (6.0s) = 45.0s
let shots: [LiveShot] = [
    LiveShot(
        code: "T01", frameCount: 150, tStart: 0.0, tEnd: 5.0,
        tag: "GAME TƯƠNG TÁC LỊCH SỬ 3D  •  RETURN 72",
        headline: "THÀNH CỔ QUẢNG TRỊ — HAI DÒNG THỜI GIAN",
        subline: "Từ không gian tưởng niệm thanh bình hôm nay ngược dòng ký ức trở về mùa hè năm 1972",
        isFinale: false
    ),
    LiveShot(
        code: "T02", frameCount: 165, tStart: 5.0, tEnd: 10.5,
        tag: "XUYÊN KHÔNG VỀ MÙA HÈ ĐỎ LỬA (28/6 – 16/9/1972)",
        headline: "NHẬP VAI CHIẾN SĨ TRINH SÁT GIỮA LÒNG THÀNH CỔ",
        subline: "Tái hiện trực quan 81 ngày đêm khói lửa trên nền tảng đồ họa 3D thời gian thực Unity URP",
        isFinale: false
    ),
    LiveShot(
        code: "T03", frameCount: 180, tStart: 10.5, tEnd: 16.5,
        tag: "GAMEPLAY HÀNH ĐỘNG & SINH TỒN GÓC NHÌN THỨ BA",
        headline: "CHIẾN ĐẤU TRỰC DIỆN • ĐIỂM XẠ & NÉM LỰU ĐẠN 3D",
        subline: "Sát cánh cùng AI đồng đội giữ chốt, nâng cấp Bảng Kỹ Năng & thu thập Mảnh Ký Ức Rời Rạc",
        isFinale: false
    ),
    LiveShot(
        code: "T04", frameCount: 165, tStart: 16.5, tEnd: 22.0,
        tag: "ĐỐI ĐẦU CƠ GIỚI HẠNG NẶNG NGOÀI CỬA MỞ",
        headline: "XE TĂNG M48 & THIẾT GIÁP M113 ĐỊCH TIẾN CÔNG BẮN PHÁ",
        subline: "Cảnh báo cơ giới thời gian thực — phối hợp hỏa lực chống tăng bảo vệ tuyến tường Cửa Đông",
        isFinale: false
    ),
    LiveShot(
        code: "T05", frameCount: 180, tStart: 22.0, tEnd: 28.0,
        tag: "KHÔNG KÍCH ÁC LIỆT TRÊN BẦU TRỜI QUẢNG TRỊ",
        headline: "MÁY BAY CƯỜNG KÍCH BỔ NHÀO CẮT CHÙM BOM NỔ LIÊN HOÀN",
        subline: "Quan sát đường bay bổ nhào, tránh vùng oanh kích đỏ và tìm công sự ẩn nấp dưới mưa bom",
        isFinale: false
    ),
    LiveShot(
        code: "T06", frameCount: 165, tStart: 28.0, tEnd: 33.5,
        tag: "3 LÁT CẮT LỊCH SỬ  •  HỒI 2: SÔNG THẠCH HÃN & HẦM TIỀN PHƯƠNG",
        headline: "ĐÊM VƯỢT SÔNG TIẾP TẾ & NGỌN ĐÈN HẦM PHẪU THUẬT",
        subline: "Vác hàng qua bến đò dưới pháo sáng, dìu thương binh về Hầm Dinh Tỉnh Trưởng (tái dựng)",
        isFinale: false
    ),
    LiveShot(
        code: "T07", frameCount: 165, tStart: 33.5, tEnd: 39.0,
        tag: "KỂ CHUYỆN TƯƠNG TÁC  •  3 LỰA CHỌN NHỊ PHÂN (8 TỔ HỢP KÝ ỨC)",
        headline: "GIỮ VỮNG GÓC ĐÔNG BẮC & HỎI ĐÁP TƯ LIỆU CÙNG SALY",
        subline: "Mỗi quyết định để lại dấu ấn riêng cùng bộ nhãn phân loại độ tin cậy tư liệu lịch sử",
        isFinale: false
    ),
    LiveShot(
        code: "T08", frameCount: 180, tStart: 39.0, tEnd: 45.0,
        tag: "",
        headline: "RETURN 72",
        subline: "81 NGÀY ĐÊM BẢO VỆ THÀNH CỔ QUẢNG TRỊ",
        isFinale: true
    )
]

func loadFrameCGImage(code: String, frameIndex: Int, maxCount: Int) -> CGImage? {
    let clamped = max(0, min(maxCount - 1, frameIndex))
    let relPath = String(format: "Logs/promo_live_frames/%@/f%05d.jpg", code, clamped)
    let url = rootURL.appendingPathComponent(relPath)
    guard let nsImg = NSImage(contentsOf: url) else { return nil }
    var rect = CGRect(origin: .zero, size: nsImg.size)
    return nsImg.cgImage(forProposedRect: &rect, context: nil, hints: nil)
}

func clamp01(_ x: Double) -> Double {
    return max(0.0, min(1.0, x))
}

func smoothstep(_ x: Double) -> Double {
    let t = clamp01(x)
    return t * t * (3.0 - 2.0 * t)
}

func drawLiveClipFrame(ctx: CGContext, shot: LiveShot, localFrame: Int, alpha: CGFloat) {
    guard let cg = loadFrameCGImage(code: shot.code, frameIndex: localFrame, maxCount: shot.frameCount) else { return }
    ctx.saveGState()
    ctx.setAlpha(alpha)
    ctx.draw(cg, in: CGRect(x: 0, y: 0, width: W, height: H))
    ctx.restoreGState()
}

func drawTextCentered(_ text: String, rect: CGRect, font: NSFont, color: NSColor, tracking: CGFloat = 0.0) {
    let para = NSMutableParagraphStyle()
    para.alignment = .center
    para.lineBreakMode = .byWordWrapping

    let shadow = NSShadow()
    shadow.shadowColor = NSColor(calibratedWhite: 0.0, alpha: 0.88)
    shadow.shadowBlurRadius = 6.0
    shadow.shadowOffset = NSSize(width: 0, height: -2)

    let attrs: [NSAttributedString.Key: Any] = [
        .font: font,
        .foregroundColor: color,
        .paragraphStyle: para,
        .kern: tracking,
        .shadow: shadow
    ]
    NSAttributedString(string: text, attributes: attrs).draw(in: rect)
}

func drawTextLeft(_ text: String, rect: CGRect, font: NSFont, color: NSColor, tracking: CGFloat = 0.0) {
    let para = NSMutableParagraphStyle()
    para.alignment = .left
    para.lineBreakMode = .byWordWrapping

    let shadow = NSShadow()
    shadow.shadowColor = NSColor(calibratedWhite: 0.0, alpha: 0.90)
    shadow.shadowBlurRadius = 5.0
    shadow.shadowOffset = NSSize(width: 0, height: -1.5)

    let attrs: [NSAttributedString.Key: Any] = [
        .font: font,
        .foregroundColor: color,
        .paragraphStyle: para,
        .kern: tracking,
        .shadow: shadow
    ]
    NSAttributedString(string: text, attributes: attrs).draw(in: rect)
}

func renderFrame(ctx: CGContext, frameIdx: Int) {
    let sec = Double(frameIdx) / Double(FPS)
    let fullRect = CGRect(x: 0, y: 0, width: W, height: H)
    ctx.setFillColor(CGColor(red: 0.02, green: 0.02, blue: 0.02, alpha: 1.0))
    ctx.fill(fullRect)

    var activeIdx = shots.count - 1
    for (i, s) in shots.enumerated() {
        if sec >= s.tStart && sec < s.tEnd {
            activeIdx = i
            break
        }
    }

    let cur = shots[activeIdx]
    let localFrame = Int(round((sec - cur.tStart) * Double(FPS)))

    // Crossfade mượt 14 khung hình (0.46s) giữa hai cảnh 3D đang chuyển động liên tục!
    let fadeSec = 0.46
    if activeIdx > 0 && (sec - cur.tStart) < fadeSec {
        let prev = shots[activeIdx - 1]
        let prevTailFrame = max(0, prev.frameCount - 14 + localFrame)
        let blend = CGFloat(smoothstep((sec - cur.tStart) / fadeSec))
        drawLiveClipFrame(ctx: ctx, shot: prev, localFrame: prevTailFrame, alpha: 1.0)
        drawLiveClipFrame(ctx: ctx, shot: cur, localFrame: localFrame, alpha: blend)
    } else {
        drawLiveClipFrame(ctx: ctx, shot: cur, localFrame: localFrame, alpha: 1.0)
    }

    let colorSpace = CGColorSpaceCreateDeviceRGB()

    if !cur.isFinale {
        // Phủ gradient tối nhẹ ở phần đáy để chữ nổi bật mà vẫn nhìn trọn cảnh 3D chuyển động phía trên
        let gradColors = [
            CGColor(red: 0.02, green: 0.02, blue: 0.02, alpha: 0.90),
            CGColor(red: 0.02, green: 0.02, blue: 0.02, alpha: 0.45),
            CGColor(red: 0.02, green: 0.02, blue: 0.02, alpha: 0.0)
        ] as CFArray
        let locs: [CGFloat] = [0.0, 0.52, 1.0]
        if let grad = CGGradient(colorsSpace: colorSpace, colors: gradColors, locations: locs) {
            ctx.drawLinearGradient(grad, start: CGPoint(x: 0, y: 0), end: CGPoint(x: 0, y: 225), options: [])
        }

        // Dải letterbox điện ảnh gọn 34px + chỉ viền đồng cổ
        let barH: CGFloat = 34.0
        ctx.setFillColor(CGColor(red: 0.02, green: 0.02, blue: 0.02, alpha: 0.94))
        ctx.fill(CGRect(x: 0, y: 0, width: CGFloat(W), height: barH))
        ctx.fill(CGRect(x: 0, y: CGFloat(H) - barH, width: CGFloat(W), height: barH))

        ctx.setFillColor(CGColor(red: 0.76, green: 0.60, blue: 0.32, alpha: 0.68))
        ctx.fill(CGRect(x: 0, y: barH, width: CGFloat(W), height: 1.5))
        ctx.fill(CGRect(x: 0, y: CGFloat(H) - barH - 1.5, width: CGFloat(W), height: 1.5))

        let textIn = smoothstep((sec - cur.tStart) / 0.40)
        let textOut = smoothstep((cur.tEnd - sec) / 0.38)
        let ta = CGFloat(min(textIn, textOut))

        if ta > 0.01 {
            ctx.setFillColor(CGColor(red: 0.90, green: 0.72, blue: 0.34, alpha: 0.96 * ta))
            ctx.fill(CGRect(x: 60, y: 52, width: 4.5, height: 92))

            let nsCtx = NSGraphicsContext(cgContext: ctx, flipped: false)
            NSGraphicsContext.saveGraphicsState()
            NSGraphicsContext.current = nsCtx

            let tagFont = NSFont.systemFont(ofSize: 13.0, weight: .bold)
            let headFont = NSFont.systemFont(ofSize: 24.5, weight: .heavy)
            let subFont = NSFont.systemFont(ofSize: 15.0, weight: .medium)
            let wmFont = NSFont.systemFont(ofSize: 11.5, weight: .semibold)

            drawTextLeft(
                "RETURN 72  •  GAMEPLAY & BỐI CẢNH 3D THỰC TẾ",
                rect: CGRect(x: 24, y: CGFloat(H) - 27, width: 440, height: 18),
                font: wmFont,
                color: NSColor(calibratedRed: 0.90, green: 0.80, blue: 0.56, alpha: 0.86),
                tracking: 1.2
            )
            drawTextLeft(
                cur.tag,
                rect: CGRect(x: 78, y: 124, width: CGFloat(W) - 130, height: 22),
                font: tagFont,
                color: NSColor(calibratedRed: 0.96, green: 0.80, blue: 0.40, alpha: ta),
                tracking: 1.3
            )
            drawTextLeft(
                cur.headline,
                rect: CGRect(x: 78, y: 85, width: CGFloat(W) - 130, height: 36),
                font: headFont,
                color: NSColor(calibratedRed: 0.98, green: 0.96, blue: 0.90, alpha: ta),
                tracking: 0.4
            )
            drawTextLeft(
                cur.subline,
                rect: CGRect(x: 78, y: 48, width: CGFloat(W) - 130, height: 32),
                font: subFont,
                color: NSColor(calibratedRed: 0.86, green: 0.85, blue: 0.80, alpha: 0.95 * ta),
                tracking: 0.2
            )

            NSGraphicsContext.restoreGraphicsState()
        }
    } else {
        // Cảnh T08 (39s -> 45s): 2.2s đầu cho thấy camera 3D xoay quanh Bi đông móp & Đèn bão Cửa Tây,
        // sau đó hòa mượt vào bảng hiệu đồng cổ RETURN 72 trên nền chuyển động 3D!
        let elapsedFinale = sec - cur.tStart
        let titleBlend = smoothstep((elapsedFinale - 1.8) / 1.4)

        if titleBlend > 0.01 {
            ctx.setFillColor(CGColor(red: 0.03, green: 0.025, blue: 0.02, alpha: CGFloat(0.76 * titleBlend)))
            ctx.fill(fullRect)

            for k in 0..<26 {
                let seed = Double(k) * 19.73
                let speed = 18.0 + Double(k % 5) * 7.0
                let px = fmod(seed * 53.1 + sec * (8.0 + Double(k % 3) * 4.0), Double(W))
                let py = fmod(seed * 37.9 + sec * speed, Double(H))
                let r = CGFloat(1.5 + Double(k % 3) * 1.1)
                let pulse = CGFloat((0.25 + 0.35 * sin(sec * 2.5 + seed)) * titleBlend)
                ctx.setFillColor(CGColor(red: 0.98, green: 0.62, blue: 0.24, alpha: pulse))
                ctx.fillEllipse(in: CGRect(x: CGFloat(px), y: CGFloat(py), width: r * 2, height: r * 2))
            }

            let fa = CGFloat(titleBlend)
            let insetRect = CGRect(x: 56, y: 48, width: CGFloat(W) - 112, height: CGFloat(H) - 96)
            ctx.setStrokeColor(CGColor(red: 0.78, green: 0.62, blue: 0.34, alpha: 0.78 * fa))
            ctx.setLineWidth(2.0)
            ctx.stroke(insetRect)

            ctx.setFillColor(CGColor(red: 0.88, green: 0.70, blue: 0.36, alpha: 0.85 * fa))
            ctx.fill(CGRect(x: CGFloat(W) * 0.5 - 190, y: 368, width: 380, height: 2.0))

            let nsCtx = NSGraphicsContext(cgContext: ctx, flipped: false)
            NSGraphicsContext.saveGraphicsState()
            NSGraphicsContext.current = nsCtx

            let titleFont = NSFont.systemFont(ofSize: 74.0, weight: .black)
            let subTitleFont = NSFont.systemFont(ofSize: 24.0, weight: .bold)
            let poemFont = NSFontManager.shared.convert(NSFont.systemFont(ofSize: 18.0, weight: .regular), toHaveTrait: .italicFontMask)
            let metaFont = NSFont.systemFont(ofSize: 14.0, weight: .semibold)

            drawTextCentered(
                "RETURN 72",
                rect: CGRect(x: 80, y: 382, width: CGFloat(W) - 160, height: 92),
                font: titleFont,
                color: NSColor(calibratedRed: 0.96, green: 0.84, blue: 0.52, alpha: fa),
                tracking: 6.0
            )
            drawTextCentered(
                "81 NGÀY ĐÊM BẢO VỆ THÀNH CỔ QUẢNG TRỊ (1972)",
                rect: CGRect(x: 80, y: 316, width: CGFloat(W) - 160, height: 38),
                font: subTitleFont,
                color: NSColor(calibratedRed: 0.96, green: 0.94, blue: 0.88, alpha: fa),
                tracking: 2.0
            )
            drawTextCentered(
                "“Đò xuôi Thạch Hãn xin chèo nhẹ — Đáy sông còn đó bạn tôi nằm...”",
                rect: CGRect(x: 100, y: 236, width: CGFloat(W) - 200, height: 36),
                font: poemFont,
                color: NSColor(calibratedRed: 0.88, green: 0.82, blue: 0.68, alpha: 0.95 * fa),
                tracking: 0.4
            )
            drawTextCentered(
                "GAME TƯƠNG TÁC LỊCH SỬ 3D  •  UNITY URP (C#)  •  WINDOWS / MACOS & MOBILE",
                rect: CGRect(x: 80, y: 118, width: CGFloat(W) - 160, height: 26),
                font: metaFont,
                color: NSColor(calibratedRed: 0.82, green: 0.74, blue: 0.54, alpha: 0.92 * fa),
                tracking: 1.6
            )

            NSGraphicsContext.restoreGraphicsState()
        }
    }

    // Fade-in mở màn 0.7s và fade-out kết 1.3s
    var blackFade: Double = 0.0
    if sec < 0.7 {
        blackFade = 1.0 - (sec / 0.7)
    } else if sec > TOTAL_SEC - 1.3 {
        blackFade = (sec - (TOTAL_SEC - 1.3)) / 1.3
    }
    if blackFade > 0.005 {
        ctx.setFillColor(CGColor(red: 0, green: 0, blue: 0, alpha: CGFloat(clamp01(blackFade))))
        ctx.fill(fullRect)
    }
}

func savePreviewPNG(_ cgImage: CGImage, name: String) {
    let url = rootURL.appendingPathComponent("Logs/\(name)")
    let rep = NSBitmapImageRep(cgImage: cgImage)
    if let data = rep.representation(using: .png, properties: [:]) {
        try? data.write(to: url)
    }
}

try? FileManager.default.createDirectory(at: finalOutputURL.deletingLastPathComponent(), withIntermediateDirectories: true)
try? FileManager.default.removeItem(at: tempSilentVideoURL)
try? FileManager.default.removeItem(at: finalOutputURL)

guard let writer = try? AVAssetWriter(outputURL: tempSilentVideoURL, fileType: .mp4) else {
    fatalError("Không tạo được AVAssetWriter")
}

let videoSettings: [String: Any] = [
    AVVideoCodecKey: AVVideoCodecType.h264,
    AVVideoWidthKey: W,
    AVVideoHeightKey: H,
    AVVideoCompressionPropertiesKey: [
        AVVideoAverageBitRateKey: 8_500_000,
        AVVideoProfileLevelKey: AVVideoProfileLevelH264HighAutoLevel,
        AVVideoMaxKeyFrameIntervalKey: 30
    ]
]

let writerInput = AVAssetWriterInput(mediaType: .video, outputSettings: videoSettings)
writerInput.expectsMediaDataInRealTime = false

let adaptorAttrs: [String: Any] = [
    kCVPixelBufferPixelFormatTypeKey as String: Int(kCVPixelFormatType_32ARGB),
    kCVPixelBufferWidthKey as String: W,
    kCVPixelBufferHeightKey as String: H
]
let adaptor = AVAssetWriterInputPixelBufferAdaptor(assetWriterInput: writerInput, sourcePixelBufferAttributes: adaptorAttrs)

writer.add(writerInput)
writer.startWriting()
writer.startSession(atSourceTime: .zero)

let rgbColorSpace = CGColorSpaceCreateDeviceRGB()
print("Đang ghép 1350 khung hình 3D chuyển động thực tế vào MP4 1280x720 @ 30fps...")

for frameIdx in 0..<TOTAL_FRAMES {
    autoreleasepool {
        while !writerInput.isReadyForMoreMediaData {
            Thread.sleep(forTimeInterval: 0.002)
        }
        guard let pool = adaptor.pixelBufferPool else { fatalError("Không có pixelBufferPool") }
        var pbOut: CVPixelBuffer?
        CVPixelBufferPoolCreatePixelBuffer(nil, pool, &pbOut)
        guard let pixelBuffer = pbOut else { fatalError("Không cấp phát được CVPixelBuffer") }

        CVPixelBufferLockBaseAddress(pixelBuffer, [])
        if let baseAddr = CVPixelBufferGetBaseAddress(pixelBuffer) {
            let bytesPerRow = CVPixelBufferGetBytesPerRow(pixelBuffer)
            if let cgCtx = CGContext(
                data: baseAddr,
                width: W,
                height: H,
                bitsPerComponent: 8,
                bytesPerRow: bytesPerRow,
                space: rgbColorSpace,
                bitmapInfo: CGImageAlphaInfo.noneSkipFirst.rawValue
            ) {
                renderFrame(ctx: cgCtx, frameIdx: frameIdx)

                // Lưu ảnh kiểm định cho cảnh xe tăng T04 (frame 560) và máy bay ném bom T05 (frame 725, 765)
                if frameIdx == 380 || frameIdx == 560 || frameIdx == 725 || frameIdx == 765 {
                    if let snap = cgCtx.makeImage() {
                        savePreviewPNG(snap, name: "live_preview_\(frameIdx).png")
                    }
                }
            }
        }
        CVPixelBufferUnlockBaseAddress(pixelBuffer, [])

        let pts = CMTime(value: CMTimeValue(frameIdx), timescale: FPS)
        adaptor.append(pixelBuffer, withPresentationTime: pts)
    }
}

writerInput.markAsFinished()
let writeSema = DispatchSemaphore(value: 0)
writer.finishWriting { writeSema.signal() }
writeSema.wait()

let videoAsset = AVURLAsset(url: tempSilentVideoURL)
let audioAsset = AVURLAsset(url: audioWavURL)
let comp = AVMutableComposition()

let dur = CMTime(seconds: TOTAL_SEC, preferredTimescale: 600)
if let vTrackSrc = videoAsset.tracks(withMediaType: .video).first,
   let vTrackDst = comp.addMutableTrack(withMediaType: .video, preferredTrackID: kCMPersistentTrackID_Invalid) {
    try? vTrackDst.insertTimeRange(CMTimeRange(start: .zero, duration: min(dur, videoAsset.duration)), of: vTrackSrc, at: .zero)
}
if let aTrackSrc = audioAsset.tracks(withMediaType: .audio).first,
   let aTrackDst = comp.addMutableTrack(withMediaType: .audio, preferredTrackID: kCMPersistentTrackID_Invalid) {
    try? aTrackDst.insertTimeRange(CMTimeRange(start: .zero, duration: min(dur, audioAsset.duration)), of: aTrackSrc, at: .zero)
}

guard let exporter = AVAssetExportSession(asset: comp, presetName: AVAssetExportPresetHighestQuality) else {
    fatalError("Không tạo được AVAssetExportSession")
}
exporter.outputURL = finalOutputURL
exporter.outputFileType = .mp4
exporter.shouldOptimizeForNetworkUse = true

let expSema = DispatchSemaphore(value: 0)
exporter.exportAsynchronously { expSema.signal() }
expSema.wait()

try? FileManager.default.removeItem(at: tempSilentVideoURL)

if exporter.status == .completed {
    let attrs = try? FileManager.default.attributesOfItem(atPath: finalOutputURL.path)
    let sizeMB = Double((attrs?[.size] as? UInt64) ?? 0) / (1024.0 * 1024.0)
    print(String(format: "HOÀN TẤT TRAILER 3D CHUYỂN ĐỘNG: %@ (%.2f MB)", finalOutputURL.path, sizeMB))
} else {
    fatalError("Lỗi ghép MP4: \(String(describing: exporter.error))")
}
