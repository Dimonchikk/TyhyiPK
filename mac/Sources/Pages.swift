// Тихий ПК для Mac — сторінки: огляд, помічник, датчики, програми, ігри, автоматика, енергія.
import AppKit
import SwiftUI

// ── Огляд ──
struct AuthCard: View {
    @EnvironmentObject var e: Engine
    var body: some View {
        if let t = e.modeError { Text(t).t(13, .regular, C.orange).frame(maxWidth: .infinity, alignment: .leading) }
        if e.needAuth {
            Card {
                Text("Дозволь перемикати режими").t(15, .semibold)
                Text("macOS дозволяє міняти режим живлення лише адміністратору. Введи пароль один раз у вікні macOS, і далі «Тихий ПК» перемикатиме режим сам. Дозвіл діє тільки на цю дію, прибрати його можна в «Параметрах».")
                    .t(13, .regular, C.ink2).fixedSize(horizontal: false, vertical: true).padding(.top, 4)
                HStack { Btn("Надати дозвіл", main: true) { e.authorize() }; Btn("Не зараз") { e.needAuth = false; e.pick(e.mode) } }.padding(.top, 12)
            }
        }
    }
}

struct HomePage: View {
    @EnvironmentObject var e: Engine
    @EnvironmentObject var nav: Nav
    @State private var checks: [Check] = []
    @State private var disks: [DiskInfo] = []
    var issues: [String] {
        var r: [String] = []
        if let t = e.s.hot, t >= Prefs.num("HeatLimit", 98) { r.append("Mac перегрівається") }
        if e.s.free < 15e9, e.s.total > 1000 { r.append("на диску лишилось \(F.bytes(e.s.free))") }
        if checks.contains(where: { $0.ok == false }) { r.append("частину захисту macOS вимкнено") }
        if disks.contains(where: { $0.status == "Failing" }) { r.append("диск потребує уваги, збережи важливі файли") }
        if let b = e.s.battery, !b.plugged, b.percent <= 10 { r.append("батарея майже сіла, підключи зарядку") }
        if let l = e.cooling.load, l >= 7 { r.append("час почистити Mac від пилу") }
        return r
    }
    var body: some View {
        VStack(spacing: 16) {
            hero
            AuthCard()
            modes
            numbers
            Cols { TempCard(height: 206); state }
        }.onAppear { if checks.isEmpty { bg { let c = Guard.checks(), d = Disks.list(); ui { checks = c; disks = d } } } }
    }
    var hero: Hero {
        let w = e.watts(e.s), l = issues
        if l.isEmpty { return Hero(icon: "checkmark", color: C.hex(0x248A3D), title: "Усе гаразд", sub: "Температури спокійні. Зараз Mac бере \(w.1 ? "" : "≈ ")\(F.watt(w.0)).") }
        let t = l.joined(separator: "; ")
        return Hero(icon: "exclamationmark", color: C.hex(0xD9730D), title: "Потрібна увага", sub: String(t.prefix(1)).uppercased() + String(t.dropFirst()) + ".")
    }
    static func tint(_ m: Mode) -> Color {
        switch m {
        case .veryQuiet: return C.hex(0x0071E3)
        case .quiet: return C.hex(0x248A3D)
        case .normal: return C.hex(0x6E6E73)
        case .power: return C.hex(0xC93400)
        }
    }
    var modeNote: String {
        if e.eco { return "«Еко»: найменше споживання, датчики читаються рідше. Для днів без світла." }
        if e.ai { return "«ШІ»: повна потужність, Mac не засинає, поки працює модель." }
        return e.mode.note
    }
    var modes: some View {
        Card("Режим", e.autoReason.map { "автоматика: \($0)" }) {
            HStack(alignment: .top, spacing: 10) {
                ForEach(Mode.allCases.filter { $0 != .power || Quiet.high }) { m in
                    tile(HomePage.icon(m), m.title, HomePage.short(m), HomePage.tint(m), !e.eco && !e.ai && e.mode == m) { e.pick(m) }
                }
                tile("leaf.fill", "Еко", "Коли немає світла", C.hex(0x1E8E5A), e.eco) { e.toggleEco() }
                tile("sparkles", "ШІ", "Для локальних моделей", C.hex(0x7B5CFF), e.ai) { e.toggleAI() }
            }.fixedSize(horizontal: false, vertical: true)
            Text(modeNote).t(13, .regular, C.ink2).fixedSize(horizontal: false, vertical: true).padding(.top, 12)
        }
    }
    static func icon(_ m: Mode) -> String {
        switch m {
        case .veryQuiet: return "moon.zzz.fill"
        case .quiet: return "speaker.wave.1.fill"
        case .normal: return "speedometer"
        case .power: return "hare.fill"
        }
    }
    static func short(_ m: Mode) -> String {
        switch m {
        case .veryQuiet: return "Найменше шуму"
        case .quiet: return "Тихіше й холодніше"
        case .normal: return "Як задумано в macOS"
        case .power: return "Усе на повну"
        }
    }
    func tile(_ icon: String, _ title: String, _ sub: String, _ c: Color, _ on: Bool, _ act: @escaping () -> Void) -> some View {
        Button(action: act) {
            VStack(alignment: .leading, spacing: 3) {
                HStack {
                    Image(systemName: icon).font(.system(size: 14, weight: .semibold)).foregroundColor(on ? c : .white).frame(width: 32, height: 32)
                        .background(RoundedRectangle(cornerRadius: 9, style: .continuous).fill(on ? Color.white : c))
                    Spacer(minLength: 0)
                    if on { Image(systemName: "checkmark.circle.fill").font(.system(size: 16)).foregroundColor(.white) }
                }.padding(.bottom, 8)
                Text(title).t(14, .semibold, on ? .white : nil).lineLimit(1).minimumScaleFactor(0.8)
                Text(sub).t(12, .regular, on ? Color.white.opacity(0.9) : C.ink2).multilineTextAlignment(.leading).fixedSize(horizontal: false, vertical: true)
            }.padding(12).frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
                .background(RoundedRectangle(cornerRadius: 12, style: .continuous).fill(on ? c : C.field)).contentShape(Rectangle())
        }.buttonStyle(PlainButtonStyle()).accessibilityLabel(Text(title + (on ? ", увімкнено" : "")))
    }

    struct Num { var icon: String, color: Color, name: String, value: String, part: Double?, note: String }
    var nums: [Num] {
        let mem = e.s.memUsed / e.s.memTotal, disk = (e.s.total - e.s.free) / e.s.total
        let last: Num = e.s.fan.map { Num(icon: "wind", color: C.hex(0x1E8E8E), name: "Вентилятор", value: $0 < 1 ? "стоїть" : "\(Int($0))", part: nil, note: "обертів за хвилину") }
            ?? Num(icon: "internaldrive.fill", color: C.hex(0x5F6B7A), name: "Диск", value: F.bytes(e.s.free), part: disk, note: "вільно, заповнений на \(F.pct(disk * 100))")
        return [
            Num(icon: "thermometer", color: C.hex(0xE8590C), name: "Температура", value: F.deg(e.s.hot), part: e.s.hot.map { $0 / 105 }, note: "найгарячіше місце"),
            Num(icon: "cpu", color: C.hex(0x0071E3), name: "Процесор", value: F.pct(e.s.cpu), part: e.s.cpu / 100, note: "зайнятий зараз"),
            Num(icon: "display", color: C.hex(0x7B5CFF), name: "Відеоядра", value: F.pct(e.s.gpu), part: (e.s.gpu ?? 0) / 100, note: "зайняті зараз"),
            Num(icon: "memorychip", color: C.hex(0x248A3D), name: "Пам'ять", value: F.ram(e.s.memUsed), part: mem, note: "із \(Int(e.s.memTotal / 1073741824)) ГБ, це \(F.pct(mem * 100))"),
            Num(icon: "bolt.fill", color: C.hex(0xC98A00), name: "Споживання", value: F.watt(e.watts(e.s).0), part: nil, note: "бере весь Mac"), last]
    }
    var numbers: some View {
        let l = nums, n = nav.wide ? 6 : 3
        return VStack(alignment: .leading, spacing: 8) {
            HStack(alignment: .firstTextBaseline, spacing: 8) { Text("Показники").t(15, .semibold); Text(Machine.chip).t(12, .regular, C.ink2) }.padding(.horizontal, 4)
            VStack(spacing: 12) { ForEach(0..<(l.count / n), id: \.self) { r in
                HStack(spacing: 12) { ForEach(0..<n, id: \.self) { c in num(l[r * n + c]) } }.fixedSize(horizontal: false, vertical: true)
            } }.id(n)
        }
    }
    func num(_ x: Num) -> some View {
        VStack(alignment: .leading, spacing: 4) {
            HStack(spacing: 7) { Image(systemName: x.icon).font(.system(size: 12, weight: .semibold)).foregroundColor(x.color).frame(width: 16); Text(x.name).t(12, .medium, C.ink2).lineLimit(1) }
            Text(x.value).t(24, .bold).lineLimit(1).minimumScaleFactor(0.6)
            Text(x.note).t(11, .regular, C.ink2).fixedSize(horizontal: false, vertical: true)
            Spacer(minLength: 4)
            if let p = x.part { Bar(value: p, color: x.color).frame(height: 5) }
        }.padding(14).frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading).background(Plate())
    }

    var state: some View {
        let safe = checks.isEmpty ? "перевіряю…" : checks.contains { $0.ok == false } ? "Перевір" : "Гаразд"
        let cool: String = e.cooling.load.map { $0 >= 7 ? "Почисти" : "пилу не видно" } ?? "збираю дані"
        let k = e.days[F.day(Date())]?.kwh ?? 0
        let bat: String? = e.s.battery.map { b in "\(b.percent)% · " + (b.plugged && b.percent >= 100 ? "заряджено" : b.charging ? "заряджається" : b.plugged ? "від мережі" : "від батареї") }
        return Card("Стан Mac", "натисни, щоб побачити більше") {
            line("checkmark.shield.fill", C.hex(0x248A3D), "Захист", safe, 7, 0)
            if let b = bat { line("battery.100", C.hex(0x30A14E), "Батарея", b, 2, 1) }
            line("internaldrive.fill", C.hex(0x5F6B7A), "Диск", "вільно \(F.bytes(e.s.free)) з \(F.bytes(e.s.total))", 8, 0)
            line("wind", C.hex(0x1E8E8E), "Охолодження", cool, 2, 3)
            line("bolt.fill", C.hex(0xC98A00), "Сьогодні", "\(F.energy(k)) · \(F.n(k * e.tariff, 2)) ₴", 6, 0)
        }
    }
    func line(_ icon: String, _ c: Color, _ name: String, _ value: String, _ a: Int, _ b: Int) -> some View {
        Button(action: { nav.go(a, b) }) {
            HStack(spacing: 11) {
                Image(systemName: icon).font(.system(size: 13, weight: .semibold)).foregroundColor(.white).frame(width: 30, height: 30).background(RoundedRectangle(cornerRadius: 8, style: .continuous).fill(c))
                Text(name).t(13, .semibold); Spacer(minLength: 8)
                Text(value).t(13, .regular, C.ink2).lineLimit(1).minimumScaleFactor(0.8)
                Image(systemName: "chevron.right").font(.system(size: 10, weight: .bold)).foregroundColor(C.ink2)
            }.padding(.vertical, 7).contentShape(Rectangle())
        }.buttonStyle(PlainButtonStyle())
    }
}

struct TestPage: View {
    @EnvironmentObject var e: Engine
    @ObservedObject var t = Stores.test
    var body: some View {
        VStack(spacing: 16) {
            if let n = t.normal, let q = t.quiet {
                let d = (n.temp ?? 0) - (q.temp ?? 0)
                Hero(icon: "gauge", color: C.hex(0x248A3D), title: d >= 1 ? "«Тихий» холодніший на \(Int(d.rounded()))°" : "Різниці в температурі майже немає", sub: "Швидкість у «Тихому» — \(Int(100 * q.speed / max(1, n.speed)))% від звичайної.")
            } else { Hero(icon: "gauge", color: C.hex(0x0071E3), title: t.step ?? "Тест ще не проводився", sub: t.step == nil ? "Дізнайся, наскільки «Тихий» режим холодніший саме на твоєму Mac." : "Не запускай важких програм, поки йде тест.", progress: t.step == nil ? nil : t.progress) }
            Card {
                Text("Процесор двічі по хвилині працює на повну: у «Звичайному» і «Тихому» режимі, з паузою між ними. Програма порівнює температуру, споживання і швидкість.").t(13, .regular, C.ink2).fixedSize(horizontal: false, vertical: true)
                if let x = t.error { Text(x).t(13, .regular, C.orange).padding(.top, 8) }
                Btn("Почати тест", main: true, off: t.step != nil) { t.start(e) }.padding(.top, 12)
            }
            if let n = t.normal { Card("Звичайний") { row(n, n) } }
            if let q = t.quiet, let n = t.normal { Card("Тихий") { row(q, n) } }
        }
    }
    func row(_ r: ModeTest.R, _ base: ModeTest.R) -> some View { Stats([Stat("Температура", F.deg(r.temp)), Stat("Споживання", F.watt(r.watts)), Stat("Швидкість", "\(Int(100 * r.speed / max(1, base.speed)))%")]) }
}

struct ReportCard: View {
    var e: Engine, disks: [DiskInfo], checks: [Check]
    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            HStack { Logo(size: 40); VStack(alignment: .leading) { Text("Звіт про Mac").t(20, .bold); Text(F.ua(Date(), "d MMMM yyyy, HH:mm")).t(12, .regular, C.ink2) }; Spacer() }
            Card("Характеристики") { Row("Модель") { Text(Machine.model).t() }; Row("Чип") { Text(Machine.chip).t() }; Row("Пам'ять") { Text(F.ram(e.s.memTotal)).t() }; Row("Система") { Text(Machine.os).t() } }
            Card("Зараз") {
                Stats([Stat("Процесор", F.deg(e.s.cpuTemp)), Stat("Навантаження", F.pct(e.s.cpu)), Stat("Споживання", F.watt(e.watts(e.s).0)), Stat("Пам'ять", F.ram(e.s.memUsed))])
            }
            Card("Стан") {
                if let b = e.s.battery { Row("Батарея") { Text("\(F.pct(b.health)) ємності · \(F.plural(b.cycles, "цикл", "цикли", "циклів"))").t() } }
                ForEach(disks) { d in Row(d.name) { Text(d.status == "Verified" ? "справний" : d.status == "Failing" ? "потребує уваги" : "стан невідомий").t() } }
                Row("Вільно на диску") { Text("\(F.bytes(e.s.free)) з \(F.bytes(e.s.total))").t() }
                Row("Захист macOS") { Text(checks.contains { $0.ok == false } ? "увімкнено не все" : "увімкнено").t() }
            }
            Card("Найважчі програми зараз") { ForEach(AppRow.group(e.procs).sorted { $0.cpu > $1.cpu }.prefix(5)) { a in Row(a.name) { Text("\(Int(a.cpu))% · \(F.bytes(a.mem))").t() } } }
            Text("Тихий ПК \(App.version) для Mac").t(11, .regular, C.ink2)
        }.padding(24).frame(width: 560).background(Theme.shared.look == .light ? C.hex(0xF5F5F7) : C.hex(0x161617))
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
            Hero(icon: "doc.richtext", color: C.hex(0x0071E3), title: img == nil ? "Звіт ще не зроблено" : "Звіт готовий", sub: msg)
            HStack(spacing: 8) {
                Btn("Зробити звіт", main: true, off: busy) { make() }
                Btn("Скопіювати", off: img == nil) { copy() }
                Btn("Показати файл", off: file == nil) { if let f = file { NSWorkspace.shared.activateFileViewerSelecting([f]) } }
                Spacer()
            }
            Text("Ім'я користувача, серійний номер і IP-адреса у звіт не потрапляють.").t(12, .regular, C.ink2).frame(maxWidth: .infinity, alignment: .leading)
            if let i = img { Image(nsImage: i).resizable().scaledToFit().frame(maxWidth: 560).cornerRadius(12) }
        }
    }
    func copy() { if let i = img { NSPasteboard.general.clearContents(); NSPasteboard.general.writeObjects([i]); msg = "Скопійовано, встав у чат (⌘V)." } }
    func make() {
        busy = true
        bg { let d = Disks.list(), c = Guard.checks()
            ui {
                busy = false
                let v = NSHostingView(rootView: ReportCard(e: e, disks: d, checks: c).environmentObject(Nav()))
                v.frame = CGRect(origin: .zero, size: v.fittingSize)
                v.appearance = NSAppearance(named: Theme.shared.look == .light ? .aqua : .darkAqua)
                v.layoutSubtreeIfNeeded()
                guard let r = v.bitmapImageRepForCachingDisplay(in: v.bounds) else { return }
                v.cacheDisplay(in: v.bounds, to: r)
                let i = NSImage(size: v.bounds.size); i.addRepresentation(r); img = i
                let u = FileManager.default.homeDirectoryForCurrentUser.appendingPathComponent("Desktop/Звіт Тихий ПК \(F.ua(Date(), "yyyy-MM-dd HH-mm")).png")
                let saved = (try? r.representation(using: .png, properties: [:])?.write(to: u)) != nil
                file = saved ? u : nil
                copy()
                msg = saved ? "Збережено на робочий стіл і скопійовано, встав у чат (⌘V)." : "Скопійовано, встав у чат (⌘V). Зберегти файл не вдалося."
            } }
    }
}

// ── Помічник ──
struct Msg: Identifiable { let id = UUID(); var me: Bool, text: String, acts: [(String, () -> Void)] = [] }
final class Helper: ObservableObject {
    @Published var log: [Msg] = []
    @Published var typing = false
    func ask(_ q: String, _ e: Engine, _ nav: Nav) {
        let t = q.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !t.isEmpty, !typing else { return }
        log.append(Msg(me: true, text: t)); typing = true
        bg {
            let ps = Proc.list(), c = Guard.checks(), cr = Crashes.scan()
            ui { e.procs = ps; self.typing = false; self.log.append(self.answer(t, e, nav, c, cr)) }
        }
    }
    private func answer(_ raw: String, _ e: Engine, _ nav: Nav, _ checks: [Check], _ cr: (panics: [Date], apps: [Crash])) -> Msg {
        let q = " " + raw.lowercased().replacingOccurrences(of: "’", with: "'") + " "
        func has(_ k: String...) -> Bool { k.contains { q.contains($0) } }
        func go(_ t: String, _ a: Int, _ b: Int) -> (String, () -> Void) { (t, { nav.go(a, b) }) }
        let quiet: (String, () -> Void) = ("Увімкнути «Тихий»", { e.pick(.quiet) })
        let apps = AppRow.group(e.procs), top = apps.max { $0.cpu < $1.cpu }, mem = apps.max { $0.mem < $1.mem }
        let topS = top.map { "Найбільше процесор вантажить \($0.name): \(Int($0.cpu))% одного ядра." } ?? ""
        let hot = e.s.hot
        if has("шум", "гуч", "гуде", "вентил", "кулер") {
            if Machine.laptop && e.s.fans.isEmpty { return Msg(me: false, text: "Датчика вентилятора я тут не бачу. Якщо це MacBook Air на чипі M, вентилятора в ньому немає зовсім, і шуміти може лише щось поруч.\n\n\(topS)", acts: [go("Програми", 3, 0)]) }
            return Msg(me: false, text: "Вентилятор зараз: \(e.s.fan.map { "\(Int($0)) об/хв" } ?? "невідомо"), процесор \(F.deg(e.s.cpuTemp)). \(topS)\n\nУвімкни «Тихий» режим або закрий важку програму.", acts: [quiet, go("Програми", 3, 0)])
        }
        if has("гріє", "грієт", "гаряч", "темпер", "перегр", "градус") {
            guard let h = hot else { return Msg(me: false, text: "Датчиків температури на цьому Mac я не бачу. \(topS)", acts: [quiet]) }
            return Msg(me: false, text: "Зараз \(Int(h))°. \(h < 70 ? "Це спокійна температура." : h < 95 ? "Тепло, але під навантаженням так буває." : "Це багато.") \(topS)", acts: [quiet, go("Охолодження", 2, 3)])
        }
        if has("гальм", "повіл", "лаг", "тормоз", "тупит", "зависа", "швидш", "приско") {
            var w: [String] = []
            if e.s.memUsed / e.s.memTotal > 0.85 || e.s.swap > 2e9 { w.append("пам'ять майже заповнена (\(F.ram(e.s.memUsed)) з \(F.ram(e.s.memTotal))), найбільше бере \(mem?.name ?? "—")") }
            if e.s.cpu > 70 { w.append("процесор зайнятий на \(Int(e.s.cpu))%") }
            if e.s.free < 20e9 { w.append("на диску лишилось \(F.bytes(e.s.free))") }
            if e.mode != .normal && e.mode != .power { w.append("увімкнено «\(e.mode.title)» режим, він трохи сповільнює важкі програми") }
            return Msg(me: false, text: w.isEmpty ? "Явної причини зараз не видно: процесор \(Int(e.s.cpu))%, пам'яті вистачає. \(topS)" : "Ось що може заважати:\n• " + w.joined(separator: ";\n• ") + ".", acts: [go("Програми", 3, 0), go("Очищення", 8, 0)])
        }
        if has("fps", "ігр", " гра", "кадр") { return Msg(me: false, text: "Я підкажу графіку під твій Mac, а Minecraft налаштую сам.", acts: [go("Графіка", 4, 0)]) }
        if has("світл", "електр", "енерг", "гривн", "заощад", "економ", "батаре", "квт", "еко") {
            let k = e.days[F.day(Date())]?.kwh ?? 0
            return Msg(me: false, text: "Зараз Mac бере \(F.watt(e.watts(e.s).0)), сьогодні \(F.energy(k)) ≈ \(F.n(k * e.tariff, 2)) ₴.\(e.s.battery.map { " Батарея: \($0.percent)%, ємність \(F.pct($0.health))." } ?? "")\n\nКоли світла немає, увімкни «Еко».", acts: [(e.eco ? "Вимкнути «Еко»" : "Увімкнути «Еко»", { e.toggleEco() }), go("Енергія", 6, 0)])
        }
        if has("вірус", "безпе", "захист", "майнер", "троян", "антивір", "хак") {
            let bad = checks.filter { $0.ok == false }
            return Msg(me: false, text: bad.isEmpty ? "Основний захист macOS увімкнено. Чи немає майнера, можна перевірити окремо." : "Вимкнено: " + bad.map { $0.title }.joined(separator: ", ") + ".", acts: [go("Захист", 7, 0), go("Майнери", 7, 1)])
        }
        if has("диск", "місц", "ssd", "накопич", "сміт", "очист") { return Msg(me: false, text: "Вільно \(F.bytes(e.s.free)) з \(F.bytes(e.s.total)). \(e.s.free < 20e9 ? "Це мало, варто почистити." : "Місця вистачає.")", acts: [go("Очищення", 8, 0)]) }
        if has("оператив", "ram", "пам'ят", "памят") { return Msg(me: false, text: "Зайнято \(F.ram(e.s.memUsed)) з \(F.ram(e.s.memTotal)). Найбільше бере \(mem?.name ?? "—"): \(F.bytes(mem?.mem ?? 0)).", acts: [go("Програми", 3, 0)]) }
        if has("вилітає", "вильот", "збо", "збій", "краш", "перезаван") { return Msg(me: false, text: cr.panics.isEmpty && cr.apps.isEmpty ? "Збоїв за останній місяць не видно." : "Аварійних перезавантажень за 90 днів: \(cr.panics.count). Програм зі збоями за місяць: \(cr.apps.count)\(cr.apps.first.map { ", найчастіше \($0.app)" } ?? "").", acts: [go("Збої", 8, 2)]) }
        if has("інтернет", "мереж", "wifi", "wi-fi", "пінг", "vpn") { return Msg(me: false, text: "Зараз завантаження \(F.speed(e.s.down)), відвантаження \(F.speed(e.s.up)). Повну швидкість покаже тест.", acts: [go("Перевірити швидкість", 8, 3)]) }
        if has(" ші", " ai", "модел", "ollama", "нейро", "lm studio") { return Msg(me: false, text: AIWatch.busy(e.procs) ? "Бачу запущену ШІ-модель. Режим «ШІ» дає повну потужність і не дає Mac заснути." : "Локальної моделі зараз не видно. Режим «ШІ» знадобиться, коли її запустиш.", acts: [(e.ai ? "Вимкнути «ШІ»" : "Увімкнути «ШІ»", { e.toggleAI() })]) }
        if has("що з", "стан", "перевір", "діагност", "все добре", "все ок", "здоров", "проблем") {
            var l = ["процесор \(F.deg(e.s.cpuTemp)), навантаження \(Int(e.s.cpu))%", "пам'ять \(F.ram(e.s.memUsed)) з \(F.ram(e.s.memTotal))", "вільно на диску \(F.bytes(e.s.free))", checks.contains { $0.ok == false } ? "частину захисту вимкнено" : "захист увімкнено"]
            if let b = e.s.battery { l.append("батарея: \(F.pct(b.health)) від заводської ємності") }
            let bad = (hot ?? 0) > 95 || e.s.free < 15e9 || checks.contains { $0.ok == false }
            return Msg(me: false, text: (bad ? "Є на що глянути:" : "Усе гаразд:") + "\n• " + l.joined(separator: ";\n• ") + ".", acts: [go("Зведення", 0, 0)])
        }
        if has("привіт", "добрий", "хто ти", "що вмієш", "допомо") { return Msg(me: false, text: "Можу перевірити Mac, пояснити, чому він шумить, гріється чи гальмує, та глянути захист, диск, батарею, збої й інтернет.") }
        return Msg(me: false, text: "Цього я ще не розумію. Спробуй коротше, наприклад «чому гріється?».")
    }
}
struct Bot: View {
    var size: CGFloat
    var body: some View {
        ZStack {
            Circle().fill(LinearGradient(gradient: Gradient(colors: [C.hex(0x3FA9FF), C.hex(0x7B5CFF)]), startPoint: .topLeading, endPoint: .bottomTrailing))
            FanShape().fill(Color.white).padding(size * 0.2)
        }.frame(width: size, height: size)
    }
}
struct HelperPage: View {
    @EnvironmentObject var e: Engine
    @EnvironmentObject var nav: Nav
    @ObservedObject var h = Stores.helper
    @State private var text = ""
    struct Q { var icon: String, color: Color, ask: String, hint: String }
    var questions: [Q] {
        let k = e.days[F.day(Date())]?.kwh ?? 0
        return [
            Q(icon: "stethoscope", color: C.hex(0x0071E3), ask: "Що з моїм Mac?", hint: "Коротка перевірка всього"),
            Q(icon: "thermometer", color: C.hex(0xE8590C), ask: "Чому гріється?", hint: e.s.hot == nil ? "Хто гріє процесор" : "Зараз \(F.deg(e.s.hot))"),
            Q(icon: "speaker.wave.2.fill", color: C.hex(0x7B5CFF), ask: "Чому шумить?", hint: e.s.fan.map { $0 < 1 ? "Вентилятор стоїть" : "\(Int($0)) об/хв" } ?? "Вентилятор і програми"),
            Q(icon: "tortoise.fill", color: C.hex(0x248A3D), ask: "Чому гальмує?", hint: "Процесор зайнятий на \(F.pct(e.s.cpu))"),
            Q(icon: "bolt.fill", color: C.hex(0xC98A00), ask: "Як заощадити світло?", hint: "Сьогодні \(F.energy(k))"),
            Q(icon: "checkmark.shield.fill", color: C.hex(0x1E8E8E), ask: "Чи все безпечно?", hint: "Захист macOS і майнери"),
            Q(icon: "internaldrive.fill", color: C.hex(0x5F6B7A), ask: "Скільки місця на диску?", hint: "Вільно \(F.bytes(e.s.free))"),
            Q(icon: "wifi", color: C.hex(0xD6336C), ask: "Який у мене інтернет?", hint: "Завантаження \(F.speed(e.s.down))"),
        ]
    }
    var body: some View {
        VStack(spacing: 14) {
            if h.log.isEmpty { start } else { chat }
            input
        }.frame(maxWidth: 900).frame(maxWidth: .infinity, maxHeight: .infinity)
    }

    var start: some View {
        ScrollView {
            VStack(spacing: 10) {
                Bot(size: 68).padding(.top, 26)
                Text("Чим допомогти?").t(26, .bold)
                Text("Відповідаю прямо на твоєму Mac, без інтернету й хмари.").t(14, .regular, C.ink2)
                grid.padding(.top, 20)
            }.frame(maxWidth: .infinity).padding(.bottom, 8)
        }
    }
    var grid: some View {
        let q = questions, n = nav.wide ? 4 : 2
        return VStack(spacing: 12) {
            ForEach(0..<(q.count / n), id: \.self) { r in
                HStack(spacing: 12) { ForEach(0..<n, id: \.self) { c in card(q[r * n + c]) } }.fixedSize(horizontal: false, vertical: true)
            }
        }.id(n)
    }
    func card(_ q: Q) -> some View {
        Button(action: { h.ask(q.ask, e, nav) }) {
            VStack(alignment: .leading, spacing: 4) {
                Image(systemName: q.icon).font(.system(size: 15, weight: .semibold)).foregroundColor(.white).frame(width: 34, height: 34)
                    .background(RoundedRectangle(cornerRadius: 10, style: .continuous).fill(q.color)).padding(.bottom, 8)
                Text(q.ask).t(14, .semibold).multilineTextAlignment(.leading).fixedSize(horizontal: false, vertical: true)
                Text(q.hint).t(12, .regular, C.ink2).multilineTextAlignment(.leading).fixedSize(horizontal: false, vertical: true)
            }.padding(14).frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading).background(Plate()).contentShape(Rectangle())
        }.buttonStyle(PlainButtonStyle()).disabled(h.typing)
    }

    var chat: some View {
        VStack(spacing: 10) {
            ScrollViewReader { sc in
                ScrollView {
                    VStack(alignment: .leading, spacing: 14) {
                        ForEach(h.log) { m in bubble(m).id(m.id) }
                        if h.typing { HStack(spacing: 10) { Bot(size: 30); Text("Дивлюся…").t(13, .regular, C.ink2) } }
                        Color.clear.frame(height: 1).id("end")
                    }.padding(.vertical, 6)
                }.onChange(of: h.log.count) { _ in withAnimation { sc.scrollTo("end", anchor: .bottom) } }
            }
            HStack(spacing: 8) {
                ScrollView(.horizontal, showsIndicators: false) {
                    HStack(spacing: 8) { ForEach(questions.map { $0.ask }.filter { a in h.log.last { $0.me }?.text != a }, id: \.self) { a in Btn(a, off: h.typing) { h.ask(a, e, nav) } } }
                }
                Button(action: { h.log = [] }) { Image(systemName: "square.and.pencil").font(.system(size: 14, weight: .medium)).foregroundColor(C.ink2).frame(width: 34, height: 30).background(Capsule().fill(C.field)).contentShape(Capsule()) }
                    .buttonStyle(PlainButtonStyle()).disabled(h.typing).help("Почати спочатку").accessibilityLabel(Text("Почати спочатку"))
            }
        }
    }
    @ViewBuilder func bubble(_ m: Msg) -> some View {
        if m.me {
            HStack { Spacer(minLength: 100); Text(m.text).t(14, .medium, .white).fixedSize(horizontal: false, vertical: true).padding(.horizontal, 15).padding(.vertical, 10).background(RoundedRectangle(cornerRadius: 18, style: .continuous).fill(C.hex(0x0071E3))) }
        } else {
            HStack(alignment: .top, spacing: 10) {
                Bot(size: 30)
                VStack(alignment: .leading, spacing: 12) {
                    Text(m.text).t(14).lineSpacing(3).fixedSize(horizontal: false, vertical: true)
                    if !m.acts.isEmpty { HStack(spacing: 8) { ForEach(0..<m.acts.count, id: \.self) { i in Btn(m.acts[i].0, main: i == 0, act(m.acts[i].1)) } } }
                }.padding(16).background(Plate())
                Spacer(minLength: 60)
            }
        }
    }
    var input: some View {
        let empty = text.trimmingCharacters(in: .whitespaces).isEmpty
        return HStack(spacing: 10) {
            ZStack(alignment: .leading) {
                if text.isEmpty { Text("Напиши питання, наприклад: чому гріється Mac?").t(14, .regular, C.ink2).allowsHitTesting(false) }
                TextField("", text: $text, onCommit: send).textFieldStyle(PlainTextFieldStyle()).t(14).accessibilityLabel(Text("Питання"))
            }
            Button(action: send) { Image(systemName: "arrow.up").font(.system(size: 14, weight: .bold)).foregroundColor(empty ? C.ink2 : .white).frame(width: 32, height: 32).background(Circle().fill(empty ? C.field : C.hex(0x0071E3))).contentShape(Circle()) }
                .buttonStyle(PlainButtonStyle()).disabled(empty || h.typing).accessibilityLabel(Text("Надіслати"))
        }.padding(.leading, 18).padding(.trailing, 7).frame(height: 46)
            .background(Capsule().fill(C.card)).overlay(Capsule().strokeBorder(C.line, lineWidth: 1))
    }
    func act(_ f: @escaping () -> Void) -> () -> Void { f }
    func send() { h.ask(text, e, nav); text = "" }
}

// ── Датчики ──
struct TempCard: View {
    @EnvironmentObject var e: Engine
    var height: CGFloat = 190
    var body: some View {
        Card("Температура", "за останні 10 хвилин") {
            let v = e.history.flatMap { [$0.1, $0.2].compactMap { $0 } }
            if v.isEmpty { Text("Немає даних.").t(13, .regular, C.ink2) } else {
                let now = Date(), low = ((v.min()! - 3) / 10).rounded(.down) * 10, hi = ((v.max()! + 3) / 10).rounded(.up) * 10
                let lo = hi - low > 60 && Int(hi - low) % 20 != 0 ? low - 10 : low
                HStack(spacing: 18) { Dot(C.blue, "Процесор \(F.deg(e.s.cpuTemp))"); if e.s.gpuTemp != nil { Dot(C.purple, "Відеоядра \(F.deg(e.s.gpuTemp))") } }.padding(.bottom, 10)
                Chart(lines: [(pts(now) { $0.1 }, C.blue), (pts(now) { $0.2 }, C.purple)], lo: lo, hi: hi, unit: "°", step: hi - lo > 60 ? 20 : 10, x: ["10 хв тому", "5 хв", "зараз"]).frame(height: height)
            }
        }
    }
    func pts(_ now: Date, _ f: ((Date, Double?, Double?)) -> Double?) -> [(Double, Double)] { e.history.compactMap { h in f(h).map { (max(0, 1 - now.timeIntervalSince(h.0) / 600), $0) } } }
}

struct SensorsPage: View {
    @EnvironmentObject var e: Engine
    var body: some View {
        let w = e.watts(e.s), t = e.s.hot
        VStack(spacing: 16) {
            Hero(icon: "thermometer", color: t.map { $0 < 80 ? C.hex(0x248A3D) : $0 < 98 ? C.hex(0xD9730D) : C.hex(0xD70015) } ?? C.hex(0x6E6E73), title: t.map { $0 < 80 ? "Температури спокійні" : $0 < 98 ? "Mac теплий" : "Mac гарячий" } ?? "Датчика температури не видно",
                 sub: t == nil ? "На цій моделі macOS не показує температуру програмам. Решта показників працює." : "Найвища зараз \(F.deg(t)).")
            // Чотири картки однакової будови: рядок чисел і смужка.
            Cols {
                Card("Процесор", Machine.chip) { Stats([Stat("Температура", F.deg(e.s.cpuTemp)), Stat("Найвища за 10 хв", F.deg(e.history.compactMap { $0.1 }.max()))]); meter("Навантаження процесора", e.s.cpu / 100, C.blue) }
                Card("Відеоядра") { Stats([Stat("Температура", F.deg(e.s.gpuTemp)), Stat("Найвища за 10 хв", F.deg(e.history.compactMap { $0.2 }.max()))]); meter("Навантаження відеоядер", (e.s.gpu ?? 0) / 100, C.purple) }
            }
            Cols {
                Card("Система", fans) {
                    Stats([Stat("Споживання", (w.1 ? "" : "≈ ") + F.watt(w.0)), Stat("Пам'ять", "\(F.n(e.s.memUsed / 1073741824, 1)) / \(Int(e.s.memTotal / 1073741824)) ГБ"), Stat("Файл підкачки", F.bytes(e.s.swap))])
                    meter("Зайнято пам'яті", e.s.memUsed / e.s.memTotal, C.green)
                }
                Card("Мережа й диск", "вільно \(F.bytes(e.s.free))") {
                    Stats([Stat("Завантаження", F.speed(e.s.down)), Stat("Віддача", F.speed(e.s.up)), Stat("Читання", F.speed(e.s.diskR)), Stat("Запис", F.speed(e.s.diskW))])
                    meter("Диск заповнений", (e.s.total - e.s.free) / e.s.total, C.teal)
                }
            }
            TempCard()
        }
    }
    func meter(_ name: String, _ v: Double, _ c: Color) -> some View {
        VStack(spacing: 6) {
            HStack { Text(name).t(12, .regular, C.ink2); Spacer(); Text(F.pct(v * 100)).t(12, .semibold, c) }
            Bar(value: v, color: c).frame(height: 6)
        }.padding(.top, 14)
    }
    var fans: String { e.s.fans.isEmpty ? "обертів вентилятора не видно" : "вентилятор " + e.s.fans.map { $0 < 1 ? "стоїть" : "\(Int($0))" }.joined(separator: " і ") + (e.s.fans.contains { $0 >= 1 } ? " об/хв" : "") }
}

struct BatteryPage: View {
    @EnvironmentObject var e: Engine
    var body: some View {
        VStack(spacing: 16) {
            if let b = e.s.battery {
                let h = b.health ?? 100
                Hero(icon: "battery.100", color: h >= 80 ? C.hex(0x248A3D) : C.hex(0xD9730D), title: b.health == nil ? "Батарея працює" : h >= 90 ? "Батарея в гарному стані" : h >= 80 ? "Батарея трохи зношена" : "Батарею варто замінити",
                     sub: b.health.map { "Зараз вона тримає \(Int($0.rounded()))% від заводської ємності." } ?? "Максимальної ємності macOS поки не показує.")
                Cols {
                    Card("Зараз") {
                        Stats([Stat("Заряд", "\(b.percent)%"), Stat(b.charging ? "До повного" : "Вистачить", b.minutes.map { F.time(Double($0) * 60) } ?? (b.plugged ? "від мережі" : "рахую")), Stat("Споживання", b.plugged ? "—" : F.watt(b.watts))])
                        Bar(value: Double(b.percent) / 100, color: b.percent <= 20 ? C.red : C.green).frame(height: 8).padding(.top, 14)
                    }
                    Card("Здоров'я") { Stats([Stat("Макс. ємність", F.pct(b.health)), Stat("Цикли", "\(b.cycles)"), Stat("Температура", F.deg(b.temp))]); if b.fullMah > 0 && b.designMah > 0 { Text(verbatim: "\(b.fullMah) з \(b.designMah) мА·год").t(12, .regular, C.ink2).padding(.top, 10) } }
                }
                Card("Як зношується батарея", "максимальна ємність з часом") {
                    if let f = e.bat.first.flatMap({ F.date($0.day) }), let l = e.bat.last.flatMap({ F.date($0.day) }), l.timeIntervalSince(f) >= 14 * 86400 {
                        let span = l.timeIntervalSince(f), lo = min(80, ((e.bat.map { $0.health }.min()! - 3) / 5).rounded(.down) * 5)
                        Chart(lines: [(e.bat.compactMap { p in F.date(p.day).map { ($0.timeIntervalSince(f) / span, p.health) } }, C.green)], lo: lo, hi: 100, unit: "%").frame(height: 150)
                        let year = (e.bat.first!.health - e.bat.last!.health) / span * 365 * 86400
                        Text(year < 0.5 ? "Помітного зносу не видно." : "Втрачає приблизно \(F.n(year, 1))% за рік. " + (h > 80 ? "До 80% лишилось близько \(F.n(max(0.1, (h - 80) / year), 1)) року." : "Ємність уже нижча за 80%.")).t(13, .regular, C.ink2).padding(.top, 8)
                    } else { Text("Запам'ятовую ємність щодня. Графік з'явиться, коли збереться два тижні даних.").t(13, .regular, C.ink2) }
                }
            }
        }
    }
}

struct DisksPage: View {
    @State private var list: [DiskInfo]?
    var body: some View {
        let bad = list?.contains { $0.status == "Failing" } == true, known = list?.contains { $0.status == "Verified" } == true
        VStack(spacing: 16) {
            Hero(icon: "internaldrive", color: bad ? C.hex(0xD70015) : known ? C.hex(0x248A3D) : C.hex(0x6E6E73), title: list == nil ? "Перевіряю диски…" : bad ? "Диск потребує уваги" : known ? "Диски справні" : "Стан дисків невідомий", sub: bad ? "Збережи важливі файли на інший диск." : "За самоперевіркою SMART, яку веде сам диск.")
            if let l = list { Card { ForEach(l) { d in
                Row(d.name, "\(F.bytes(d.size)) · \(d.ssd ? "SSD" : "жорсткий диск")") { Pill(d.status == "Verified" ? "справний" : d.status == "Failing" ? "потребує уваги" : "не повідомляє", d.status == "Verified" ? C.green : d.status == "Failing" ? C.red : C.gray) }
            } } }
        }.onAppear { bg { let l = Disks.list(); ui { list = l } } }
    }
}
struct DustPage: View {
    @EnvironmentObject var e: Engine
    var body: some View {
        let c = e.cooling
        VStack(spacing: 16) {
            Hero(icon: "wind", color: c.load.map { $0 >= 7 ? C.hex(0xD9730D) : C.hex(0x248A3D) } ?? C.hex(0x0071E3), title: c.load.map { $0 >= 7 ? "Час почистити від пилу" : "Пилу не видно" } ?? "Збираю дані про охолодження",
                 sub: c.load == nil ? "Потрібно щонайменше 14 днів роботи, зараз є \(c.days)." : "Порівнюю останній тиждень із першим.")
            Card { Stats([Stat("Під навантаженням", delta(c.load)), Stat("У спокої", delta(c.idle)), Stat("Зібрано даних", F.plural(c.days, "день", "дні", "днів"))])
                Line(); Text("Програма запам'ятовує температуру при однаковому навантаженні. Якщо вона помітно виросла, вентиляційні отвори, ймовірно, забилися. Влітку Mac тепліший і без пилу. У MacBook Air на чипі M вентилятора немає, для нього це лише довідка.").t(13, .regular, C.ink2).fixedSize(horizontal: false, vertical: true) }
        }
    }
    func delta(_ d: Double?) -> String { d.map { ($0 > 0 ? "+" : "") + "\(Int($0.rounded()))°" } ?? "—" }
}

// ── Програми ──
struct ProcsPage: View {
    @EnvironmentObject var e: Engine
    @State private var byMem = false
    @State private var sel: String?
    var body: some View {
        let l = apps, top = l.first
        VStack(spacing: 16) {
            Hero(icon: "square.grid.2x2", color: C.hex(0x0071E3), title: top.map { byMem ? "Найбільше пам'яті бере \($0.name)" : "Найбільше вантажить \($0.name)" } ?? "Читаю список…", sub: "Лише програми, які можна закрити. Відсотки рахуються від одного ядра, тож може бути більше за 100%.")
            HStack { Pick(items: [(false, "За процесором"), (true, "За пам'яттю")], sel: byMem) { byMem = $0 }.frame(width: 280); Spacer()
                Btn("Закрити вибрану", danger: true, off: !l.contains { $0.name == sel }) { if let a = l.first(where: { $0.name == sel }) { close(a) } } }
            Card { ForEach(Array(l)) { a in
                Button(action: { sel = sel == a.name ? nil : a.name }) {
                    HStack(spacing: 10) {
                        Image(nsImage: Icons.of(a.bundle ?? "/Applications")).resizable().frame(width: 22, height: 22)
                        Text(a.name).t(13, .medium).lineLimit(1)
                        Spacer()
                        Text("\(F.n(a.cpu, 1))%").t(13).frame(width: 70, alignment: .trailing)
                        Text(F.bytes(a.mem)).t(13, .regular, C.ink2).frame(width: 80, alignment: .trailing)
                    }.padding(.horizontal, 8).padding(.vertical, 5).background(RoundedRectangle(cornerRadius: 8).fill(sel == a.name ? C.field : Color.clear)).contentShape(Rectangle())
                }.buttonStyle(PlainButtonStyle())
            } }
        }.onAppear { e.watchProcs = true }.onDisappear { e.watchProcs = false }
    }
    /// Програми з вікнами (зокрема Apple: Safari, Нотатки) та сторонні програми з рядка меню. Служби macOS, Finder і сам «Тихий ПК» не показуємо.
    var apps: [AppRow] {
        let windowed = Set(NSWorkspace.shared.runningApplications.filter { $0.activationPolicy == .regular }.compactMap { $0.bundleURL?.lastPathComponent })
        let me = (Bundle.main.bundlePath as NSString).lastPathComponent
        return AppRow.group(e.procs).filter { a in
            guard let b = a.bundle.map({ ($0 as NSString).lastPathComponent }), b != me, b != "Finder.app" else { return false }
            return windowed.contains(b) || !a.system
        }.sorted { byMem ? $0.mem > $1.mem : $0.cpu > $1.cpu }
    }
    func close(_ a: AppRow) {
        guard confirm("Закрити «\(a.name)»?", "Програма може спитати, чи зберегти зміни. Збережи важливе заздалегідь.", "Закрити") else { return }
        sel = nil
        var asked = false
        for p in a.pids { if let r = NSRunningApplication(processIdentifier: p), r.activationPolicy == .regular { asked = r.terminate() || asked } }
        if !asked { for p in a.pids where p > 1 { kill(p, SIGTERM) } }
    }
}

struct AutorunPage: View {
    @State private var list: [AutoItem]?
    @State private var msg: String?
    @State private var busy: String?
    var body: some View {
        let l = list ?? []
        VStack(spacing: 16) {
            Hero(icon: "power", color: C.hex(0x0071E3), title: list == nil ? "Читаю список…" : "Увімкнено в автозапуску: \(l.filter { $0.on }.count)", sub: "Що менше програм стартує разом із Mac, то швидше він вмикається.")
            if let m = msg { Text(m).t(13, .regular, C.orange) }
            if !l.isEmpty { Card("Фонові служби програм", "для всієї системи — потрібен пароль") { ForEach(l) { i in
                Flip(title: i.title + (i.mine ? "" : " · для всієї системи"), note: i.note, on: busy == i.id ? !i.on : i.on) { _ in flip(i) }.disabled(busy != nil).padding(.vertical, 6)
            } } }
            Card("Об'єкти входу") {
                Row("Програми, які відкриваються після входу", "Цим списком macOS дозволяє керувати лише у своїх налаштуваннях.") { Btn("Відкрити налаштування") {
                    if #available(macOS 13, *) { NSWorkspace.shared.open(URL(string: "x-apple.systempreferences:com.apple.LoginItems-Settings.extension")!) } else { NSWorkspace.shared.open(URL(fileURLWithPath: "/System/Library/PreferencePanes/Accounts.prefPane")) } } }
            }
        }.onAppear(perform: load)
    }
    func load() { bg { let l = Autorun.list(); ui { list = l } } }
    func flip(_ i: AutoItem) {
        if !i.mine, i.on, !confirm("Вимкнути «\(i.title)»?", "\(i.note)\n\nЦя служба працює для всієї системи. Увімкнути її можна буде тут само.", "Вимкнути") { list = list; return }
        busy = i.id; msg = nil
        bg { let e = Autorun.set(i, !i.on), l = Autorun.list(); ui { msg = e; list = l; busy = nil } }
    }
}

// ── Ігри ──
struct Cover: View {
    var g: Game, w: CGFloat
    @State private var img: NSImage?
    var body: some View {
        ZStack(alignment: g.store == nil ? .center : .top) {
            LinearGradient(gradient: Gradient(colors: [C.hex(0x3A7BD5), C.hex(0x1B3A6B)]), startPoint: .topLeading, endPoint: .bottomTrailing)
            if let i = img { Image(nsImage: i).resizable().scaledToFill() } else { Image(systemName: "gamecontroller.fill").font(.system(size: w * 0.2)).foregroundColor(Color.white.opacity(0.9)).frame(width: w, height: w * 0.467) }
        }.frame(width: w, height: w * 0.467, alignment: g.store == nil ? .center : .top).clipShape(RoundedRectangle(cornerRadius: max(5, w * 0.04), style: .continuous)).onAppear(perform: load)
    }
    func load() {
        guard img == nil else { return }
        Covers.get(g) { i in img = i }
    }
}
struct GraphicsPage: View {
    @State private var sel = Games.all[0]
    @State private var here = Set<String>()
    @State private var preset = 1
    @State private var find = ""
    @State private var msg: String?
    var body: some View {
        let l = Games.all.filter { find.isEmpty || $0.name.lowercased().contains(find.lowercased()) }.sorted { (here.contains($0.name) ? 0 : 1, $0.name) < (here.contains($1.name) ? 0 : 1, $1.name) }
        VStack(spacing: 16) {
            Hero(icon: "gamecontroller.fill", color: C.hex(0x0071E3), title: "Графіка під твій Mac", sub: "\(Machine.chip), \(Int(Double(ProcessInfo.processInfo.physicalMemory) / 1073741824)) ГБ пам'яті. Поради розраховані на плавну гру без зайвого нагріву.")
            Card {
                HStack(alignment: .top, spacing: 16) {
                    Cover(g: sel, w: 200)
                    VStack(alignment: .leading, spacing: 8) {
                        HStack { Text(sel.name).t(17, .semibold); if here.contains(sel.name) { Pill("✓ є на Mac", C.green) } }
                        Text("Радимо: \(Games.presets[Games.recommend(sel)])").t(13, .regular, C.ink2)
                        Pick(items: Games.presets.enumerated().map { ($0.offset, $0.element) }, sel: preset) { preset = $0; msg = nil }.frame(maxWidth: 340)
                    }
                    Spacer(minLength: 0)
                }
                Line()
                if Games.canWrite(sel) {
                    Text("Програма змінить файл налаштувань Minecraft і перед першою зміною збереже копію.").t(13, .regular, C.ink2)
                    HStack { Btn("Застосувати", main: true) { set(preset) }; Btn("Автоналаштування") { preset = Games.recommend(sel); set(preset) }; Btn("Повернути як було") { bg { let e = Games.restore(); ui { msg = e ?? "Повернуто попередні налаштування." } } } }.padding(.top, 10)
                } else {
                    Text(sel.name == "Minecraft" ? "Запусти Minecraft хоча б раз, тоді налаштую його сам. А поки ось поради." : "Цю гру налаштуй у її меню. Якщо якогось пункту там немає, пропусти його.").t(13, .regular, C.ink2).padding(.bottom, 6)
                    ForEach(Games.advice(preset), id: \.0) { a in Row(a.0) { Text(a.1).t(13, .regular, C.ink2) } }
                }
                if let m = msg { Text(m).t(13, .medium, C.blue).padding(.top, 8) }
            }
            HStack { Image(systemName: "magnifyingglass").foregroundColor(C.ink2); TextField("Знайти гру", text: $find).textFieldStyle(PlainTextFieldStyle()).t(13) }.padding(.horizontal, 14).frame(height: 34).background(Capsule().fill(C.field))
            Card("Ігри", "спершу ті, що є на цьому Mac") { ForEach(l) { g in
                Button(action: { sel = g; preset = Games.recommend(g); msg = nil }) {
                    HStack(spacing: 12) { Cover(g: g, w: 74).id(g.name); Text(g.name).t(13, .semibold); if here.contains(g.name) { Pill("✓ є на Mac", C.green) }; Spacer(); Text("радимо: \(Games.presets[Games.recommend(g)])").t(12, .regular, C.ink2) }
                        .padding(5).background(RoundedRectangle(cornerRadius: 8).fill(sel.name == g.name ? C.field : Color.clear)).contentShape(Rectangle())
                }.buttonStyle(PlainButtonStyle())
            } }
        }.onAppear { preset = Games.recommend(sel); bg { let h = Set(Games.all.filter(Games.installed).map { $0.name }); ui { here = h } } }
    }
    func set(_ p: Int) { bg { let e = Games.apply(p); ui { msg = e ?? "Готово, «\(Games.presets[p])» застосовано." } } }
}
struct GameStatsPage: View {
    @EnvironmentObject var e: Engine
    var body: some View {
        let l = e.games.values.filter { $0.sec > 60 }.sorted { $0.tempSum / $0.sec > $1.tempSum / $1.sec }
        VStack(spacing: 16) {
            Hero(icon: "gamecontroller", color: C.hex(0x0071E3), title: l.first.map { "Найбільше гріє \($0.name)" } ?? "Ігор ще не було", sub: l.isEmpty ? "Пограй, і тут з'явиться, яка гра найбільше гріє Mac." : "За середньою температурою під час гри.")
            if !l.isEmpty { Card { ForEach(l, id: \.name) { g in
                Row(g.name, "\(F.time(g.sec)) · у середньому \(F.deg(g.tempSum / g.sec)), найвища \(F.deg(g.maxTemp))") { Btn(g.quiet ? "Як для всіх ігор" : "Для цієї гри — «Тихий»") { e.games[g.name]?.quiet.toggle(); e.save(); e.evaluate() } }
            } }
            Text("Окремий режим для гри працює, коли в «Автоматиці» увімкнено «Коли запущена гра».").t(12, .regular, C.ink2) }
        }
    }
}

// ── Автоматика ──
struct ModePick: View {
    var key: String, def: Mode
    @State private var m: Mode
    init(_ k: String, _ d: Mode) { key = k; def = d; _m = State(initialValue: Mode(rawValue: Prefs.str(k, d.rawValue)) ?? d) }
    var body: some View { Pick(items: Mode.allCases.filter { $0 != .power || Quiet.high }.map { ($0, $0.title) }, sel: m) { m = $0; Prefs.d.set($0.rawValue, forKey: key); Engine.shared.evaluate() }.frame(maxWidth: 420) }
}
struct TimePick: View {
    var key: String
    @State private var v: Int
    @State private var open = false
    init(_ k: String, _ def: Double) { key = k; _v = State(initialValue: max(0, min(1439, Int(Prefs.num(k, def))))) }
    var body: some View {
        Button(action: { open.toggle() }) {
            HStack(spacing: 7) {
                Image(systemName: "clock").font(.system(size: 12, weight: .medium)).foregroundColor(C.blue)
                Text(String(format: "%02d:%02d", v / 60, v % 60)).font(.system(size: 14, weight: .semibold).monospacedDigit()).foregroundColor(C.ink)
                Image(systemName: "chevron.down").font(.system(size: 9, weight: .bold)).foregroundColor(C.ink2)
            }.padding(.horizontal, 13).frame(height: 32).background(Capsule().fill(C.field)).contentShape(Capsule())
        }.buttonStyle(PlainButtonStyle()).popover(isPresented: $open, arrowEdge: .bottom) {
            TimeGrid(value: v) { v = $0; Prefs.d.set(Double($0), forKey: key); Engine.shared.evaluate() }
        }
    }
}
struct AutoPage: View {
    @EnvironmentObject var e: Engine
    @State private var limit = Prefs.num("HeatLimit", 98)
    var body: some View {
        VStack(spacing: 16) {
            Hero(icon: "wand.and.stars", color: C.hex(0x0071E3), title: e.autoReason.map { "Зараз: \($0)" } ?? "Налаштуй один раз, далі все саме", sub: e.autoReason == nil ? "Коли умова мине, повернеться твій режим «\(e.userMode.title)»." : "Увімкнено режим «\(e.mode.title)».")
            AuthCard()
            Card("Коли вмикати режим") {
                Toggler("Коли запущена гра", "Бачить ігри зі Steam, Minecraft, Roblox, League of Legends і World of Warcraft.", "AutoGame", false); ModePick("GameMode", .normal).padding(.top, 8); Line()
                Toggler("Коли працює ШІ-модель", "Ollama, LM Studio, llama.cpp: повна потужність.", "AutoAI", false); Line()
                if Machine.laptop { Toggler("Від батареї", "Щоб заряду вистачило надовше.", "AutoBattery", false); ModePick("BatteryMode", .quiet).padding(.top, 8); Line() }
                Toggler("Вночі", "", "AutoNight", false)
                HStack(spacing: 8) { Text("з").t(13, .regular, C.ink2); TimePick("NightFrom", 1320); Text("до").t(13, .regular, C.ink2); TimePick("NightTo", 420) }.padding(.top, 8)
                ModePick("NightMode", .quiet).padding(.top, 8)
            }
            Card("Захист") {
                Toggler("Захист від перегріву", "Якщо температура понад 10 секунд тримається вище за \(Int(limit))°, вмикається «Тихий», навіть коли режим вибрано вручну.", "AutoHeat", true)
                Slider(value: Binding(get: { limit }, set: { limit = $0.rounded(); Prefs.d.set(limit, forKey: "HeatLimit") }), in: 80...105).frame(maxWidth: 320).padding(.top, 8); Line()
                Toggler("Не засинати під час завантажень", e.awake ? "Зараз Mac не засинає." : "Поки з інтернету щось качається, Mac не засне сам. Кришку ноутбука не закривай.", "AwakeDownload", false)
            }
            Text("Якщо вибрати режим вручну, автоматика почекає, доки зміниться умова: закриється гра, підключиться зарядка чи мине ніч.").t(12, .regular, C.ink2).frame(maxWidth: .infinity, alignment: .leading)
        }
    }
}

// ── Енергія ──
struct EnergyPage: View {
    @EnvironmentObject var e: Engine
    @State private var tariff = F.n(Prefs.num("Tariff", 4.32), 2)
    var body: some View {
        let k = e.days[F.day(Date())]?.kwh ?? 0, w = e.watts(e.s), n = 14
        let vals = (0..<n).reversed().map { i -> (Date, Double) in let d = Date().addingTimeInterval(-Double(i) * 86400); return (d, e.days[F.day(d)]?.kwh ?? 0) }, mx = max(0.000001, vals.map { $0.1 }.max()!), big = mx >= 1      // удень ноутбук бере десятки Вт·год
        VStack(spacing: 16) {
            Hero(icon: "bolt.fill", color: C.hex(0xD9730D), title: "Сьогодні \(F.n(k * e.tariff, 2)) ₴", sub: "Зараз \(w.1 ? "" : "≈ ")\(F.watt(w.0))" + (w.1 ? ", за датчиком самого Mac." : ", приблизно: датчика споживання на цьому Mac не видно."))
            Card { Stats([Stat("Сьогодні", F.energy(k)), Stat("Цей місяць", F.energy(e.monthKwh)), Stat("Прогноз на місяць", e.monthForecast.map { "≈ \(Int(($0 * e.tariff).rounded())) ₴" } ?? "через 3 дні")]) }
            Card("Останні 14 днів", big ? "кВт·год" : "Вт·год") {
                HStack(alignment: .bottom, spacing: 6) { ForEach(0..<n, id: \.self) { i in
                    VStack(spacing: 5) {
                        Text(vals[i].1 > 0 ? (big ? F.n(vals[i].1, 2) : F.n(vals[i].1 * 1000, vals[i].1 < 0.01 ? 1 : 0)) : "").t(10, .regular, C.ink2).lineLimit(1).minimumScaleFactor(0.6)
                        RoundedRectangle(cornerRadius: 4).fill(i == n - 1 ? C.blue : C.blue.opacity(0.45)).frame(height: max(2, 90 * CGFloat(vals[i].1 / mx)))
                        Text(F.ua(vals[i].0, "d")).t(11, .regular, C.ink2)
                    }.frame(maxWidth: .infinity)
                } }.frame(height: 130, alignment: .bottom)
            }
            Card("Цей тиждень", "останні 7 днів, поки працює «Тихий ПК»") { Text(Summary.text(e)).t(13).fixedSize(horizontal: false, vertical: true)
                let a = e.kwh(last: 7), b = e.kwh(last: 7, before: 7)
                if b > 0.05 { Text("До попереднього тижня: \(a >= b ? "+" : "−")\(Int(abs(a - b) / b * 100))%").t(12, .regular, C.ink2).padding(.top, 6) } }
            Card("Налаштування") { Row("Тариф, ₴ за кВт·год", "Зовнішній монітор і зарядка телефона сюди не входять.") {
                TextField("", text: $tariff, onCommit: { if let v = Double(tariff.replacingOccurrences(of: ",", with: ".")), v > 0, v < 100 { Prefs.d.set(v, forKey: "Tariff"); e.objectWillChange.send() }; tariff = F.n(e.tariff, 2) })
                    .textFieldStyle(PlainTextFieldStyle()).t(13).multilineTextAlignment(.trailing).padding(.horizontal, 12).frame(width: 90, height: 28).background(Capsule().fill(C.field)) } }
        }
    }
}
