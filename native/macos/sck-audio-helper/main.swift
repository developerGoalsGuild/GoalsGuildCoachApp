//
// ScreenCaptureKit audio helper — writes mono float32 PCM frames to stdout.
// Frame format: [4-byte little-endian sample count][float32 samples...]
// Requires macOS 13.0+ and Screen Recording permission.

import Foundation
import ScreenCaptureKit
import CoreMedia
import AVFoundation

final class AudioStreamOutput: NSObject, SCStreamOutput {
    private let targetRate: Double
    private let stdout = FileHandle.standardOutput

    init(targetRate: Double) {
        self.targetRate = targetRate
    }

    func stream(_ stream: SCStream, didOutputSampleBuffer sampleBuffer: CMSampleBuffer, of type: SCStreamOutputType) {
        guard type == .audio else { return }
        guard let block = CMSampleBufferGetDataBuffer(sampleBuffer) else { return }

        var length = 0
        var dataPointer: UnsafeMutablePointer<Int8>?
        guard CMBlockBufferGetDataPointer(block, atOffset: 0, lengthAtOffsetOut: nil, totalLengthOut: &length, dataPointerOut: &dataPointer) == noErr,
              let dataPointer else { return }

        let formatDesc = CMSampleBufferGetFormatDescription(sampleBuffer)
        guard let formatDesc,
              let asbdPtr = CMAudioFormatDescriptionGetStreamBasicDescription(formatDesc) else { return }
        let asbd = asbdPtr.pointee
        let srcRate = asbd.mSampleRate
        let channels = Int(asbd.mChannelsPerFrame)
        let bytesPerSample = Int(asbd.mBitsPerChannel / 8)
        let frameCount = length / (bytesPerSample * max(channels, 1))
        guard frameCount > 0 else { return }

        var mono = [Float](repeating: 0, count: frameCount)
        if asbd.mFormatFlags & kAudioFormatFlagIsFloat != 0 && bytesPerSample == 4 {
            let sampleCount = frameCount * channels
            let floats = dataPointer.withMemoryRebound(to: Float.self, capacity: sampleCount) { ptr in
                Array(UnsafeBufferPointer(start: ptr, count: sampleCount))
            }
            for i in 0..<frameCount {
                var sum: Float = 0
                for c in 0..<channels { sum += floats[i * channels + c] }
                mono[i] = sum / Float(channels)
            }
        } else {
            return
        }

        if srcRate != targetRate {
            mono = resample(mono, from: srcRate, to: targetRate)
        }

        writeFrame(mono)
    }

    private func resample(_ input: [Float], from src: Double, to dst: Double) -> [Float] {
        guard src > 0, dst > 0, src != dst else { return input }
        let ratio = dst / src
        let outCount = max(1, Int(Double(input.count) * ratio))
        var output = [Float](repeating: 0, count: outCount)
        for i in 0..<outCount {
            let srcIndex = Double(i) / ratio
            let idx = Int(srcIndex)
            let frac = Float(srcIndex - Double(idx))
            let a = input[min(idx, input.count - 1)]
            let b = input[min(idx + 1, input.count - 1)]
            output[i] = a + (b - a) * frac
        }
        return output
    }

    private func writeFrame(_ samples: [Float]) {
        var count = UInt32(samples.count).littleEndian
        let countData = Data(bytes: &count, count: 4)
        stdout.write(countData)
        samples.withUnsafeBufferPointer { buf in
            guard let base = buf.baseAddress else { return }
            let data = Data(bytes: base, count: buf.count * MemoryLayout<Float>.size)
            stdout.write(data)
        }
    }
}

@available(macOS 13.0, *)
func runCapture() async throws {
    let targetRate = Double(CommandLine.arguments.dropFirst().first.flatMap(Int.init) ?? 16000)
    let content = try await SCShareableContent.excludingDesktopWindows(false, onScreenWindowsOnly: true)
    guard let display = content.displays.first else {
        fputs("No display for SCK\n", stderr)
        exit(2)
    }

    let filter = SCContentFilter(display: display, excludingWindows: [])
    let config = SCStreamConfiguration()
    config.capturesAudio = true
    config.sampleRate = Int(targetRate)
    config.channelCount = 1

    let output = AudioStreamOutput(targetRate: targetRate)
    let stream = SCStream(filter: filter, configuration: config, delegate: nil)
    try stream.addStreamOutput(output, type: .audio, sampleHandlerQueue: DispatchQueue(label: "sck.audio"))
    try await stream.startCapture()

    fputs("SCK audio capture started\n", stderr)
    dispatchMain()
}

if #available(macOS 13.0, *) {
    Task {
        do {
            try await runCapture()
        } catch {
            fputs("SCK error: \(error)\n", stderr)
            exit(1)
        }
    }
    RunLoop.main.run()
} else {
    fputs("macOS 13+ required\n", stderr)
    exit(3)
}
