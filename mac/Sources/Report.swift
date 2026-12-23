// Тихий ПК для Mac — звіт однією картинкою. Завжди світлий, щоб добре читався в чаті й на папері.
// Серійний номер, ім'я користувача та IP-адреса сюди не потрапляють.
import AppKit
import SwiftUI

struct ReportData {
    typealias Line = (name: String, value: String, tone: Tone)
    enum Tone { case plain, good, warn, bad }
    var model = "", when = Date()
    var system: [Line] = [], now: [Line] = [], battery: [Line] = [], disks: [Line] = [], safety: [Line] = [], apps: [Line] = []
    var issues: [String] = []
    var tiles: [(icon: String, name: String, value: String, note: String, part: Double, color: UInt32)] = []

    /// Збирає дані пару секунд, викликати у фоні.
    static func collect(_ e: Engine, _ s: Snapshot, _ mode: String, _ procs: [Proc], _ watts: (Double, Bool), _ cooling: (load: Double?, idle: Double?, days: Int)) -> ReportData {
        var r = ReportData()
        func prof(_ t: String) -> [[String: Any]] {
            if App.demo { return [] }
            let o = run("/usr/sbin/system_profiler", [t, "-json"], timeout: 30).out
            return ((try? JSONSerialization.jsonObject(with: Data(o.utf8))) as? [String: Any])?[t] as? [[String: Any]] ?? []
        }
        let hw = prof("SPHardwareDataType").first ?? [:], gpu = prof("SPDisplaysDataType")
        r.model = (hw["machine_name"] as? String) ?? (App.demo ? "MacBook Air" : Machine.laptop ? "MacBook" : "Mac")
        let build = App.demo ? "26A5000" : Machine.sys("kern.osversion")
        r.system.append(("macOS", Machine.os.replacingOccurrences(of: "macOS ", with: "") + (build.isEmpty ? "" : " (збірка \(build))"), .plain))
        r.system.append(("Модель", "\(r.model) · \(Machine.model)", .plain))
        var chip = Machine.chip.trimmingCharacters(in: .whitespaces) + " · " + F.plural(ProcessInfo.processInfo.processorCount, "ядро", "ядра", "ядер")
        let p = (hw["number_processors"] as? String ?? "").replacingOccurrences(of: "proc ", with: "").split(separator: ":").compactMap { Int($0) }
        if p.count >= 3, p[1] > 0, p[2] > 0 { chip += " (\(p[1]) швидкі й \(p[2]) ощадні)" }
        r.system.append(("Процесор", chip, .plain))
        for g in gpu {
            let n = (g["sppci_model"] as? String) ?? (g["_name"] as? String) ?? "", c = (g["sppci_cores"] as? String).flatMap { Int($0) }
            if !n.isEmpty { r.system.append(("Відеокарта", n + (c.map { " · " + F.plural($0, "ядро", "ядра", "ядер") } ?? ""), .plain)) }
        }
        if App.demo { r.system.append(("Відеокарта", "Apple M2 · 8 ядер", .plain)) }
        r.system.append(("Пам'ять", "\(Int((s.memTotal / 1073741824).rounded())) ГБ", .plain))
        for g in gpu { for d in (g["spdisplays_ndrvs"] as? [[String: Any]]) ?? [] {
            let px = ((d["_spdisplays_pixels"] as? String) ?? (d["spdisplays_pixelresolution"] as? String) ?? "").replacingOccurrences(of: " x ", with: "×")
            if !px.isEmpty { r.system.append(("Екран", px, .plain)) }
        } }
        var bt = timeval(), len = MemoryLayout<timeval>.stride
        if sysctlbyname("kern.boottime", &bt, &len, nil, 0) == 0, bt.tv_sec > 0 {
            let up = Date().timeIntervalSince1970 - Double(bt.tv_sec), d = Int(up / 86400)
            r.system.append(("Без перезавантаження", (d > 0 ? F.plural(d, "день", "дні", "днів") + " " : "") + F.time(up.truncatingRemainder(dividingBy: 86400)), .plain))
        }

        let hotTone: Tone = (s.hot ?? 0) >= 98 ? .bad : (s.hot ?? 0) >= 85 ? .warn : .plain
        if s.cpuTemp != nil { r.now.append(("Температура процесора", F.deg(s.cpuTemp), hotTone)) }
        if s.gpuTemp != nil { r.now.append(("Температура відеоядер", F.deg(s.gpuTemp), .plain)) }
        r.now.append(("Навантаження процесора", F.pct(s.cpu), .plain))
        if s.gpu != nil { r.now.append(("Навантаження відеоядер", F.pct(s.gpu), .plain)) }
        r.now.append(("Споживання", (watts.1 ? "" : "≈ ") + F.watt(watts.0), .plain))
        if !s.fans.isEmpty { r.now.append(("Вентилятор", s.fans.map { $0 < 1 ? "стоїть" : "\(Int($0)) об/хв" }.joined(separator: ", "), .plain)) }
        r.now.append(("Зайнято пам'яті", "\(F.n(s.memUsed / 1073741824, 1)) з \(Int((s.memTotal / 1073741824).rounded())) ГБ", s.memUsed / s.memTotal > 0.9 ? .warn : .plain))
        r.now.append(("Файл підкачки", F.bytes(s.swap), .plain))
        r.now.append(("Режим", mode, .plain))
        if let l = cooling.load { r.now.append(("Охолодження", l >= 7 ? "+\(Int(l.rounded()))° · час почистити" : "пилу не видно", l >= 7 ? .bad : .good)); if l >= 7 { r.issues.append("Охолодження погіршилось") } }

        if let b = s.battery {
            r.battery.append(("Заряд", "\(b.percent)% · " + (b.plugged && b.percent >= 100 ? "заряджено" : b.charging ? "заряджається" : b.plugged ? "від мережі" : "від батареї"), .plain))
            if let h = b.health { r.battery.append(("Максимальна ємність", F.pct(h), h >= 80 ? .good : .warn)); if h < 80 { r.issues.append("Батарея зношена") } }
            r.battery.append(("Цикли заряджання", "\(b.cycles)", .plain))
            if let t = b.temp { r.battery.append(("Температура батареї", F.deg(t), .plain)) }
        }
        for d in Disks.list() {
            let bad = d.status == "Failing"
            r.disks.append((d.name, "\(d.ssd ? "SSD" : "жорсткий диск") · \(F.bytes(d.size)) · \(bad ? "потребує уваги" : d.status == "Verified" ? "справний" : "стан невідомий")", bad ? .bad : d.status == "Verified" ? .good : .plain))
            if bad { r.issues.append("Диск потребує уваги") }
        }
        r.disks.append(("Вільно", "\(F.bytes(s.free)) з \(F.bytes(s.total))", s.free < 15e9 ? .warn : .plain))
        if s.free < 15e9 { r.issues.append("Мало місця на диску") }

        for c in Guard.checks() { r.safety.append((c.title, c.value.lowercased(), c.ok == true ? .good : c.ok == false ? .warn : .plain)); if c.ok == false { r.issues.append("\(c.title) вимкнено") } }
        let cr = Crashes.scan()
        r.safety.append(("Аварійні перезавантаження за 90 днів", cr.panics.isEmpty ? "немає" : "\(cr.panics.count)", cr.panics.isEmpty ? .good : .warn))
        let n = cr.apps.reduce(0) { $0 + $1.count }
        r.safety.append(("Вильоти програм за 30 днів", n == 0 ? "немає" : "\(n) (найчастіше \(cr.apps[0].app))", n == 0 ? .good : .plain))
        if !cr.panics.isEmpty { r.issues.append("Mac аварійно перезавантажувався") }

        r.apps = AppRow.group(procs).sorted { $0.mem > $1.mem }.prefix(5).map { ($0.name, "\(F.bytes($0.mem)) · \(F.n($0.cpu, 1))%", .plain) }

        let disk = (s.total - s.free) / s.total, mem = s.memUsed / s.memTotal
        r.tiles = [("thermometer", "Температура", F.deg(s.hot), (s.hot ?? 0) < 80 ? "спокійна" : "висока", (s.hot ?? 0) / 105, 0xE8590C), ("memorychip", "Пам'ять", F.pct(mem * 100), "зайнято", mem, 0x248A3D), ("internaldrive.fill", "Диск", F.pct(disk * 100), "заповнений", disk, 0x0071E3)]
        if let b = s.battery { r.tiles.append(("battery.100", "Батарея", F.pct(b.health ?? Double(b.percent)), b.health == nil ? "заряд" : "ємність", (b.health ?? Double(b.percent)) / 100, 0x7B5CFF)) }
        else { r.tiles.append(("cpu", "Процесор", F.pct(s.cpu), "зайнятий", s.cpu / 100, 0x7B5CFF)) }
        return r
    }
}

struct ReportView: View {
    var d: ReportData
    let ink = C.hex(0x1D1D1F), ink2 = C.hex(0x6E6E73), line = C.hex(0x000000, 0.08)
    func tone(_ t: ReportData.Tone) -> Color { switch t { case .plain: return ink; case .good: return C.hex(0x248A3D); case .warn: return C.hex(0xB25000); case .bad: return C.hex(0xD70015) } }

    var body: some View {
        VStack(alignment: .leading, spacing: 20) {
            head
            HStack(spacing: 12) { ForEach(0..<d.tiles.count, id: \.self) { tile(d.tiles[$0]) } }
            table("Система", "desktopcomputer", d.system)
            table("Зараз", "gauge", d.now)
            if !d.battery.isEmpty { table("Батарея", "battery.100", d.battery) }
            table("Диски", "internaldrive", d.disks)
            table("Захист і стабільність", "checkmark.shield", d.safety)
            table("Найбільше пам'яті беруть", "square.grid.2x2", d.apps)
            HStack { Text("Зроблено програмою «Тихий ПК» \(App.version)"); Spacer(); Text("dimonchikk.github.io/TyhyiPK") }.font(.system(size: 11)).foregroundColor(ink2)
        }.padding(28).frame(width: 720).background(C.hex(0xF2F2F6))
    }
    var head: some View {
        let ok = d.issues.isEmpty
        return HStack(spacing: 16) {
            FanShape().fill(Color.white).padding(11).frame(width: 60, height: 60).background(RoundedRectangle(cornerRadius: 16, style: .continuous).fill(Color.white.opacity(0.2)))
            VStack(alignment: .leading, spacing: 4) {
                Text("Звіт про Mac").font(.system(size: 26, weight: .bold)).foregroundColor(.white)
                Text("\(d.model) · \(F.ua(d.when, "d MMMM yyyy, HH:mm"))").font(.system(size: 13, weight: .medium)).foregroundColor(Color.white.opacity(0.92))
            }
            Spacer(minLength: 10)
            VStack(alignment: .trailing, spacing: 3) {
                HStack(spacing: 6) { Image(systemName: ok ? "checkmark.circle.fill" : "exclamationmark.triangle.fill"); Text(ok ? "Усе гаразд" : "Є на що глянути") }
                    .font(.system(size: 13, weight: .semibold)).foregroundColor(ok ? C.hex(0x1B6E30) : C.hex(0x9A4400)).padding(.horizontal, 12).padding(.vertical, 7).background(Capsule().fill(Color.white))
                if !ok { Text(d.issues.prefix(2).joined(separator: "\n")).font(.system(size: 11, weight: .medium)).foregroundColor(.white).multilineTextAlignment(.trailing).fixedSize(horizontal: false, vertical: true) }
            }.frame(maxWidth: 230, alignment: .trailing)
        }.padding(20).background(RoundedRectangle(cornerRadius: 20, style: .continuous).fill(LinearGradient(gradient: Gradient(colors: [C.hex(0x0A6FE0), C.hex(0x5B3FD6)]), startPoint: .topLeading, endPoint: .bottomTrailing)))
    }
    func tile(_ t: (icon: String, name: String, value: String, note: String, part: Double, color: UInt32)) -> some View {
        let c = C.hex(t.color)
        return VStack(alignment: .leading, spacing: 5) {
            HStack(spacing: 6) { Image(systemName: t.icon).font(.system(size: 12, weight: .semibold)).foregroundColor(c); Text(t.name).font(.system(size: 12, weight: .medium)).foregroundColor(ink2) }
            HStack(alignment: .firstTextBaseline, spacing: 5) { Text(t.value).font(.system(size: 24, weight: .bold)).foregroundColor(ink); Text(t.note).font(.system(size: 11)).foregroundColor(ink2) }
            GeometryReader { g in ZStack(alignment: .leading) { Capsule().fill(C.hex(0xE8E8ED)); Capsule().fill(c).frame(width: max(5, g.size.width * CGFloat(min(1, max(0, t.part))))) } }.frame(height: 5)
        }.padding(14).frame(maxWidth: .infinity, alignment: .leading).background(box)
    }
    var box: some View { RoundedRectangle(cornerRadius: 14, style: .continuous).fill(Color.white).overlay(RoundedRectangle(cornerRadius: 14, style: .continuous).strokeBorder(line, lineWidth: 1)) }
    @ViewBuilder func table(_ title: String, _ icon: String, _ l: [ReportData.Line]) -> some View {
        if !l.isEmpty {
            VStack(alignment: .leading, spacing: 8) {
                HStack(spacing: 7) { Image(systemName: icon).font(.system(size: 13, weight: .semibold)).foregroundColor(C.hex(0x0071E3)); Text(title).font(.system(size: 15, weight: .semibold)).foregroundColor(ink) }.padding(.leading, 4)
                VStack(spacing: 0) {
                    ForEach(0..<l.count, id: \.self) { i in
                        if i > 0 { Rectangle().fill(line).frame(height: 1) }
                        HStack(alignment: .firstTextBaseline, spacing: 12) {
                            Text(l[i].name).font(.system(size: 13)).foregroundColor(ink2).frame(width: 250, alignment: .leading).fixedSize(horizontal: false, vertical: true)
                            Text(l[i].value).font(.system(size: 13, weight: .semibold)).foregroundColor(tone(l[i].tone)).fixedSize(horizontal: false, vertical: true)
                            Spacer(minLength: 0)
                        }.padding(.vertical, 8)
                    }
                }.padding(.horizontal, 16).padding(.vertical, 4).background(box)
            }
        }
    }

    /// Картинка у подвійній чіткості.
    static func render(_ d: ReportData) -> NSBitmapImageRep? {
        let v = NSHostingView(rootView: ReportView(d: d))
        v.appearance = NSAppearance(named: .aqua)
        v.frame = CGRect(origin: .zero, size: v.fittingSize)
        v.layoutSubtreeIfNeeded()
        let s = v.bounds.size
        guard s.width > 0, let r = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: Int(s.width * 2), pixelsHigh: Int(s.height * 2), bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0) else { return nil }
        r.size = s
        v.cacheDisplay(in: v.bounds, to: r)
        return r
    }
}

struct ReportPage: View {
    @EnvironmentObject var e: Engine
    @State private var img: NSImage?
    @State private var file: URL?
    @State private var msg = "Одна картинка про твій Mac: зручно скинути, коли просиш допомоги."
    @State private var busy = false
    var body: some View {
        VStack(spacing: 16) {
            Hero(icon: "doc.richtext", color: C.hex(0x0071E3), title: busy ? "Збираю дані…" : img == nil ? "Звіт ще не зроблено" : "Звіт готовий", sub: msg)
            HStack(spacing: 8) {
                Btn(img == nil ? "Зробити звіт" : "Оновити звіт", main: true, off: busy) { make() }
                Btn("Скопіювати", off: img == nil) { copy() }
                Btn("Показати файл", off: file == nil) { if let f = file { NSWorkspace.shared.activateFileViewerSelecting([f]) } }
                Spacer()
            }
            Text("Ім'я користувача, серійний номер і IP-адреса у звіт не потрапляють.").t(12, .regular, C.ink2).frame(maxWidth: .infinity, alignment: .leading)
            if let i = img { Image(nsImage: i).resizable().scaledToFit().frame(maxWidth: 720).clipShape(RoundedRectangle(cornerRadius: 14, style: .continuous)).shadow(color: Color.black.opacity(0.18), radius: 14, y: 5) }
        }
    }
    func copy() { if let i = img { NSPasteboard.general.clearContents(); NSPasteboard.general.writeObjects([i]); msg = "Скопійовано, встав у чат (⌘V)." } }
    func make() {
        busy = true
        let s = e.s, m = e.eco ? "Еко" : e.ai ? "ШІ" : e.mode.title, p = e.procs, w = e.watts(e.s), c = e.cooling
        bg {
            let d = ReportData.collect(e, s, m, p, w, c)
            ui {
                busy = false
                guard let r = ReportView.render(d) else { msg = "Не вдалося намалювати звіт."; return }
                let i = NSImage(size: r.size); i.addRepresentation(r); img = i
                let u = App.home.appendingPathComponent("Desktop/Тихий ПК — звіт \(F.ua(Date(), "yyyy-MM-dd HH-mm")).png")
                let saved = (try? r.representation(using: .png, properties: [:])?.write(to: u)) != nil
                file = saved ? u : nil
                copy()
                msg = saved ? "Збережено на робочий стіл і скопійовано, встав у чат (⌘V)." : "Скопійовано, встав у чат (⌘V). Зберегти файл не вдалося."
            }
        }
    }
}
