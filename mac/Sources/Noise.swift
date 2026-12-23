// Тихий ПК для Mac — «Шумомір»: слухає мікрофоном, наскільки гучно працює комп'ютер.
// Звук живе лише в пам'яті частку секунди: з нього рахується гучність і спектр, нічого не записується й не надсилається.
// Розрахунок (Ear) такий самий, як у версії для Windows (src/Noise.cs), щоб числа обох програм означали одне й те саме.
import AppKit
import AVFoundation
import SwiftUI

/// Гучність (дБ за кривою A, як чує людина), спектр і окремий тон.
final class Ear {
    static let n = 4096, bandCount = 28, fLo = 60.0, fHi = 12000.0
    struct Frame { var db: Double, bands: [Double] }        // дБ відносно найгучнішого, що може передати мікрофон
    private let rate: Double
    private var buf: [Double] = [], win = [Double](repeating: 0, count: Ear.n), wsum = 0.0
    private var weight: [Double] = [], band: [Int] = []
    private(set) var avg: [Double] = []                     // згладжений спектр потужності
    init(rate: Double) {
        self.rate = rate
        let n = Ear.n
        for i in 0..<n { win[i] = 0.5 - 0.5 * cos(2 * .pi * Double(i) / Double(n)); wsum += win[i] * win[i] }
        for k in 0...(n / 2) {
            let f = Double(k) * rate / Double(n)
            weight.append(f < 40 ? 0 : pow(10, Ear.aWeight(f) / 10))
            band.append(f < Ear.fLo || f >= Ear.fHi ? -1 : min(Ear.bandCount - 1, Int(log(f / Ear.fLo) / log(Ear.fHi / Ear.fLo) * Double(Ear.bandCount))))
        }
    }
    static func aWeight(_ f: Double) -> Double {
        let f2 = f * f
        let r = 12194.0 * 12194.0 * f2 * f2 / ((f2 + 20.6 * 20.6) * ((f2 + 107.7 * 107.7) * (f2 + 737.9 * 737.9)).squareRoot() * (f2 + 12194.0 * 12194.0))
        return 20 * log10(r) + 2.0
    }
    func feed(_ x: [Float]) -> [Frame] {
        var out: [Frame] = []
        for v in x { buf.append(Double(v)) }
        while buf.count >= Ear.n { out.append(frame(Array(buf[0..<Ear.n]))); buf.removeFirst(Ear.n) }
        return out
    }
    private func frame(_ s: [Double]) -> Frame {
        let n = Ear.n, mean = s.reduce(0, +) / Double(n)
        var re = [Double](repeating: 0, count: n), im = re
        for i in 0..<n { re[i] = (s[i] - mean) * win[i] }
        Ear.fft(&re, &im)
        var total = 0.0, b = [Double](repeating: 0, count: Ear.bandCount), p = [Double](repeating: 0, count: n / 2 + 1)
        for k in 1..<(n / 2) {
            p[k] = 2 * (re[k] * re[k] + im[k] * im[k]) / (Double(n) * wsum)
            let a = p[k] * weight[k]
            total += a
            if band[k] >= 0 { b[band[k]] += a }
        }
        if avg.isEmpty { avg = p } else { for k in 0..<p.count { avg[k] += (p[k] - avg[k]) * 0.05 } }
        return Frame(db: Ear.dB(total), bands: b.map(Ear.dB))
    }
    static func dB(_ p: Double) -> Double { p > 1e-14 ? 10 * log10(p) : -140 }

    /// Окремий тон (писк або гул), якщо він помітно вирізняється з рівного шуму. Повертає частоту.
    func tone() -> Double? {
        guard !avg.isEmpty else { return nil }
        let df = rate / Double(Ear.n), total = zip(avg, weight).reduce(0) { $0 + $1.0 * $1.1 }
        var best = 0, bestP = 0.0
        for k in max(4, Int(90 / df))..<min(avg.count - 40, Int(9000 / df)) where avg[k] > avg[k - 1] && avg[k] >= avg[k + 1] {
            let w = max(10, k / 12)
            var near: [Double] = []
            for j in max(2, k - w)...min(avg.count - 2, k + w) where abs(j - k) > 3 { near.append(avg[j]) }
            near.sort()
            let base = near[near.count / 2], a = (avg[k - 1] + avg[k] + avg[k + 1]) * weight[k]
            if avg[k] > base * 20, a > total * 0.05, a > bestP { best = k; bestP = a }
        }
        guard best > 0 else { return nil }
        let m = avg[best - 1] + avg[best] + avg[best + 1]
        return df * (Double(best - 1) * avg[best - 1] + Double(best) * avg[best] + Double(best + 1) * avg[best + 1]) / m
    }

    static func fft(_ re: inout [Double], _ im: inout [Double]) {
        let n = re.count
        var j = 0
        for i in 1..<n {
            var bit = n >> 1
            while j & bit != 0 { j ^= bit; bit >>= 1 }
            j ^= bit
            if i < j { re.swapAt(i, j); im.swapAt(i, j) }
        }
        var len = 2
        while len <= n {
            let a = -2 * Double.pi / Double(len), h = len / 2
            for k in 0..<h {
                let wr = cos(a * Double(k)), wi = sin(a * Double(k))
                var i = k
                while i < n {
                    let xr = re[i + h] * wr - im[i + h] * wi, xi = re[i + h] * wi + im[i + h] * wr
                    re[i + h] = re[i] - xr; im[i + h] = im[i] - xi
                    re[i] += xr; im[i] += xi
                    i += len
                }
            }
            len <<= 1
        }
    }

    /// Рівний шум під випадковими звуками: нижня чверть замірів. Кашель чи двері його не псують.
    static func steady(_ v: [Double]) -> (db: Double, clean: Bool)? {
        guard v.count >= 20 else { return nil }
        let s = v.sorted()
        return (s[s.count / 4], s[s.count * 3 / 4] - s[s.count / 10] <= 6)
    }
    static func word(_ d: Double) -> String { d < 30 ? "майже тиша" : d < 37 ? "дуже тихо" : d < 44 ? "тихо" : d < 52 ? "помітно" : d < 60 ? "гучно" : "дуже гучно" }
    static func like(_ d: Double) -> String { d < 30 ? "як уночі в спальні" : d < 37 ? "як у бібліотеці" : d < 44 ? "як у тихій кімнаті" : d < 52 ? "як холодильник поруч" : d < 60 ? "як спокійна розмова" : "як пилосос у сусідній кімнаті" }
    static func toneWord(_ f: Double) -> String { f < 300 ? "низький гул" : f < 2000 ? "гудіння" : "тонкий писк" }

    static func test() {
        func sine(_ f: Double, _ a: Double, _ n: Int = 48000) -> [Float] { (0..<n).map { Float(a * sin(2 * .pi * f * Double($0) / 48000)) } }
        var seed: UInt64 = 7
        func rnd() -> Double { seed = seed &* 6364136223846793005 &+ 1442695040888963407; return Double(seed >> 33) / Double(1 << 30) - 1 }
        let a = Ear(rate: 48000), fa = a.feed(sine(1000, 0.1))
        precondition(abs(fa.last!.db + 23) < 0.2 && abs((a.tone() ?? 0) - 1000) < 12, "1 кГц")
        let b = Ear(rate: 48000), fb = b.feed(sine(100, 0.1))
        precondition(abs(fb.last!.db + 42.1) < 0.6, "крива A")
        let c = Ear(rate: 48000); _ = c.feed((0..<192000).map { _ in Float(0.01 * rnd()) })
        precondition(c.tone() == nil, "рівний шум без тону")
        let t = sine(2500, 0.004, 192000), d = Ear(rate: 48000); _ = d.feed((0..<192000).map { Float(0.01 * rnd()) + t[$0] })
        precondition(abs((d.tone() ?? 0) - 2500) < 15, "писк у шумі")
        let st = steady((0..<100).map { $0 % 10 == 0 ? 60 : 35 })!
        precondition(abs(st.db - 35) < 0.01 && st.clean, "випадкові звуки")
        print("noise ok \(fa.last!.db) \(fb.last!.db) \(d.tone() ?? 0)")
    }
}

/// Мікрофон. Працює лише між start і stop.
final class Mic: NSObject, AVCaptureAudioDataOutputSampleBufferDelegate {
    enum Fail: Error { case denied, none, other }
    private let s = AVCaptureSession(), q = DispatchQueue(label: "noise.mic", qos: .userInteractive)
    private(set) var name = ""
    var onSamples: (([Float]) -> Void)?
    static func allow(_ done: @escaping (Bool) -> Void) {
        switch AVCaptureDevice.authorizationStatus(for: .audio) {
        case .authorized: done(true)
        case .notDetermined: AVCaptureDevice.requestAccess(for: .audio) { ok in ui { done(ok) } }
        default: done(false)
        }
    }
    func start() throws {
        guard let d = AVCaptureDevice.default(for: .audio) else { throw Fail.none }
        name = d.localizedName
        guard let i = try? AVCaptureDeviceInput(device: d), s.canAddInput(i) else { throw Fail.other }
        let o = AVCaptureAudioDataOutput()
        o.audioSettings = [AVFormatIDKey: kAudioFormatLinearPCM, AVSampleRateKey: 48000.0, AVNumberOfChannelsKey: 1,
                           AVLinearPCMBitDepthKey: 32, AVLinearPCMIsFloatKey: true, AVLinearPCMIsBigEndianKey: false, AVLinearPCMIsNonInterleaved: false]
        guard s.canAddOutput(o) else { throw Fail.other }
        s.addInput(i); s.addOutput(o)
        o.setSampleBufferDelegate(self, queue: q)
        q.async { self.s.startRunning() }
    }
    /// Послухати шість секунд і надрукувати рівень (перевірка на сервері збирання).
    static func test() {
        print("mic access \(AVCaptureDevice.authorizationStatus(for: .audio).rawValue)")
        let m = Mic(), e = Ear(rate: 48000), lock = NSLock()
        var v: [Double] = []
        m.onSamples = { x in lock.lock(); v += e.feed(x).map { $0.db }; lock.unlock() }
        do { try m.start() } catch { print("mic error \(error)"); return }
        Thread.sleep(forTimeInterval: 6)
        lock.lock(); print("mic \(m.name) frames \(v.count) level \(Ear.steady(v)?.db ?? 0) tone \(e.tone() ?? 0)"); lock.unlock()
        m.stop()
    }
    func stop() { onSamples = nil; q.async { self.s.stopRunning() } }
    func captureOutput(_ output: AVCaptureOutput, didOutput b: CMSampleBuffer, from connection: AVCaptureConnection) {
        guard let bb = CMSampleBufferGetDataBuffer(b) else { return }
        let len = CMBlockBufferGetDataLength(bb)
        guard len >= 4 else { return }
        var x = [Float](repeating: 0, count: len / 4)
        let ok = x.withUnsafeMutableBytes { CMBlockBufferCopyDataBytes(bb, atOffset: 0, dataLength: len / 4 * 4, destination: $0.baseAddress!) }
        if ok == kCMBlockBufferNoErr { onSamples?(x) }
    }
}

struct NoiseResult: Codable { var time = Date(), idle = 0.0, normal = 0.0, quiet = 0.0, clean = true }

final class Noise: ObservableObject {
    @Published var on = false
    @Published var db: Double?                 // уже з поправкою
    @Published var bands = [Double](repeating: 0, count: Ear.bandCount)     // 0…1
    @Published var line: [(Date, Double)] = []
    @Published var tone: Double?
    @Published var error: String?
    @Published var denied = false
    @Published var step: String?               // хід порівняння
    @Published var progress = 0.0
    @Published var results: [NoiseResult] = loadJSON("noise.json", [])
    @Published var cal = Prefs.num("NoiseCal", 95)
    private var mic: Mic?, ear: Ear?, shown = -140.0, lastLine = Date.distantPast, began = Date(), silent = 0
    private var levels: [Double] = [], cancel = false
    private let lock = NSLock()

    func toggle() { if on { stop() } else { start { _ in } } }
    func start(_ done: @escaping (Bool) -> Void) {
        if App.demo || on { done(on); return }
        error = nil; denied = false
        Mic.allow { ok in
            guard ok else { self.denied = true; self.error = "macOS не дає програмі слухати мікрофон. Дозволь це в «Системних налаштуваннях»."; done(false); return }
            let m = Mic(), e = Ear(rate: 48000)
            do { try m.start() } catch Mic.Fail.none { self.error = "Мікрофона не знайдено."; done(false); return } catch { self.error = "Мікрофон не відповідає. Можливо, його зайняла інша програма."; done(false); return }
            m.onSamples = { x in
                for f in e.feed(x) {
                    self.lock.lock(); self.levels.append(f.db); if self.levels.count > 3000 { self.levels.removeFirst(1000) }; self.lock.unlock()
                    let t = e.tone()
                    ui { self.show(f, t) }
                }
            }
            self.mic = m; self.ear = e; self.on = true; self.shown = -140; self.line = []; self.began = Date(); self.silent = 0
            done(true)
        }
    }
    func stop() {
        cancel = true
        mic?.stop(); mic = nil; ear = nil
        guard on else { return }
        on = false; tone = nil; bands = [Double](repeating: 0, count: Ear.bandCount)
    }
    private func show(_ f: Ear.Frame, _ t: Double?) {
        guard on else { return }
        if f.db < -130 { silent += 1; if silent == 25 { error = "Мікрофон мовчить: схоже, його вимкнено або гучність входу на нулі." } } else { if silent >= 25 { error = nil }; silent = 0 }
        shown = shown < -139 ? f.db : shown + (f.db - shown) * 0.25
        db = shown + cal; tone = t
        for i in 0..<bands.count { let v = min(1, max(0, (f.bands[i] + cal - 5) / 50)); bands[i] = v > bands[i] ? bands[i] + (v - bands[i]) * 0.6 : bands[i] + (v - bands[i]) * 0.2 }
        if Date().timeIntervalSince(lastLine) >= 0.5 { lastLine = Date(); line.append((Date(), shown + cal)); line.removeAll { Date().timeIntervalSince($0.0) > 120 } }
        if step == nil, Date().timeIntervalSince(began) > 900 { stop() }        // забуту сторінку мікрофон не слухає
    }
    func calibrate(_ d: Double) { cal = min(130, max(60, cal + d)); Prefs.d.set(cal, forKey: "NoiseCal"); line = line.map { ($0.0, $0.1 + d) }; if let x = db { db = x + d } }

    // ── Режими на слух ──
    func compare(_ e: Engine) {
        guard step == nil, !App.demo else { return }
        if Stores.test.step != nil { error = "Спершу дочекайся кінця «Тесту режимів»."; return }
        guard Quiet.low, Quiet.ready else { error = Quiet.low ? "Спершу дозволь перемикати режими на «Зведенні»." : "На цьому Mac немає режиму малого споживання, порівнювати нічого."; return }
        if Stores.silence.sounding { Stores.silence.stopSounds() }        // тихі звуки завадили б слухати
        start { ok in
            guard ok else { return }
            self.cancel = false; self.step = "Слухаю кімнату"; self.progress = 0
            bg { self.run3() }
        }
    }
    func cancelTest() { cancel = true }
    private func run3() {
        let before = Quiet.current(), total = 122.0
        Quiet.unfinished = before
        func mode(_ v: String) { run("/usr/bin/sudo", ["-n", "/usr/bin/pmset", "-a", Quiet.key, v]) }
        var gone = 0.0
        func wait(_ sec: Double, _ t: String) { for _ in 0..<Int(sec) { if cancel { return }; let left = Int(total - gone); ui { self.step = "\(t) · ще \(left) с"; self.progress = gone / total }; Thread.sleep(forTimeInterval: 1); gone += 1 } }
        func listen(_ t: String) -> (db: Double, clean: Bool)? {
            lock.lock(); levels = []; lock.unlock()
            wait(12, t)
            lock.lock(); defer { lock.unlock() }
            return Ear.steady(levels)
        }
        let idle = listen("Слухаю кімнату, помовч трохи")
        let load = Burner(); load.start()
        mode("0"); wait(37, "«Звичайний»: вентилятори розкручуються")
        let a = listen("«Звичайний»: слухаю, помовч трохи")
        mode("1"); wait(49, "«Тихий»: чекаю, доки вентилятори сповільняться")
        let b = listen("«Тихий»: слухаю, помовч трохи")
        load.stop(); mode("\(before)"); Quiet.unfinished = nil
        ui {
            self.step = nil; self.progress = 0
            if self.cancel { self.error = self.on ? "Порівняння зупинено." : nil; return }
            guard let i = idle, let x = a, let y = b, x.db > -130 else { self.error = "Мікрофон не передав звуку, порівняти не вийшло."; self.stop(); return }
            self.results.append(NoiseResult(idle: i.db, normal: x.db, quiet: y.db, clean: i.clean && x.clean && y.clean))
            if self.results.count > 30 { self.results.removeFirst() }
            saveJSON("noise.json", self.results)
            self.stop()
        }
    }
    static func verdict(_ r: NoiseResult) -> (String, String) {
        let d = r.normal - r.quiet
        if r.normal - r.idle < 2 && r.quiet - r.idle < 2 { return ("Mac не чути навіть під навантаженням", "Обидва режими не голосніші за саму кімнату.") }
        if d >= 1.5 { return ("«Тихий» тихіший на \(Int(d.rounded())) дБ", "На слух це приблизно \(F.n(pow(2, d / 10), 1)) раза тихіше.") }
        if d <= -1.5 { return ("«Тихий» цього разу не тихіший", "Найімовірніше, завадив звук у кімнаті або вентилятори ще не сповільнилися. Повтори порівняння.") }
        return ("Різниці майже не чутно", "Під цим навантаженням вентилятори шумлять однаково в обох режимах.")
    }

    func demo() {
        on = true; db = 36.4; tone = 238; line = []
        for i in 0..<Ear.bandCount {
            let x = Double(i), low = (x - 8) / 7, high = (x - 19) / 3
            let v = 0.62 * exp(-low * low) + 0.16 * exp(-high * high)
            bands[i] = max(0.06, v + 0.05 * sin(x * 1.7))
        }
        for i in 0..<240 {
            let x = Double(i), t = Date().addingTimeInterval((x - 240) / 2)
            var y = 36 + 1.2 * sin(x / 14)
            if i > 90 && i < 130 { y += 7 * sin((x - 90) / 40 * Double.pi) }
            line.append((t, y))
        }
        results = [NoiseResult(time: Date().addingTimeInterval(-86400 * 20), idle: -64, normal: -49.5, quiet: -56, clean: true), NoiseResult(idle: -64, normal: -50, quiet: -57, clean: true)]
    }
}

/// Навантаження на всі ядра, щоб вентиляторам було що охолоджувати.
final class Burner {
    private var go = false
    func start() {
        go = true
        for _ in 0..<ProcessInfo.processInfo.activeProcessorCount {
            let t = Thread { var x = 1.0001; while self.go { for i in 1...200_000 { x = (x * 1.0000001 + Double(i)).squareRoot() } }; if x == 42 { print(x) } }
            t.qualityOfService = .userInitiated; t.start()
        }
    }
    func stop() { go = false }
}

// ── Сторінка ──
struct NoisePage: View {
    @EnvironmentObject var e: Engine
    @EnvironmentObject var nav: Nav
    @ObservedObject var n = Stores.noise
    var body: some View {
        VStack(spacing: 16) {
            hero
            if n.denied { HStack { Btn("Відкрити налаштування мікрофона", main: true) { NSWorkspace.shared.open(URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_Microphone")!) }; Spacer() } }
            live
            Card("Гучність", "останні дві хвилини") { graph }
            Cols { modes; about }
        }.onDisappear { n.stop() }
    }
    static func color(_ d: Double) -> Color { d < 44 ? C.green : d < 52 ? C.orange : C.red }

    var hero: Hero {
        if let x = n.error { return Hero(icon: "mic.slash.fill", color: C.hex(0xD9730D), title: "Не чую", sub: x) }
        if let d = n.db, n.on { return Hero(icon: "ear", color: d < 44 ? C.hex(0x248A3D) : d < 52 ? C.hex(0xD9730D) : C.hex(0xD70015), title: cap(Ear.word(d)), sub: "Приблизно \(Int(d.rounded())) дБ, \(Ear.like(d)).") }
        return Hero(icon: "ear", color: C.hex(0x0071E3), title: "Послухай, як працює твій Mac", sub: "Мікрофон вимірює гучність. Звук не записується й нікуди не надсилається.")
    }
    func cap(_ s: String) -> String { s.prefix(1).uppercased() + s.dropFirst() }

    var live: some View {
        Card("Зараз") {
            HStack(alignment: .center, spacing: 24) {
                VStack(alignment: .leading, spacing: 2) {
                    HStack(alignment: .firstTextBaseline, spacing: 6) {
                        Text(n.on ? n.db.map { "\(Int($0.rounded()))" } ?? "…" : "—").font(.system(size: 54, weight: .bold, design: .rounded).monospacedDigit()).foregroundColor(n.on ? NoisePage.color(n.db ?? 0) : C.ink2)
                        Text("дБ").t(18, .semibold, C.ink2)
                    }
                    Btn(n.on ? "Зупинити" : "Слухати", main: !n.on, off: n.step != nil) { n.toggle() }.padding(.top, 6)
                }.frame(width: 130, alignment: .leading)
                VStack(spacing: 6) {
                    Spectrum(v: n.bands, live: n.on).frame(height: 96)
                    HStack { Text("низькі звуки").t(11, .regular, C.ink2); Spacer(); Text("високі звуки").t(11, .regular, C.ink2) }
                }
            }
            Line()
            Stats([Stat("Найтихіше", edge(true)), Stat("Найгучніше", edge(false)), Stat("Що чути", sound), Stat("Вентилятор", e.s.fan.map { $0 < 1 ? "стоїть" : "\(Int($0)) об/хв" } ?? "не видно")])
        }
    }
    func edge(_ low: Bool) -> String { let l = n.line.map { $0.1 }; return (low ? l.min() : l.max()).map { "\(Int($0.rounded())) дБ" } ?? "—" }
    var sound: String { !n.on ? "—" : n.tone.map { "\(Ear.toneWord($0)), \(Int(($0 / 10).rounded()) * 10) Гц" } ?? "рівний шум" }

    var graph: some View {
        let now = n.on && !App.demo ? Date() : n.line.last?.0 ?? Date()       // після зупинки лінія стоїть на місці
        let pts = n.line.map { (1 + $0.0.timeIntervalSince(now) / 120, $0.1) }.filter { $0.0 >= 0 }
        let lo = max(0, ((pts.map { $0.1 }.min() ?? 30) - 3) / 10).rounded(.down) * 10, hi = max(lo + 30, ((pts.map { $0.1 }.max() ?? 50) + 3) / 10 * 10)
        return Group {
            if pts.count > 1 { Chart(lines: [(pts, C.blue)], lo: lo, hi: (hi / 10).rounded(.up) * 10, unit: "", step: 10, x: ["2 хв тому", "1 хв", "зараз"], dot: n.on).frame(height: 160) }
            else { Text("Натисни «Слухати», і тут з'явиться лінія гучності. Увімкни «Тихий» режим або закрий важку програму й дивись, як вона опускається.").t(13, .regular, C.ink2).fixedSize(horizontal: false, vertical: true) }
        }
    }

    var modes: some View {
        Card("Режими на слух") {
            if let r = n.results.last, n.step == nil {
                let v = Noise.verdict(r), top = max(r.normal, r.quiet, r.idle) + n.cal
                Text(v.0).t(17, .semibold).fixedSize(horizontal: false, vertical: true)
                Text(v.1).t(13, .regular, C.ink2).fixedSize(horizontal: false, vertical: true).padding(.top, 3).padding(.bottom, 12)
                bar("Кімната без навантаження", r.idle + n.cal, top, C.gray); bar("«Звичайний»", r.normal + n.cal, top, C.orange); bar("«Тихий»", r.quiet + n.cal, top, C.green)
                if !r.clean { Text("Під час заміру було чути сторонні звуки, тому числа можуть бути неточними.").t(12, .regular, C.orange).fixedSize(horizontal: false, vertical: true).padding(.top, 8) }
                Text(past).t(12, .regular, C.ink2).fixedSize(horizontal: false, vertical: true).padding(.top, 8)
            } else if let s = n.step {
                Text(s).t(15, .semibold).fixedSize(horizontal: false, vertical: true)
                Bar(value: n.progress, color: C.blue).frame(height: 6).padding(.vertical, 12)
            }
            if n.step == nil && n.results.isEmpty {
                Text("Програма дві хвилини вантажить процесор, перемикає «Звичайний» і «Тихий» та слухає, наскільки гучні вентилятори. Режим потім повернеться сам.").t(13, .regular, C.ink2).fixedSize(horizontal: false, vertical: true)
                if e.s.fans.isEmpty { Text("Вентилятора я тут не бачу. Якщо це MacBook Air на чипі M, його й немає: такий Mac завжди безшумний.").t(13, .regular, C.ink2).fixedSize(horizontal: false, vertical: true).padding(.top, 8) }
            }
            if n.step == nil { Btn(n.results.isEmpty ? "Порівняти режими" : "Порівняти ще раз", main: true) { n.compare(e) }.padding(.top, 12) } else { Btn("Зупинити") { n.cancelTest() } }
        }
    }
    var past: String {
        let l = n.results.suffix(4)
        func f(_ r: NoiseResult) -> String { "\(F.ua(r.time, "d MMM")): \(Int((r.normal - r.quiet).rounded())) дБ" }
        return l.count < 2 ? "Заміряно \(F.ua(l.last?.time ?? Date(), "d MMMM, HH:mm"))." : "Різниця раніше: " + l.dropLast().reversed().map(f).joined(separator: ", ") + "."
    }
    func bar(_ name: String, _ v: Double, _ top: Double, _ c: Color) -> some View {
        VStack(spacing: 5) {
            HStack { Text(name).t(13); Spacer(); Text("\(Int(v.rounded())) дБ").t(13, .semibold) }
            Bar(value: max(0.03, (v - 15) / max(10, top - 15)), color: c).frame(height: 8)
        }.padding(.bottom, 10)
    }

    var about: some View {
        Card("Точність і приватність") {
            Text("Різницю між режимами шумомір показує точно, а самі децибели приблизно: кожен мікрофон чує трохи по-своєму. Маєш справжній шумомір? Підправ число, щоб збігалося.").t(13, .regular, C.ink2).fixedSize(horizontal: false, vertical: true)
            HStack(spacing: 8) {
                Btn("−1 дБ") { n.calibrate(-1) }; Btn("+1 дБ") { n.calibrate(1) }
                Text(n.cal == 95 ? "без поправки" : "поправка \(n.cal > 95 ? "+" : "−")\(Int(abs(n.cal - 95))) дБ").t(13, .regular, C.ink2)
            }.padding(.top, 12)
            Line()
            Text("Мікрофон працює лише тоді, коли ти натиснув «Слухати» або порівнюєш режими, і вимикається, щойно відкриєш інший розділ. Звук одразу перетворюється на числа, нічого не записується й нікуди не надсилається.").t(13, .regular, C.ink2).fixedSize(horizontal: false, vertical: true)
        }
    }
}

/// Стовпчики спектра: від низьких звуків зліва до високих справа.
struct Spectrum: View {
    var v: [Double], live: Bool
    var body: some View {
        GeometryReader { g in
            HStack(alignment: .bottom, spacing: 4) {
                ForEach(0..<v.count, id: \.self) { i in
                    Capsule().fill(live ? SpectrumTint.grad(i, v.count) : LinearGradient(gradient: Gradient(colors: [C.field, C.field]), startPoint: .top, endPoint: .bottom))
                        .frame(height: max(5, g.size.height * CGFloat(live ? v[i] : 0.05))).frame(maxHeight: .infinity, alignment: .bottom)
                }
            }
        }
    }
}
enum SpectrumTint {
    /// Від синього (низькі) до фіолетового (високі).
    static func grad(_ i: Int, _ n: Int) -> LinearGradient {
        let t = Double(i) / Double(max(1, n - 1)), c = Color(red: 0.10 + 0.45 * t, green: 0.52 - 0.20 * t, blue: 1.0 - 0.04 * t)
        return LinearGradient(gradient: Gradient(colors: [c, c.opacity(0.55)]), startPoint: .top, endPoint: .bottom)
    }
}
