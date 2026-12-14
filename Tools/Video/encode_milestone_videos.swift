import Foundation
import AVFoundation
import CoreGraphics
import ImageIO

let args = CommandLine.arguments
guard args.count >= 2 else {
    print("Usage: swift Tools/Video/encode_milestone_videos.swift V00-1 V00-2 ...")
    exit(1)
}

let cwd = FileManager.default.currentDirectoryPath
let W = 1280
let H = 720
let FPS: Int32 = 30

func encodeOne(code: String) {
    let framesDir = URL(fileURLWithPath: "\(cwd)/Logs/video_frames/\(code)")
    let wavURL = URL(fileURLWithPath: "\(cwd)/Logs/capture_audio/\(code).wav")
    let outURL = URL(fileURLWithPath: "\(cwd)/Assets/StreamingAssets/RETURN72Video/\(code).mp4")
    let tmpSilentURL = URL(fileURLWithPath: "\(cwd)/Logs/tmp_\(code)_silent.mp4")

    guard FileManager.default.fileExists(atPath: framesDir.path) else {
        print("SKIP \(code): missing frames dir")
        return
    }
    let files = (try? FileManager.default.contentsOfDirectory(atPath: framesDir.path))?
        .filter { $0.hasPrefix("f") && $0.hasSuffix(".jpg") }
        .sorted() ?? []
    guard !files.isEmpty else {
        print("SKIP \(code): no jpg frames")
        return
    }

    try? FileManager.default.removeItem(at: tmpSilentURL)
    guard let writer = try? AVAssetWriter(outputURL: tmpSilentURL, fileType: .mp4) else {
        fatalError("Cannot create AVAssetWriter for \(code)")
    }
    let videoSettings: [String: Any] = [
        AVVideoCodecKey: AVVideoCodecType.h264,
        AVVideoWidthKey: W,
        AVVideoHeightKey: H,
        AVVideoCompressionPropertiesKey: [
            AVVideoAverageBitRateKey: 2_400_000,
            AVVideoProfileLevelKey: AVVideoProfileLevelH264HighAutoLevel,
            AVVideoMaxKeyFrameIntervalKey: 30
        ]
    ]
    let input = AVAssetWriterInput(mediaType: .video, outputSettings: videoSettings)
    input.expectsMediaDataInRealTime = false
    let pbAttrs: [String: Any] = [
        kCVPixelBufferPixelFormatTypeKey as String: kCVPixelFormatType_32BGRA,
        kCVPixelBufferWidthKey as String: W,
        kCVPixelBufferHeightKey as String: H
    ]
    let adaptor = AVAssetWriterInputPixelBufferAdaptor(assetWriterInput: input, sourcePixelBufferAttributes: pbAttrs)
    writer.add(input)
    writer.startWriting()
    writer.startSession(atSourceTime: .zero)

    let cs = CGColorSpaceCreateDeviceRGB()
    for (idx, fname) in files.enumerated() {
        autoreleasepool {
            let fURL = framesDir.appendingPathComponent(fname)
            guard let src = CGImageSourceCreateWithURL(fURL as CFURL, nil),
                  let cgImg = CGImageSourceCreateImageAtIndex(src, 0, nil) else { return }

            while !input.isReadyForMoreMediaData { Thread.sleep(forTimeInterval: 0.002) }
            var pbOpt: CVPixelBuffer?
            CVPixelBufferPoolCreatePixelBuffer(nil, adaptor.pixelBufferPool!, &pbOpt)
            guard let pb = pbOpt else { return }
            CVPixelBufferLockBaseAddress(pb, [])
            if let base = CVPixelBufferGetBaseAddress(pb),
               let ctx = CGContext(data: base, width: W, height: H, bitsPerComponent: 8,
                                   bytesPerRow: CVPixelBufferGetBytesPerRow(pb), space: cs,
                                   bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue) {
                ctx.draw(cgImg, in: CGRect(x: 0, y: 0, width: W, height: H))
            }
            CVPixelBufferUnlockBaseAddress(pb, [])
            let pts = CMTime(value: CMTimeValue(idx), timescale: FPS)
            adaptor.append(pb, withPresentationTime: pts)
        }
    }

    input.markAsFinished()
    let finishSema = DispatchSemaphore(value: 0)
    writer.finishWriting { finishSema.signal() }
    finishSema.wait()

    let comp = AVMutableComposition()
    let vAsset = AVURLAsset(url: tmpSilentURL)
    let totalDur = CMTime(value: CMTimeValue(files.count), timescale: FPS)
    if let vSrc = vAsset.tracks(withMediaType: .video).first,
       let vDst = comp.addMutableTrack(withMediaType: .video, preferredTrackID: kCMPersistentTrackID_Invalid) {
        try? vDst.insertTimeRange(CMTimeRange(start: .zero, duration: min(totalDur, vAsset.duration)), of: vSrc, at: .zero)
    }
    if FileManager.default.fileExists(atPath: wavURL.path) {
        let aAsset = AVURLAsset(url: wavURL)
        if let aSrc = aAsset.tracks(withMediaType: .audio).first,
           let aDst = comp.addMutableTrack(withMediaType: .audio, preferredTrackID: kCMPersistentTrackID_Invalid) {
            try? aDst.insertTimeRange(CMTimeRange(start: .zero, duration: min(totalDur, aAsset.duration)), of: aSrc, at: .zero)
        }
    }

    try? FileManager.default.removeItem(at: outURL)
    guard let exporter = AVAssetExportSession(asset: comp, presetName: AVAssetExportPreset1280x720) else {
        fatalError("Cannot create exporter for \(code)")
    }
    exporter.outputURL = outURL
    exporter.outputFileType = .mp4
    exporter.shouldOptimizeForNetworkUse = true
    let expSema = DispatchSemaphore(value: 0)
    exporter.exportAsynchronously { expSema.signal() }
    expSema.wait()
    try? FileManager.default.removeItem(at: tmpSilentURL)

    if exporter.status == .completed {
        let sz = (try? FileManager.default.attributesOfItem(atPath: outURL.path)[.size] as? UInt64) ?? 0
        print(String(format: "OK %@ -> %@ (%.2f MB, %d frames)", code, outURL.path, Double(sz) / 1_048_576.0, files.count))
    } else {
        fatalError("Export failed for \(code): \(String(describing: exporter.error))")
    }
}

for code in args.dropFirst() {
    encodeOne(code: code)
}
