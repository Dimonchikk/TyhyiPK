// Тихий ПК для Mac — «Тихі звуки»: дощ, море, вітер, вогнище, ніч і рівний шум, що ховають гул вентиляторів.
// Записів немає: кожен звук рахується на льоту з випадкових чисел, тому ніколи не повторюється.
// Той самий розрахунок — у версії для Windows (src/Calm.cs).
import AVFoundation
import AppKit

final class CalmSynth {
    static let rate = 48000.0, count = 6
    static let names = ["Рівний шум", "Дощ", "Море", "Вітер", "Вогнище", "Ніч"]
    static let sea = NSImage(systemSymbolName: "water.waves", accessibilityDescription: nil) == nil ? "drop.fill" : "water.waves"      // у macOS 11 хвиль ще немає
    static let icons = ["waveform", "cloud.rain.fill", sea, "wind", "flame.fill", "moon.stars.fill"]
    struct Drop { var ph = 0.0, step = 0.0, amp = 0.0, decay = 0.0 }
    struct Side {
        var brown = 0.0, p0 = 0.0, p1 = 0.0, p2 = 0.0, rainLp = 0.0, seaLp = 0.0, seaB = 0.0, windLo = 0.0, windBand = 0.0
        var fireB = 0.0, fireHp = 0.0, spark = 0.0, sparkDecay = 0.0, sparkLp = 0.0, nightB = 0.0
        var drops = [Drop](repeating: Drop(), count: 14)
    }
    // Ці три значення міняє вікно, а читає звуковий потік; кожне — одне число, тож блокування не потрібне.
    let target = UnsafeMutablePointer<Double>.allocate(capacity: 6)
    var master = 0.6, fade = false
    private let gain = [0.85, 0.42, 0.45, 1.9, 1.0, 0.95]        // щоб усі звуки були на слух однаково гучні
    private var level = [Double](repeating: 0, count: 6), vol = 0.0, time = 0.0, seed: UInt32
    private var side = [Side(), Side()]
    init(seed: UInt32) { self.seed = seed == 0 ? 1 : seed; target.initialize(repeating: 0, count: 6) }
    deinit { target.deallocate() }

    @inline(__always) private func rnd() -> Double { seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; return Double(seed) / 4294967296.0 }
    var silent: Bool { vol < 1e-4 || !level.contains { $0 >= 1e-4 } }

    func render(_ l: UnsafeMutablePointer<Float>, _ r: UnsafeMutablePointer<Float>, _ frames: Int) {
        let dt = 1.0 / CalmSynth.rate
        for i in 0..<frames {
            time += dt
            for k in 0..<6 { level[k] += ((fade ? 0 : target[k]) - level[k]) * 0.00006 }
            vol += (master * master - vol) * 0.0002
            l[i] = Float(tanh(one(0, dt) * vol * 1.6))
            r[i] = Float(tanh(one(1, dt) * vol * 1.6))
        }
    }
    private func one(_ c: Int, _ dt: Double) -> Double {
        let w = rnd() * 2 - 1, cc = Double(c)
        var v = 0.0
        if level[0] > 1e-4 {
            side[c].brown = (side[c].brown + 0.02 * w) / 1.004
            v += gain[0] * level[0] * side[c].brown * 1.05
        }
        if level[1] > 1e-4 { v += gain[1] * level[1] * rain(c, w, dt) }
        if level[2] > 1e-4 {
            let a = CalmSynth.wave(time / 9.7 + cc * 0.06), b = CalmSynth.wave(time / 14.3 + 0.4 - cc * 0.05), e = max(a, b * 0.8)
            side[c].seaLp += (w - side[c].seaLp) * (0.03 + 0.30 * e)
            side[c].seaB = (side[c].seaB + 0.02 * w) / 1.006
            let x = side[c].seaLp * (0.035 + 0.42 * e) + side[c].seaB * 0.35
            v += gain[2] * level[2] * x
        }
        if level[3] > 1e-4 {
            let g = 0.5 + 0.28 * sin(time * 0.37 + cc * 0.5) + 0.22 * sin(time * 0.83 + 1.7)
            let f = 2 * sin(Double.pi * (240 + 420 * g) * dt)
            side[c].windLo += f * side[c].windBand
            side[c].windBand += f * (w * 0.30 - side[c].windLo - 0.22 * side[c].windBand)
            v += gain[3] * level[3] * side[c].windBand * (0.12 + 0.55 * g * g) * 0.62
        }
        if level[4] > 1e-4 { v += gain[4] * level[4] * fire(c, w, dt) }
        if level[5] > 1e-4 {
            side[c].nightB = (side[c].nightB + 0.02 * w) / 1.01
            let one = cricket(4150, 0.92, 0, c == 0 ? 0.11 : 0.05), two = cricket(4620, 1.31, 0.4, c == 0 ? 0.035 : 0.085)
            v += gain[5] * level[5] * (side[c].nightB * 0.22 + one + two)
        }
        return v
    }
    private func rain(_ c: Int, _ w: Double, _ dt: Double) -> Double {
        side[c].p0 = 0.99765 * side[c].p0 + w * 0.0990460
        side[c].p1 = 0.96300 * side[c].p1 + w * 0.2965164
        side[c].p2 = 0.57000 * side[c].p2 + w * 1.0526913
        let pink = side[c].p0 + side[c].p1 + side[c].p2 + w * 0.1848
        side[c].rainLp += (pink - side[c].rainLp) * 0.045
        var x = (pink - side[c].rainLp) * 0.075
        if rnd() < 26 * dt, let k = side[c].drops.firstIndex(where: { $0.amp < 1e-4 }) {
            let q = rnd(), f = 1400 + 3600 * rnd()
            side[c].drops[k] = Drop(ph: 0, step: 2 * Double.pi * f * dt, amp: 0.03 + 0.16 * q * q * q, decay: exp(-dt / (0.003 + 0.007 * rnd())))
        }
        for k in 0..<14 where side[c].drops[k].amp >= 1e-4 {
            x += side[c].drops[k].amp * sin(side[c].drops[k].ph)
            side[c].drops[k].ph += side[c].drops[k].step
            side[c].drops[k].amp *= side[c].drops[k].decay
        }
        return x
    }
    private func fire(_ c: Int, _ w: Double, _ dt: Double) -> Double {
        side[c].fireB = (side[c].fireB + 0.02 * w) / 1.01
        side[c].fireHp += (w - side[c].fireHp) * 0.25
        if rnd() < 7 * dt { let q = rnd(); side[c].spark = 0.12 + 0.75 * q * q * q; side[c].sparkDecay = exp(-dt / (0.0012 + 0.006 * rnd())) }
        side[c].sparkLp += (w * side[c].spark - side[c].sparkLp) * 0.45
        side[c].spark *= side[c].sparkDecay
        let low = side[c].fireB * (0.85 + 0.15 * sin(time * 2.1 + Double(c))) * 0.9
        return low + (w - side[c].fireHp) * 0.006 + side[c].sparkLp * 0.8
    }
    /// Хвиля: повільно накочується, швидше відходить.
    private static func wave(_ x: Double) -> Double {
        let t = x - x.rounded(.down), u = t < 0.62 ? t / 0.62 : (1 - t) / 0.38, s = u * u * (3 - 2 * u)
        return s * s
    }
    /// Цвіркун: чотири коротких «цвірк» поспіль, далі пауза.
    private func cricket(_ f: Double, _ period: Double, _ shift: Double, _ amp: Double) -> Double {
        let t = (time + shift).truncatingRemainder(dividingBy: period), n = (t / 0.045).rounded(.down)
        if n > 3 { return 0 }
        let u = (t - n * 0.045) / 0.030
        return u >= 1 ? 0 : amp * sin(Double.pi * u) * sin(2 * Double.pi * f * time)
    }

    static func test() {
        let n = 48000
        var l = [Float](repeating: 0, count: n), r = l
        for k in 0..<count {
            let s = CalmSynth(seed: 12345); s.master = 1; s.target[k] = 1
            var sum = 0.0, peak = 0.0, spent = Date()
            for sec in 0..<22 {
                s.render(&l, &r, n)
                if sec == 0 { spent = Date() }
                if sec < 2 { continue }
                for x in l { precondition(x.isFinite, names[k]); sum += Double(x * x); peak = max(peak, Double(abs(x))) }
            }
            let rms = (sum / Double(20 * n)).squareRoot(), cost = Date().timeIntervalSince(spent) / 21
            precondition(rms > 0.02 && rms < 0.2 && peak < 0.99, "\(names[k]) rms \(rms) peak \(peak)")
            precondition(cost < 0.12, "\(names[k]) заважкий: \(cost)")
            s.fade = true
            for _ in 0..<4 { s.render(&l, &r, n) }
            precondition(s.silent, "\(names[k]) не стихає")
            print("calm \(k) rms \(rms) peak \(peak) cost \(cost)")
        }
    }
}

final class CalmPlayer {
    let synth = CalmSynth(seed: UInt32(truncatingIfNeeded: Int(Date().timeIntervalSince1970 * 1000)))
    private var engine: AVAudioEngine?, node: AVAudioSourceNode?, obs: NSObjectProtocol?
    var playing: Bool { engine != nil && !synth.fade }
    @discardableResult func play() -> Bool {
        synth.fade = false
        if engine != nil { return true }
        let e = AVAudioEngine(), s = synth
        guard e.outputNode.outputFormat(forBus: 0).sampleRate > 0, let f = AVAudioFormat(standardFormatWithSampleRate: CalmSynth.rate, channels: 2) else { return false }
        let n = AVAudioSourceNode(format: f) { _, _, frames, list -> OSStatus in
            let b = UnsafeMutableAudioBufferListPointer(list)
            guard b.count >= 2, let l = b[0].mData?.assumingMemoryBound(to: Float.self), let r = b[1].mData?.assumingMemoryBound(to: Float.self) else { return noErr }
            s.render(l, r, Int(frames))
            return noErr
        }
        e.attach(n); e.connect(n, to: e.mainMixerNode, format: f)
        do { try e.start() } catch { return false }
        engine = e; node = n
        // Під'єднали чи вийняли навушники: рушій зупиняється, тож запускаємо його наново.
        obs = NotificationCenter.default.addObserver(forName: .AVAudioEngineConfigurationChange, object: e, queue: .main) { [weak self] _ in
            guard let me = self, me.engine != nil, !me.synth.fade else { return }
            me.kill(); me.play()
        }
        return true
    }
    /// Плавно стихає, потім вимикається.
    func stop() {
        guard engine != nil else { return }
        synth.fade = true
        DispatchQueue.main.asyncAfter(deadline: .now() + 2.5) { if self.synth.fade { self.kill() } }
    }
    private func kill() { if let o = obs { NotificationCenter.default.removeObserver(o) }; obs = nil; engine?.stop(); engine = nil; node = nil }
}
