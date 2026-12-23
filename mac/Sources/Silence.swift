// Тихий ПК для Mac — розділ «Тиша»: оцінка, тихі звуки, тиха година та швидкий пошук. (Шумомір — у Noise.swift.)
import AppKit
import Carbon.HIToolbox
import SwiftUI

/// Один рядок оцінки: скільки балів дано з можливих і що можна зробити.
struct ScorePart: Identifiable { var id: String, name: String, max: Int, got = 0, note = "", act: String? = nil, known = false }

/// «Оцінка тиші» 0…100. Ті самі правила — у версії для Windows (src/Silence.cs). Невідомі показники не рахуються.
enum SilenceScore {
    static func part(_ v: Double, _ good: Double, _ bad: Double, _ m: Int) -> Int { Int((Double(m) * max(0, min(1, (bad - v) / (bad - good)))).rounded()) }
    static func parts(temp: Double?, fan: Double?, load: Double?, mode: String?, dust: Int?, autorun: Int?) -> [ScorePart] {
        var t = ScorePart(id: "temp", name: "Температура", max: 25)
        if let v = temp {
            t.known = true; t.got = part(v, 55, 90, 25)
            t.note = "\(Int(v.rounded()))°. " + (t.got >= 20 ? "Нема чого охолоджувати." : t.got >= 10 ? "Тепліше, ніж могло б бути." : "Гаряче, тому Mac охолоджується на повну.")
            if t.got < 20 { t.act = "Що гріє" }
        }
        var f = ScorePart(id: "fan", name: "Вентилятор", max: 20)
        if let v = fan {
            f.known = true; f.got = part(v, 1200, 4500, 20)
            f.note = v < 1 ? "Стоїть, його зовсім не чути." : "\(Int(v.rounded())) об/хв. " + (f.got >= 16 ? "Майже не чути." : f.got >= 8 ? "Помітно в тихій кімнаті." : "Його добре чути.")
            if f.got < 16 { f.act = "Послухати" }
        }
        var c = ScorePart(id: "load", name: "Навантаження", max: 20)
        if let v = load {
            c.known = true; c.got = part(v, 12, 70, 20)
            c.note = "Процесор зайнятий на \(Int(v.rounded()))%. " + (c.got >= 16 ? "Нічого зайвого не працює." : "Закрий важку програму, якщо вона зараз не потрібна.")
            if c.got < 16 { c.act = "Програми" }
        }
        var m = ScorePart(id: "mode", name: "Режим", max: 15)
        if let v = mode {
            m.known = true; m.got = v == "quiet" ? 15 : v == "normal" ? 6 : 0
            m.note = m.got == 15 ? "Тихий режим уже працює." : v == "normal" ? "«Тихий» прибере зайвий нагрів і шум." : "Режим для швидкості: процесор гріється сильніше."
            if m.got < 15 { m.act = "Увімкнути «Тихий»" }
        }
        var d = ScorePart(id: "dust", name: "Охолодження", max: 10)
        if let v = dust {
            d.known = true; d.got = v == 0 ? 10 : v == 1 ? 5 : 0
            d.note = v == 0 ? "Пилу не видно." : v == 1 ? "Гріється трохи сильніше, ніж раніше." : "Схоже, час почистити від пилу."
            if v > 0 { d.act = "Подивитися" }
        }
        var a = ScorePart(id: "autorun", name: "Автозапуск", max: 10)
        if let v = autorun {
            a.known = true; a.got = part(Double(v), 6, 20, 10)
            a.note = F.plural(v, "програма стартує", "програми стартують", "програм стартує") + " разом із системою." + (a.got >= 8 ? "" : " Зайві працюють у фоні весь день.")
            if a.got < 8 { a.act = "Прибрати зайве" }
        }
        return [t, f, c, m, d, a]
    }
    static func total(_ l: [ScorePart]) -> Int? {
        let k = l.filter { $0.known }, m = k.reduce(0) { $0 + $1.max }
        return m < 40 ? nil : Int((100 * Double(k.reduce(0) { $0 + $1.got }) / Double(m)).rounded())
    }
    static func title(_ s: Int?) -> String { guard let v = s else { return "Збираю дані…" }; return v >= 90 ? "Повна тиша" : v >= 75 ? "Спокійно й тихо" : v >= 55 ? "Може бути тихіше" : "Є що стишити" }
    static func color(_ s: Int?) -> Color { guard let v = s else { return C.gray }; return v >= 75 ? C.green : v >= 55 ? C.orange : C.red }

    static func test() {
        let best = parts(temp: 45, fan: 0, load: 5, mode: "quiet", dust: 0, autorun: 4)
        precondition(total(best) == 100 && !best.contains { $0.act != nil }, "найкраща оцінка")
        precondition(total(parts(temp: 95, fan: 5200, load: 95, mode: "power", dust: 2, autorun: 30)) == 0, "найгірша оцінка")
        precondition(total(parts(temp: nil, fan: nil, load: 10, mode: "normal", dust: nil, autorun: 5)) == 80, "оцінка без датчиків")
        precondition(total(parts(temp: nil, fan: nil, load: nil, mode: "quiet", dust: nil, autorun: nil)) == nil, "замало даних")
    }
}

/// Тихі звуки, тиха година й згладжені показники для оцінки.
final class Silence: ObservableObject {
    static let minutes = [25, 50, 90, 120]
    let player = CalmPlayer()
    @Published var level = [Double](repeating: 0, count: 6)                 // 0 — вимкнено
    @Published var saved: [Double] = Silence.load()
    @Published var volume = Prefs.num("CalmVolume", 0.6)
    @Published var sleep = 0                                                // хвилини таймера
    @Published var sleepAt: Date?
    @Published var error: String?
    @Published var till: Date?                                              // кінець тихої години
    @Published var minutes = Int(Prefs.num("CalmMinutes", 50))
    @Published var log: [String: Int] = loadJSON("calm.json", [:])
    @Published var now = Date()
    @Published var temp: Double?
    @Published var load: Double?
    @Published var autorun: Int?
    private var from = Date(), length = 0, temp0: Double?, timer: Timer?

    static func load() -> [Double] { let v = (Prefs.d.array(forKey: "CalmLevels") as? [Double]) ?? []; return v.count == 6 ? v.map { min(1, max(0.05, $0)) } : [Double](repeating: 0.7, count: 6) }
    var on: Bool { till != nil }
    var sounding: Bool { level.contains { $0 > 0 } }

    func start() {
        player.synth.master = volume
        let t = Timer(timeInterval: 1, repeats: true) { _ in self.tick() }
        t.tolerance = 0.2
        RunLoop.main.add(t, forMode: .common)
        timer = t
        if Prefs.bool("CalmHotkey", true) { HotKey.set(true) }
    }
    private func tick() {
        let e = Engine.shared
        let c = e.s.cpu
        load = load.map { $0 + (c - $0) * 0.05 } ?? (e.ready ? c : nil)
        if let t = e.s.hot { temp = temp.map { $0 + (t - $0) * 0.1 } ?? t }
        if let t = till, Date() >= t { end(true) }
        if let s = sleepAt, Date() >= s { stopSounds() }
        if on || sleepAt != nil { now = Date() }
    }

    // ── Звуки ──
    func toggle(_ i: Int) { level[i] = level[i] > 0 ? 0 : saved[i]; changed() }
    func set(_ i: Int, _ v: Double) { let x = min(1, max(0.05, v)); level[i] = x; saved[i] = x; changed() }
    func setVolume(_ v: Double) { volume = min(1, max(0, v)); player.synth.master = volume; Prefs.d.set(volume, forKey: "CalmVolume") }
    private func changed() {
        error = nil
        if Stores.noise.step != nil { level = [Double](repeating: 0, count: 6); error = "Шумомір зараз слухає вентилятори, зачекай трохи."; return }
        Prefs.d.set(saved, forKey: "CalmLevels")
        let act = (0..<6).filter { level[$0] > 0 }
        if !act.isEmpty { Prefs.d.set(act, forKey: "CalmLast") }
        for i in 0..<6 { player.synth.target[i] = level[i] }
        if App.demo { return }
        if act.isEmpty { player.stop(); sleepAt = nil; sleep = 0 }
        else if !player.play() { level = [Double](repeating: 0, count: 6); error = "macOS не знайшла, куди грати. Під'єднай навушники чи колонки й спробуй ще раз." }
    }
    func stopSounds() { level = [Double](repeating: 0, count: 6); sleepAt = nil; sleep = 0; changed() }
    /// Те, що грало минулого разу, або рівний шум.
    func playLast() { for i in (Prefs.d.array(forKey: "CalmLast") as? [Int]) ?? [0] where i >= 0 && i < 6 { level[i] = saved[i] }; changed() }
    func setSleep(_ m: Int) { sleep = m; sleepAt = m == 0 ? nil : Date().addingTimeInterval(Double(m) * 60); now = Date() }

    // ── Тиха година ──
    func toggleCalm() { if on { end(false) } else { begin(minutes) } }
    func begin(_ m: Int) {
        let e = Engine.shared
        length = m; from = Date(); now = from; till = from.addingTimeInterval(Double(m) * 60); temp0 = temp
        e.evaluate()
        if Prefs.bool("CalmSound", false), !sounding { playLast() }
        if e.needAuth { Windows.me.show() }
        else if !(Windows.me.win?.isVisible ?? true) { Notify.send("Тиха година почалася", "Mac працюватиме тихо до \(F.ua(till!, "HH:mm")).") }
    }
    func end(_ done: Bool) {
        guard let t = till else { return }
        let was = Int(((done ? t : Date()).timeIntervalSince(from) / 60).rounded())
        till = nil
        if was > 0 { log[F.day(Date()), default: 0] += was; saveJSON("calm.json", log) }
        if was >= 5, let a = temp0, let b = temp { Prefs.d.set((a - b).rounded(), forKey: "CalmCooled") }
        if Prefs.bool("CalmSound", false), sounding { stopSounds() }
        Engine.shared.evaluate()
        if done || !(Windows.me.win?.isVisible ?? true) { Notify.send("Тиха година завершилася", "Було \(F.plural(was, "хвилина", "хвилини", "хвилин")) тиші. Режим повернувся до звичного.") }
    }
    func sum(_ days: Int?) -> Int {
        guard let d = days else { return log.values.reduce(0, +) }
        let edge = F.day(Date().addingTimeInterval(-86400 * Double(d - 1)))
        return log.filter { $0.key >= edge }.values.reduce(0, +)
    }
    static func text(_ m: Int) -> String { m >= 60 ? "\(m / 60) год" + (m % 60 > 0 && m < 600 ? " \(m % 60)" : "") : "\(m) хв" }

    func demo(_ sub: Int) {
        temp = 63; load = 14; autorun = 9; log = [F.day(Date()): 75, F.day(Date().addingTimeInterval(-172800)): 50, "2026-01-01": 90]
        level = sub == 2 ? [0, 0.7, 0, 0, 0.45, 0] : level.map { _ in 0 }
        if sub == 3 { minutes = 50; length = 50; now = Date(); from = now.addingTimeInterval(-1020); till = from.addingTimeInterval(3000) } else { till = nil }
    }
    var left: Double { max(0, (till ?? now).timeIntervalSince(now)) }
    var part: Double { on ? left / Double(max(1, length) * 60) : 1 }
}

/// Гаряча клавіша ⌃⌥⌘T: починає й завершує тиху годину з будь-якої програми.
enum HotKey {
    private static var ref: EventHotKeyRef?, hooked = false
    @discardableResult static func set(_ on: Bool) -> Bool {
        if App.demo { return true }
        if let r = ref { UnregisterEventHotKey(r); ref = nil }
        if !on { return true }
        if !hooked {
            hooked = true
            var spec = EventTypeSpec(eventClass: OSType(kEventClassKeyboard), eventKind: UInt32(kEventHotKeyPressed))
            InstallEventHandler(GetApplicationEventTarget(), { _, _, _ in ui { Stores.silence.toggleCalm() }; return noErr }, 1, &spec, nil, nil)
        }
        let id = EventHotKeyID(signature: 0x54504B31, id: 1)
        return RegisterEventHotKey(UInt32(kVK_ANSI_T), UInt32(cmdKey | optionKey | controlKey), id, GetApplicationEventTarget(), 0, &ref) == noErr
    }
}

/// Велике кільце: оцінка або зворотний відлік.
struct Ring: View {
    var part: Double, big: String, small: String, color: Color
    var body: some View {
        ZStack {
            Circle().stroke(C.field, lineWidth: 13)
            Circle().trim(from: 0, to: CGFloat(max(0.001, min(1, part)))).stroke(color, style: StrokeStyle(lineWidth: 13, lineCap: .round)).rotationEffect(.degrees(-90))
            VStack(spacing: 0) {
                Text(big).font(.system(size: 40, weight: .bold, design: .rounded).monospacedDigit()).foregroundColor(C.ink).lineLimit(1).minimumScaleFactor(0.6)
                Text(small).t(12, .regular, C.ink2)
            }.padding(18)
        }.padding(7).frame(width: 178, height: 178)
    }
}

// ── Оцінка ──
struct ScorePage: View {
    @EnvironmentObject var e: Engine
    @EnvironmentObject var nav: Nav
    @ObservedObject var s = Stores.silence
    var parts: [ScorePart] {
        let m: String? = !Quiet.low && !App.demo ? nil : e.eco || e.mode == .quiet || e.mode == .veryQuiet ? "quiet" : e.mode == .normal ? "normal" : "power"
        let d = e.cooling.load.map { $0 >= 7 ? 2 : $0 >= 4 ? 1 : 0 }
        return SilenceScore.parts(temp: s.temp, fan: e.s.fan, load: s.load, mode: m, dust: d, autorun: s.autorun)
    }
    var body: some View {
        let l = parts, t = SilenceScore.total(l), ways = l.filter { $0.act != nil }
        let best = ways.max { $0.max - $0.got < $1.max - $1.got }
        let top = max(1, l.filter { $0.known }.reduce(0) { $0 + $1.max })
        return VStack(spacing: 16) {
            Hero(icon: "speedometer", color: t == nil ? C.hex(0x6E6E73) : t! >= 75 ? C.hex(0x248A3D) : t! >= 55 ? C.hex(0xD9730D) : C.hex(0xD70015), title: SilenceScore.title(t),
                 sub: t == nil ? "Перша оцінка буде за кілька секунд." : ways.isEmpty ? "Mac працює так тихо, як може." : "Є \(F.plural(ways.count, "спосіб", "способи", "способів")) зробити ще тихіше.")
            Card("Оцінка тиші", "зі 100 можливих") {
                HStack(spacing: 26) {
                    Ring(part: Double(t ?? 0) / 100, big: t.map { "\($0)" } ?? "…", small: "зі 100", color: SilenceScore.color(t))
                    VStack(alignment: .leading, spacing: 6) {
                        Text(best.map { "Найбільше допоможе: \($0.name.lowercased())" } ?? "Тихіше вже нікуди").t(17, .semibold).fixedSize(horizontal: false, vertical: true)
                        Text(best.map { "\($0.note) Це до +\(max(1, Int((100 * Double($0.max - $0.got) / Double(top)).rounded()))) до оцінки." } ?? "Усе, від чого залежить шум, у нормі. Можеш увімкнути тиху годину й зосередитися.").t(13, .regular, C.ink2).fixedSize(horizontal: false, vertical: true)
                        Btn(best?.act ?? "Тиха година", main: true) { act(best?.id) }.padding(.top, 8)
                    }
                    Spacer(minLength: 0)
                }
            }
            Card("З чого складається") {
                ForEach(l) { p in
                    if p.id != l[0].id { Line() }
                    row(p)
                }
            }
        }.onAppear { if s.autorun == nil && !App.demo { bg { let n = Autorun.list().filter { $0.on }.count; ui { s.autorun = n } } } }
    }
    func row(_ p: ScorePart) -> some View {
        let q = Double(p.got) / Double(p.max), c = !p.known ? C.gray : q >= 0.75 ? C.green : q >= 0.4 ? C.orange : C.red
        return HStack(spacing: 12) {
            Text(p.known ? "\(p.got)" : "—").t(13, .bold, c).frame(width: 34, height: 34).background(Circle().fill(c.opacity(0.16)))
            VStack(alignment: .leading, spacing: 2) {
                Text(p.name).t(13, .semibold)
                Text(p.known ? p.note : "Поки не видно, тому не враховано.").t(12, .regular, C.ink2).fixedSize(horizontal: false, vertical: true)
            }
            Spacer(minLength: 8)
            if let a = p.act { Btn(a) { act(p.id) } } else if p.known { Text("добре").t(12, .semibold, C.green) }
        }
    }
    func act(_ id: String?) {
        switch id {
        case "temp", "load": nav.go(3, 0)
        case "fan": nav.go(Nav.calm, 1)
        case "dust": nav.go(2, 3)
        case "autorun": nav.go(3, 1)
        case "mode": e.pick(.quiet); if e.needAuth { nav.go(0, 0) }
        default: nav.go(Nav.calm, 3)
        }
    }
}

// ── Тихі звуки ──
struct SoundsPage: View {
    @EnvironmentObject var nav: Nav
    @ObservedObject var s = Stores.silence
    static let tints: [UInt32] = [0x6E6E73, 0x0071E3, 0x0088A8, 0x248A5A, 0xD9600D, 0x6A55E0]
    var body: some View {
        let on = (0..<6).filter { s.level[$0] > 0 }.map { CalmSynth.names[$0].lowercased() }
        return VStack(spacing: 16) {
            if let x = s.error { Hero(icon: "speaker.slash.fill", color: C.hex(0xD9730D), title: "Звуку немає", sub: x) }
            else if on.isEmpty { Hero(icon: CalmSynth.sea, color: C.hex(0x0071E3), title: "Сховай шум за приємним звуком", sub: "Рівний звук ховає гул вентиляторів і розмови за стіною. Клікни плитку, щоб увімкнути.") }
            else { Hero(icon: CalmSynth.sea, color: C.hex(0x248A3D), title: "Грає: " + on.joined(separator: ", "), sub: "Гучність кожного звуку — смужка на його плитці. Вікно можна закрити, звук лишиться.") }
            Card("Звуки", "можна змішувати кілька") {
                let n = nav.wide ? 6 : 3
                VStack(spacing: 10) { ForEach(0..<(6 / n), id: \.self) { r in HStack(spacing: 10) { ForEach(0..<n, id: \.self) { c in tile(r * n + c) } } } }
            }
            Card("Гучність і таймер") {
                HStack(spacing: 14) {
                    Text("Загальна гучність").t(13).frame(width: 150, alignment: .leading)
                    Track(value: s.volume, color: C.hex(0x0071E3), back: C.field, knob: 18) { s.setVolume($0) }.frame(height: 24)
                    Text("\(Int((s.volume * 100).rounded()))%").t(13, .semibold, C.ink2).frame(width: 44, alignment: .trailing)
                }
                Line()
                HStack(spacing: 14) {
                    Text("Стихнути самому").t(13).frame(width: 150, alignment: .leading)
                    Pick(items: [(0, "ніколи"), (30, "30 хв"), (60, "1 год"), (120, "2 год")], sel: s.sleep) { s.setSleep($0) }
                }
                Line()
                HStack(spacing: 14) {
                    Btn("Вимкнути все", off: on.isEmpty) { s.stopSounds() }
                    Text(s.sleepAt.map { "Стихне за \(SoundsPage.left($0.timeIntervalSince(s.now)))." } ?? "Звуки створює сама програма, інтернет не потрібен.").t(12, .regular, C.ink2)
                }
            }
        }
    }
    static func left(_ x: Double) -> String { x < 60 ? "\(max(0, Int(x))) с" : x < 3600 ? "\(Int((x / 60).rounded(.up))) хв" : "\(Int(x / 3600)) год \(Int(x / 60) % 60) хв" }
    func tile(_ i: Int) -> some View {
        let on = s.level[i] > 0, c = C.hex(SoundsPage.tints[i])
        return VStack(alignment: .leading, spacing: 6) {
            Button(action: { s.toggle(i) }) {
                VStack(alignment: .leading, spacing: 8) {
                    Image(systemName: CalmSynth.icons[i]).font(.system(size: 20, weight: .medium)).foregroundColor(on || Theme.shared.look == .glass ? .white : c).frame(height: 26)
                    Text(CalmSynth.names[i]).t(14, .semibold, on ? .white : nil).lineLimit(1).minimumScaleFactor(0.8)
                }.frame(maxWidth: .infinity, alignment: .leading).contentShape(Rectangle())
            }.buttonStyle(PlainButtonStyle()).accessibilityLabel(Text(CalmSynth.names[i] + (on ? ", грає" : "")))
            Group {
                if on { Track(value: s.level[i], color: .white, back: Color.white.opacity(0.32), knob: 14) { s.set(i, $0) } } else { Text("вимкнено").t(12, .regular, C.ink2) }
            }.frame(height: 20)
        }.padding(14).background(RoundedRectangle(cornerRadius: 12, style: .continuous).fill(on ? c : C.field))
    }
}

struct Track: View {
    var value: Double, color: Color, back: Color, knob: CGFloat, set: (Double) -> Void
    var body: some View {
        GeometryReader { g in
            let w = max(1, g.size.width - knob), x = w * CGFloat(min(1, max(0, value)))
            ZStack(alignment: .leading) {
                Capsule().fill(back).frame(height: 6)
                Capsule().fill(color).frame(width: x + knob / 2, height: 6)
                Circle().fill(Color.white).shadow(color: Color.black.opacity(0.25), radius: 1.5, y: 1).frame(width: knob, height: knob).offset(x: x)
            }.frame(maxHeight: .infinity).contentShape(Rectangle())
                .gesture(DragGesture(minimumDistance: 0).onChanged { set(Double(($0.location.x - knob / 2) / w)) })
        }
    }
}

// ── Тиха година ──
struct CalmPage: View {
    @EnvironmentObject var e: Engine
    @ObservedObject var s = Stores.silence
    @State private var sound = Prefs.bool("CalmSound", false)
    @State private var key = Prefs.bool("CalmHotkey", true)
    @State private var busy = false
    var body: some View {
        VStack(spacing: 16) {
            Hero(icon: "moon.fill", color: s.on ? C.hex(0x248A3D) : C.hex(0x0071E3), title: s.till.map { "Тиша до \(F.ua($0, "HH:mm"))" } ?? "Тиха година", sub: s.on ? "Нічого більше робити не треба." : "Вибери, скільки часу має бути тихо.")
            AuthCard()
            Card("Тиха година") {
                HStack(spacing: 26) {
                    Ring(part: s.part, big: s.on ? clock(s.left) : "\(s.minutes)", small: s.on ? "лишилося" : "хвилин", color: s.on ? C.green : C.hex(0x0071E3))
                    VStack(alignment: .leading, spacing: 12) {
                        Text(s.on ? "Mac тримається в «Тихому», ігри й автоматика режим не змінюють. Після цього все повернеться саме." : "Одним натиском стишує Mac на вибраний час, а потім сам повертає звичний режим. Для навчання, запису голосу, фільму чи сну.").t(13, .regular, C.ink2).fixedSize(horizontal: false, vertical: true)
                        if !s.on { Pick(items: Silence.minutes.map { ($0, "\($0) хв") }, sel: s.minutes) { s.minutes = $0; Prefs.d.set(Double($0), forKey: "CalmMinutes") }.frame(maxWidth: 380) }
                        Btn(s.on ? "Завершити" : "Почати", main: true) { s.toggleCalm() }
                    }
                    Spacer(minLength: 0)
                }
            }
            Card("Як це працює") {
                Flip(title: "Разом із тихими звуками", note: "Увімкне те, що вибрано в «Звуках», або рівний шум.", on: sound) { sound = $0; Prefs.d.set($0, forKey: "CalmSound") }
                Line()
                Flip(title: "Гаряча клавіша ⌃ ⌥ ⌘ T", note: busy ? "Цю комбінацію вже зайняла інша програма." : "Починає і завершує тиху годину з будь-якої програми.", on: key) { v in let ok = HotKey.set(v); busy = v && !ok; key = v && ok; Prefs.d.set(key, forKey: "CalmHotkey") }
            }
            Card("Скільки було тиші") {
                let cool = Prefs.num("CalmCooled", App.demo ? 9 : 0)
                Stats([Stat("Сьогодні", Silence.text(s.sum(1))), Stat("За 7 днів", Silence.text(s.sum(7))), Stat("Усього", Silence.text(s.sum(nil))), Stat("Охолов", cool > 0 ? "на \(Int(cool))°" : "—", cool > 0 ? C.green : nil)])
            }
        }
    }
    func clock(_ x: Double) -> String { let n = Int(x); return "\(n / 60):" + String(format: "%02d", n % 60) }
}

// ── Пошук ⌘K ──
struct Cmd: Identifiable { let id = UUID(); var title: String, hint: String, words = "", icon: String, run: () -> Void }

enum Search {
    static let en = Array("qwertyuiop[]asdfghjkl;'zxcvbnm,."), ua = Array("йцукенгшщзхїфівапролджєячсмитьбю")
    static func swap(_ s: String) -> String { String(s.map { c in en.firstIndex(of: c).map { ua[$0] } ?? c }) }
    static func norm(_ s: String) -> String { s.lowercased().replacingOccurrences(of: "’", with: "'").replacingOccurrences(of: "ʼ", with: "'").replacingOccurrences(of: "«", with: "").replacingOccurrences(of: "»", with: "") }
    static func score(_ c: Cmd, _ q: String) -> Int {
        let t = norm(c.title), all = " " + t + " " + norm(c.hint) + " " + norm(c.words)
        var sum = 0
        for w in q.split(separator: " ").map(String.init) {
            let stem = w.count >= 6 ? String(w.dropLast(2)) : w       // відмінки: довше слово — без закінчення
            if t.hasPrefix(w) { sum += 100 } else if (" " + t).contains(" " + stem) { sum += 60 } else if all.contains(" " + stem) { sum += 30 } else if stem.count >= 3 && all.contains(stem) { sum += 10 } else { return 0 }
        }
        return sum
    }
    static func find(_ l: [Cmd], _ query: String) -> [Cmd] {
        let q = norm(query).trimmingCharacters(in: .whitespaces)
        if q.isEmpty { return Array(l.prefix(8)) }
        let alt = swap(q)
        let r = l.enumerated().map { (n: $0.offset, c: $0.element, s: max(score($0.element, q), score($0.element, alt))) }.filter { $0.s > 0 }
        return Array(r.sorted { $0.s != $1.s ? $0.s > $1.s : $0.n < $1.n }.map { $0.c }.prefix(8))
    }
    static func test() {
        let l = [Cmd(title: "Шумомір", hint: "Тиша", words: "гучність мікрофон", icon: "") {}, Cmd(title: "Очищення", hint: "Догляд", words: "очистити сміття диск", icon: "") {}, Cmd(title: "Батарея", hint: "Датчики", words: "заряд знос ємність", icon: "") {}]
        precondition(find(l, "очист").first?.title == "Очищення" && find(l, "nbif").first?.title == "Шумомір" && find(l, "батареї").first?.title == "Батарея" && find(l, "квазар").isEmpty, "пошук")
    }

    static func commands(_ e: Engine, _ nav: Nav) -> [Cmd] {
        let s = Stores.silence
        var l: [Cmd] = []
        func act(_ t: String, _ w: String, _ i: String, _ f: @escaping () -> Void) { l.append(Cmd(title: t, hint: "дія", words: w, icon: i, run: f)) }
        func mode(_ m: Mode, _ w: String) { act("Режим «\(m.title)»", w, HomePage.icon(m)) { e.pick(m); if e.needAuth { nav.go(0, 0) } } }
        act(s.on ? "Завершити тиху годину" : "Почати тиху годину", "фокус таймер помодоро зосередитися навчання тиша", "moon.fill") { s.toggleCalm() }
        mode(.quiet, "тихо шум вентилятор холодніше")
        act(s.sounding ? "Вимкнути тихі звуки" : "Увімкнути тихі звуки", "дощ море вітер вогнище ніч шум музика сон", CalmSynth.sea) { if s.sounding { s.stopSounds() } else { s.playLast() } }
        let words: [String: String] = ["Зведення": "головна стан режими огляд", "Тест режимів": "порівняти температура швидкість бенчмарк", "Звіт": "картинка характеристики поділитися майстер скриншот",
            "Оцінка": "бали рейтинг тиша поради", "Шумомір": "гучність децибели мікрофон шумить вентилятор", "Звуки": "дощ море вітер вогнище ніч білий шум сон", "Тиха година": "фокус таймер помодоро",
            "Показники": "температура градуси вати вентилятор пам'ять графік", "Батарея": "заряд знос ємність цикли", "Диски": "ssd здоров'я ресурс", "Охолодження": "пил чистка гріється",
            "Запущені": "процеси закрити вантажить", "Автозапуск": "старт запуск разом вимкнути повільно", "Видалення": "програми деінсталяція прибрати примусово", "Графіка": "ігри fps налаштування steam",
            "Статистика": "ігри години температура", "Захист macOS": "gatekeeper filevault вірус брандмауер", "Майнери": "вірус криптовалюта підозрілий", "Мережа": "інтернет з'єднання програми",
            "Очищення": "очистити чистка сміття місце диск кеш звільнити telegram", "Диск": "перевірка помилки том", "Збої": "вилетів закрилася помилка", "Інтернет": "швидкість пінг vpn wifi"]
        let top = [1: "чат запитати ші допомога", 5: "правила гра ніч батарея перегрів", 6: "електрика гроші гривні кіловат тариф", 9: "налаштування оновлення автозапуск значок тема"]
        for i in Nav.order {
            let u = Nav.subs(i)
            if u.isEmpty { l.append(Cmd(title: Nav.secs[i].0, hint: "розділ", words: top[i] ?? "", icon: Nav.secs[i].1) { nav.go(i, 0) }) }
            for (k, t) in u.enumerated() where i != 2 || k != 1 || Machine.laptop { l.append(Cmd(title: t, hint: Nav.secs[i].0, words: words[t] ?? "", icon: Nav.secs[i].1) { nav.go(i, k) }) }
        }
        for m in Mode.allCases where m != .quiet && (m != .power || Quiet.high) { mode(m, "процесор швидкість") }
        act("Режим «Еко»", "немає світла економія батарея", "leaf.fill") { e.toggleEco() }
        act("Режим «ШІ»", "ollama модель", "sparkles") { e.toggleAI() }
        act("Світла тема", "вигляд колір день", "sun.max") { Theme.shared.set(.light) }
        act("Темна тема", "вигляд колір ніч чорна", "moon") { Theme.shared.set(.dark) }
        act("Тема «Скло»", "вигляд прозора", "square.on.square") { Theme.shared.set(.glass) }
        act("Перевірити оновлення", "нова версія", "arrow.clockwise") { Updater.shared.check(quiet: false) }
        return l
    }
}

struct SearchPanel: View {
    @EnvironmentObject var e: Engine
    @EnvironmentObject var nav: Nav
    @State var q = ""
    @State private var sel = 0
    @State private var all: [Cmd] = []
    var body: some View {
        let l = Search.find(all, q)
        return ZStack(alignment: .top) {
            Color.black.opacity(0.28).contentShape(Rectangle()).onTapGesture { nav.search = false }
            VStack(spacing: 0) {
                HStack(spacing: 12) {
                    Image(systemName: "magnifyingglass").font(.system(size: 17, weight: .semibold)).foregroundColor(C.blue)
                    Field(text: $q, move: { d in sel = max(0, min(l.count - 1, sel + d)) }, go: { run(l) }, esc: { nav.search = false }).frame(height: 26)
                }.padding(.horizontal, 18).frame(height: 54)
                Rectangle().fill(C.line).frame(height: 1)
                VStack(spacing: 2) {
                    if l.isEmpty { Text("Нічого не знайшов. Спробуй інше слово.").t(13, .regular, C.ink2).frame(height: 42) }
                    ForEach(0..<l.count, id: \.self) { i in
                        let on = i == sel
                        HStack(spacing: 12) {
                            Image(systemName: l[i].icon).font(.system(size: 14, weight: .medium)).foregroundColor(on ? .white : C.blue).frame(width: 22)
                            Text(l[i].title).t(14, .semibold, on ? .white : nil); Spacer(); Text(l[i].hint).t(12, .regular, on ? .white : C.ink2)
                        }.padding(.horizontal, 12).frame(height: 42).background(RoundedRectangle(cornerRadius: 9, style: .continuous).fill(on ? C.hex(0x0071E3) : Color.clear)).contentShape(Rectangle())
                            .onHover { if $0 { sel = i } }.onTapGesture { sel = i; run(l) }
                    }
                }.padding(8)
            }.frame(width: 520).background(Theme.shared.look == .light ? Color.white : C.hex(0x26262C)).clipShape(RoundedRectangle(cornerRadius: 14, style: .continuous))
                .overlay(RoundedRectangle(cornerRadius: 14, style: .continuous).stroke(C.line, lineWidth: 1)).shadow(color: Color.black.opacity(0.35), radius: 28, y: 12).padding(.top, 110)
        }.onAppear { all = Search.commands(e, nav); if App.demo { q = "шум" } }.onChange(of: q) { _ in sel = 0 }
    }
    func run(_ l: [Cmd]) { guard sel < l.count else { return }; nav.search = false; l[sel].run() }

    /// Поле вводу, що ловить стрілки, Enter і Esc (на macOS 11 SwiftUI сам цього не вміє).
    struct Field: NSViewRepresentable {
        @Binding var text: String
        var move: (Int) -> Void, go: () -> Void, esc: () -> Void
        final class Coord: NSObject, NSTextFieldDelegate {
            var p: Field
            init(_ p: Field) { self.p = p }
            func controlTextDidChange(_ n: Notification) { if let f = n.object as? NSTextField { p.text = f.stringValue } }
            func control(_ c: NSControl, textView: NSTextView, doCommandBy s: Selector) -> Bool {
                switch s {
                case #selector(NSResponder.moveUp(_:)): p.move(-1)
                case #selector(NSResponder.moveDown(_:)): p.move(1)
                case #selector(NSResponder.insertNewline(_:)): p.go()
                case #selector(NSResponder.cancelOperation(_:)): p.esc()
                default: return false
                }
                return true
            }
        }
        func makeCoordinator() -> Coord { Coord(self) }
        func makeNSView(context: Context) -> NSTextField {
            let f = NSTextField()
            f.isBordered = false; f.drawsBackground = false; f.focusRingType = .none; f.font = .systemFont(ofSize: 18); f.placeholderString = "Що шукаєш?"; f.delegate = context.coordinator
            DispatchQueue.main.async { f.window?.makeFirstResponder(f) }
            return f
        }
        func updateNSView(_ f: NSTextField, context: Context) { context.coordinator.p = self; if f.stringValue != text { f.stringValue = text } }
    }
}
