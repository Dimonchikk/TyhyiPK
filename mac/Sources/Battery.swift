// Тихий ПК для Mac — сторінка «Батарея»: стан, заряд і графік зносу, як у версії для Windows.
import SwiftUI

/// Розрахунки зносу батареї.
enum Wear {
    /// Скільки відсотків ємності губиться за рік (за останні 12 місяців), або nil, якщо замірів менше ніж за місяць.
    static func perYear(_ pts: [BatPoint]) -> Double? {
        let all = pts.compactMap { p in F.date(p.day).map { ($0.timeIntervalSince1970 / 86400, p.health) } }
        guard let last = all.last?.0 else { return nil }
        let use = all.filter { last - $0.0 <= 365 }
        guard use.count >= 3, last - use[0].0 >= 30 else { return nil }
        let n = Double(use.count)
        let mx = use.reduce(0) { $0 + $1.0 } / n, my = use.reduce(0) { $0 + $1.1 } / n
        var num = 0.0, den = 0.0
        for u in use { num += (u.0 - mx) * (u.1 - my); den += (u.0 - mx) * (u.0 - mx) }
        return den > 0 ? -num / den * 365 : nil
    }
    /// Скільки ще циклів до 80%, якщо батарея зношуватиметься так само, як досі.
    static func cyclesLeft(_ health: Double, _ cycles: Int) -> Int? {
        guard cycles >= 30, health < 99.5, health > 80 else { return nil }
        return Int(((health - 80) / ((100 - health) / Double(cycles)) / 10).rounded()) * 10
    }
    static func test() {
        let d = (0..<60).map { BatPoint(day: F.day(Date().addingTimeInterval(Double($0 - 59) * 86400)), health: 95 - Double($0) * 0.02, cycles: 100, design: 1) }
        precondition(abs((perYear(d) ?? 0) - 7.3) < 0.2, "знос за рік")
        precondition(perYear(Array(d.prefix(10))) == nil && cyclesLeft(89, 225) == 180 && cyclesLeft(79, 500) == nil && cyclesLeft(100, 50) == nil, "цикли")
    }
}

struct BatteryPage: View {
    @EnvironmentObject var e: Engine
    @State private var byCycles: Bool?
    var body: some View {
        VStack(spacing: 16) {
            if let b = e.s.battery {
                head(b)
                Cols { left(b); chart(b) }
            }
        }
    }

    func tint(_ h: Double?) -> Color { guard let h = h else { return C.gray }; return h >= 80 ? C.green : h >= 60 ? C.orange : C.red }

    func head(_ b: BatteryInfo) -> some View {
        let h = b.health
        let title = h == nil ? "Батарея працює" : h! >= 80 ? "Батарея в нормі" : h! >= 60 ? "Батарея помітно зношена" : "Батарею варто замінити"
        let color = (h ?? 100) >= 80 ? C.hex(0x248A3D) : (h ?? 100) >= 60 ? C.hex(0xD9730D) : C.hex(0xD70015)
        var sub = h.map { "Максимальна ємність \(F.pct($0)) · " } ?? ""
        sub += "циклів: \(b.cycles) · заряд \(b.percent)%"
        return Hero(icon: "battery.100", color: color, title: title, sub: sub)
    }

    func cell(_ name: String, _ v: String, _ note: String, _ c: Color? = nil) -> some View {
        VStack(alignment: .leading, spacing: 3) {
            Stat(name, v, c)
            Text(verbatim: note).t(11, .regular, C.ink2).lineLimit(1).minimumScaleFactor(0.75)
        }
    }
    func power(_ b: BatteryInfo) -> (String, String) {
        if let w = b.into, b.charging { return ("+" + F.watt(w), "у батарею") }
        if b.plugged { return ("—", "від мережі") }
        return (F.watt(b.watts), "з батареї")
    }
    func left(_ b: BatteryInfo) -> some View {
        let h = b.health, p = power(b)
        let state = b.charging ? "заряджається" : b.plugged ? "від мережі" : "від батареї"
        let time = b.minutes.map { F.time(Double($0) * 60) }
        return VStack(spacing: 16) {
            Card("Стан") {
                HStack(alignment: .top, spacing: 12) {
                    cell("Макс. ємність", F.pct(h), b.fullMah > 0 && b.designMah > 0 ? "\(b.fullMah) з \(b.designMah) мА·год" : "від заводської", (h ?? 100) < 80 ? tint(h) : nil)
                    cell("Цикли", "\(b.cycles)", "повних циклів")
                    cell("Заряд", "\(b.percent)%", state)
                    cell("Зараз", p.0, p.1)
                }
                Text(verdict(h)).t(13, .regular, C.ink2).fixedSize(horizontal: false, vertical: true).padding(.top, 14)
            }
            Card {
                meter("Максимальна ємність", h, tint(h))
                meter("Заряд · " + state, Double(b.percent), b.percent <= 20 && !b.plugged ? C.red : C.green).padding(.top, 14)
                Line()
                HStack(spacing: 12) {
                    Stat(b.charging ? "До повного" : "Вистачить на", b.plugged && !b.charging ? "—" : time ?? "рахую")
                    Stat("Температура", F.deg(b.temp), (b.temp ?? 0) >= 40 ? C.orange : nil)
                }
            }
        }
    }
    func meter(_ name: String, _ v: Double?, _ c: Color) -> some View {
        VStack(spacing: 7) {
            HStack { Text(name).t(13); Spacer(); Text(F.pct(v)).t(13, .semibold, c) }
            Bar(value: (v ?? 0) / 100, color: c).frame(height: 8)
        }
    }
    func verdict(_ h: Double?) -> String {
        guard let h = h else { return "Максимальної ємності macOS поки не показує." }
        if h >= 95 { return "Тримає заряд як нова." }
        if h >= 80 { return "Тримає заряд трохи менше, ніж нова, і забезпечує звичайну роботу Mac." }
        if h >= 60 { return "Заряду вистачає помітно менше, ніж у нової. Коли це заважатиме, батарею можна замінити в сервісі." }
        return "Заряду вистачає ненадовго. Батарею варто замінити в сервісі."
    }

    // ── Графік ──
    func chart(_ b: BatteryInfo) -> some View {
        let days = e.bat, canDays = days.count > 1
        let cyc = !canDays || (byCycles ?? false)
        return Card("Як зношується батарея", "максимальна ємність з часом") {
            if canDays { Pick(items: [(false, "За днями"), (true, "Від нової")], sel: cyc) { byCycles = $0 }.frame(maxWidth: 260).padding(.bottom, 14) }
            if let h = b.health {
                if cyc { cyclesChart(h, b.cycles) } else { daysChart(days) }
                Text(cyc ? cyclesText(h, b.cycles, canDays) : daysText(days)).t(13, .regular, C.ink2).fixedSize(horizontal: false, vertical: true).padding(.top, 10)
            } else { Text("Графік з'явиться, щойно macOS покаже ємність батареї.").t(13, .regular, C.ink2) }
        }
    }
    func low(_ v: Double) -> Double { (min(v, 80) / 10).rounded(.down) * 10 }
    func plot(_ pts: [(Double, Double)], _ x: [String]) -> some View {
        let m = pts.map { $0.1 }.min() ?? 100
        return Chart(lines: [(pts, C.green)], lo: low(m), hi: 100, unit: "%", step: 10, x: x, dot: true).frame(height: 190)
    }
    func cyclesChart(_ h: Double, _ cycles: Int) -> some View {
        let n = Double(max(1, cycles))
        var pts: [(Double, Double)] = [(0, 100)]
        for p in e.bat where p.cycles > 0 && p.cycles < cycles { pts.append((Double(p.cycles) / n, min(100, p.health))) }
        pts.append((1, min(100, h)))
        return plot(pts, ["нова", "сьогодні, " + F.plural(cycles, "цикл", "цикли", "циклів")])
    }
    func daysChart(_ d: [BatPoint]) -> some View {
        let all = d.compactMap { p in F.date(p.day).map { ($0, min(100, p.health)) } }
        let a = all.first?.0 ?? Date(), z = all.last?.0 ?? Date(), span = max(1, z.timeIntervalSince(a))
        var x = [F.ua(a, "d MMM")]
        if span >= 2 * 86400 { x.append(F.ua(a.addingTimeInterval(span / 2), "d MMM")) }
        x.append(F.ua(z, "d MMM"))
        return plot(all.map { ($0.0.timeIntervalSince(a) / span, $0.1) }, x)
    }
    func cyclesText(_ h: Double, _ cycles: Int, _ canDays: Bool) -> String {
        var s = h >= 99.5 ? "Знос поки непомітний." : "За \(F.plural(cycles, "цикл", "цикли", "циклів")) ємність зменшилася зі 100% до \(F.pct(h))."
        if let l = Wear.cyclesLeft(h, cycles) { s += " Якщо так піде й далі, до 80% ще приблизно \(F.plural(l, "цикл", "цикли", "циклів"))." }
        if !canDays { s += " macOS не зберігає історії, тому лінія з'єднує нову батарею з сьогоднішньою. Програма записує ємність щодня, і графік за днями з'явиться завтра." }
        return s
    }
    func daysText(_ d: [BatPoint]) -> String {
        guard let f = d.first, let l = d.last, let day = F.date(f.day) else { return "" }
        var s = ""
        if Prefs.d.string(forKey: "BatReplaced") == f.day { s += "Схоже, батарею замінили, тож графік показує лише нову. " }
        let from = F.ua(day, "d MMMM yyyy")
        s += F.pct(f.health) == F.pct(l.health) ? "З \(from) ємність не змінилася: \(F.pct(l.health))." : "З \(from) ємність змінилася з \(F.pct(f.health)) до \(F.pct(l.health))."
        guard let y = Wear.perYear(d) else { return s + " Швидкість зносу за рік покажу, коли назбирається місяць даних." }
        if y < 0.5 { return s + " Батарея майже не зношується." }
        s += " Втрачає приблизно \(F.n(y, 1))% за рік"
        if l.health > 80 { let r = (l.health - 80) / y; s += r < 1 ? ", до 80% лишилося менше року." : ", до 80% ще приблизно \(F.n(r, 1)) року." } else { s += "." }
        return y >= 8 ? s + " Це швидко: не тримай Mac постійно на 100% і в спеці." : s
    }
}
