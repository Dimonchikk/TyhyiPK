// Тихий ПК для Mac — захист, догляд, параметри, головне вікно, значок у рядку меню.
import AppKit
import SwiftUI

enum Stores { static let test = ModeTest(), helper = Helper(), speed = SpeedTest(), noise = Noise(), silence = Silence() }

// ── Захист ──
struct GuardPage: View {
    @State private var list: [Check] = []
    var body: some View {
        let bad = list.filter { $0.ok == false }.count
        VStack(spacing: 16) {
            Hero(icon: "checkmark.shield", color: list.isEmpty ? C.hex(0x6E6E73) : bad == 0 ? C.hex(0x248A3D) : C.hex(0xD9730D), title: list.isEmpty ? "Перевіряю…" : bad == 0 ? "Основний захист увімкнено" : "Частину захисту вимкнено", sub: "Це засоби самої macOS. «Тихий ПК» їх лише показує й нічого не вимикає.")
            if !list.isEmpty { Card { ForEach(list) { c in Row(c.title, c.note) { Pill(c.value, c.ok == true ? C.green : c.ok == false ? C.orange : C.gray) } } } }
            HStack { Btn("Перевірити ще раз") { load() }; Btn("Налаштування безпеки") { NSWorkspace.shared.open(URL(string: "x-apple.systempreferences:com.apple.preference.security")!) }; Spacer() }
        }.onAppear(perform: load)
    }
    func load() { bg { let c = Guard.checks(); ui { list = c } } }
}
struct MinersPage: View {
    @State private var found: [Suspect]?
    @State private var step: String?
    @State private var p = 0.0
    var body: some View {
        VStack(spacing: 16) {
            Hero(icon: "magnifyingglass", color: found?.isEmpty == false ? C.hex(0xD9730D) : found != nil ? C.hex(0x248A3D) : C.hex(0x0071E3), title: step ?? (found.map { $0.isEmpty ? "Підозрілого не знайдено" : "Є на що глянути" } ?? "Ще не перевіряли"), sub: "Шукаю програми, які потай вантажать Mac або з'єднуються з майнінг-пулами.", progress: step == nil ? nil : p)
            HStack { Btn("Перевірити зараз", main: true, off: step != nil) { step = "Починаю…"; bg { let r = Miners.scan { v, s in ui { p = v; step = s } }; ui { step = nil; found = r } } }; Spacer() }
            if let f = found, !f.isEmpty { Card { ForEach(f) { s in
                Row(s.app, s.why.joined(separator: "; ") + "\n" + s.path) { HStack { Pill(s.sure ? "схоже на майнер" : "перевір", s.sure ? C.red : C.orange); Btn("Показати файл") { NSWorkspace.shared.activateFileViewerSelecting([URL(fileURLWithPath: s.path)]) }
                    Btn("Закрити", danger: true) { if confirm("Закрити «\(s.app)»?", "Незбережені дані цієї програми зникнуть.", "Закрити") { kill(s.pid, SIGTERM); found?.removeAll { $0.pid == s.pid } } } } }
            } } }
            Text("Це підказка, а не вирок: важка програма без підпису не обов'язково шкідлива.").t(12, .regular, C.ink2).frame(maxWidth: .infinity, alignment: .leading)
        }
    }
}
struct NetPage: View {
    @EnvironmentObject var e: Engine
    @State private var list: [Conn]?
    var body: some View {
        VStack(spacing: 16) {
            Hero(icon: "network", color: C.hex(0x0071E3), title: list.map { "\(F.plural($0.count, "програма", "програми", "програм")) в інтернеті" } ?? "Дивлюся з'єднання…", sub: "Завантаження \(F.speed(e.s.down)), віддача \(F.speed(e.s.up)).")
            if let l = list, !l.isEmpty { Card { ForEach(l) { c in Row(c.app, Array(Set(c.remotes.map { "\($0.0):\($0.1)" })).sorted().prefix(3).joined(separator: ", ")) { Text(F.plural(c.remotes.count, "з'єднання", "з'єднання", "з'єднань")).t(12, .regular, C.ink2) } } } }
            HStack { Btn("Оновити") { load() }; Spacer() }
            Text("Видно програми твого користувача. Системні служби macOS показує лише адміністратору.").t(12, .regular, C.ink2).frame(maxWidth: .infinity, alignment: .leading)
        }.onAppear(perform: load)
    }
    func load() { let p = e.procs; bg { let l = Net.connections(p); ui { list = l } } }
}

// ── Догляд ──
struct CleanPage: View {
    @EnvironmentObject var e: Engine
    @State private var items = Cleaner.items()
    @State private var sel: Set<String> = ["caches", "browsers", "logs"]
    @State private var busy = true
    @State private var msg: String?
    @State private var use: [(String, Double, Color)]?
    @State private var useBusy = false
    @State private var models: [AIModel]?
    @State private var big: [(URL, Double)]?
    @State private var files: [(URL, Double)]?
    var heavy: Double { items.filter { $0.big }.reduce(0) { $0 + max(0, $1.size) } }
    var total: Double { items.filter { !$0.big }.reduce(0) { $0 + max(0, $1.size) } }
    var body: some View {
        VStack(spacing: 16) {
            Hero(icon: "trash", color: C.hex(0x0071E3), title: msg ?? (busy ? "Рахую, скільки можна звільнити…" : total < 5e7 ? (heavy > 1e8 ? "Дрібне чисте, у «Великому» є \(F.bytes(heavy))" : "Усе вже чисто") : "Можна звільнити \(F.bytes(total))"), sub: "Вільно \(F.bytes(e.s.free)) з \(F.bytes(e.s.total)). Документи, фото й паролі не зачіпаються.")
            Card("Диск") {
                GeometryReader { g in
                    HStack(spacing: 1) {
                        let used = max(0, e.s.total - e.s.free), known = (use ?? []).reduce(0) { $0 + $1.1 }
                        ForEach(0..<(use?.count ?? 0), id: \.self) { i in Rectangle().fill(use![i].2).frame(width: g.size.width * CGFloat(use![i].1 / e.s.total)) }
                        Rectangle().fill(C.gray).frame(width: g.size.width * CGFloat(max(0, used - known) / e.s.total)); Spacer(minLength: 0)
                    }
                }.frame(height: 18).background(C.field).clipShape(Capsule())
                LazyVGrid(columns: [GridItem(.adaptive(minimum: 190), alignment: .leading)], alignment: .leading, spacing: 6) {
                    ForEach(0..<(use?.count ?? 0), id: \.self) { i in Dot(use![i].2, "\(use![i].0) · \(F.bytes(use![i].1))") }
                    Dot(C.gray, use == nil ? "Зайнято · \(F.bytes(e.s.total - e.s.free))" : "Система та інше · \(F.bytes(max(0, e.s.total - e.s.free - use!.reduce(0) { $0 + $1.1 })))")
                }.padding(.top, 10)
                if use == nil { HStack { Btn(useBusy ? "Рахую…" : "Показати, що займає місце, і великі файли", off: useBusy) { useBusy = true; bg { let u = Cleaner.usage(); ui { use = u }; let f = Cleaner.bigFiles(); ui { files = f; useBusy = false } } }
                    Text("macOS спитає доступ до «Документів» та інших папок.").t(12, .regular, C.ink2) }.padding(.top, 10) }
            }
            Card("Безпечно", "можна чистити хоч щодня") { list(false) }
            Card("Велике", "перед очищенням спитаю") { list(true) }
            HStack {
                Btn("Очистити вибране", main: true, off: busy || sel.isEmpty) { clean() }
                Btn("Порахувати ще раз", off: busy) { msg = nil; count() }
                Btn("Очистити Кошик") { if confirm("Очистити Кошик?", "Файли з Кошика зникнуть назавжди.", "Очистити") { bg { let r = run("/usr/bin/osascript", ["-e", "tell application \"Finder\" to empty trash"], timeout: 300); ui { msg = r.code == 0 ? "Кошик порожній" : "Кошик не очищено: він уже порожній або macOS не дала доступу до Finder" } } } }
                Spacer()
            }
            if let f = files { Card("Великі файли", "понад 200 МБ у «Завантаженнях», «Документах», «Фільмах» і на столі") {
                if f.isEmpty { Text("Таких файлів немає.").t(13, .regular, C.ink2) }
                ForEach(f, id: \.0) { x in Row(x.0.lastPathComponent, x.0.deletingLastPathComponent().path.replacingOccurrences(of: App.home.path, with: "~")) { HStack { Text(F.bytes(x.1)).t(13, .semibold); Btn("Показати") { NSWorkspace.shared.activateFileViewerSelecting([x.0]) }; Btn("У Кошик", danger: true) { toTrash(x.0, x.1) } } } }
            } }
            if let m = models, !m.isEmpty { Card("ШІ-моделі на диску", "\(F.bytes(m.reduce(0) { $0 + $1.size }))") { ForEach(m) { a in Row(a.name, "\(a.place) · \(F.bytes(a.size))") { Btn("Видалити", danger: true) { del(a) } } } } }
            if let b = big { if !b.isEmpty { Card("Найбільші папки програм", "натисни, щоб відкрити й вирішити самому") { ForEach(b, id: \.0) { x in Row(x.0.lastPathComponent, x.0.deletingLastPathComponent().lastPathComponent) { HStack { Text(F.bytes(x.1)).t(13, .semibold); Btn("Відкрити") { NSWorkspace.shared.activateFileViewerSelecting([x.0]) } } } } } } }
            else { Text("Рахую найбільші папки…").t(12, .regular, C.ink2).frame(maxWidth: .infinity, alignment: .leading) }
        }.onAppear { count(); bg { let m = AIModels.find(); ui { models = m }; let b = Cleaner.biggest(); ui { big = b } } }
    }
    @ViewBuilder func list(_ b: Bool) -> some View {
        let all = items.filter { $0.big == b }
        let full = all.filter { $0.size < 0 || $0.size >= 1e5 || !$0.waiting.isEmpty }.sorted { $0.size > $1.size }, empty = all.filter { i in !full.contains { $0.id == i.id } }
        ForEach(full) { i in
            Button(action: { if sel.contains(i.id) { sel.remove(i.id) } else { sel.insert(i.id) } }) {
                HStack(spacing: 10) {
                    Image(systemName: sel.contains(i.id) ? "checkmark.circle.fill" : "circle").font(.system(size: 17)).foregroundColor(sel.contains(i.id) ? C.blue : C.ink2)
                    VStack(alignment: .leading, spacing: 2) {
                        Text(i.title).t(13, .semibold); Text(i.note).t(12, .regular, C.ink2).fixedSize(horizontal: false, vertical: true)
                        if !i.waiting.isEmpty { Text("Закрий, щоб почистити: \(i.waiting.joined(separator: ", "))").t(12, .medium, C.orange).fixedSize(horizontal: false, vertical: true) }
                    }
                    Spacer(); Text(i.size < 0 ? "…" : i.size < 1e5 ? "порожньо" : F.bytes(i.size)).t(13, .semibold, i.size < 1e5 ? C.ink2 : nil)
                }.padding(.vertical, 6).contentShape(Rectangle())
            }.buttonStyle(PlainButtonStyle())
        }
        if !empty.isEmpty {
            if !full.isEmpty { Line() }
            HStack(alignment: .top, spacing: 10) {
                Image(systemName: "checkmark.circle").font(.system(size: 17)).foregroundColor(C.green)
                VStack(alignment: .leading, spacing: 2) { Text("Уже чисто").t(13, .semibold); Text(empty.map { $0.title }.joined(separator: ", ")).t(12, .regular, C.ink2).fixedSize(horizontal: false, vertical: true) }
                Spacer(minLength: 0)
            }.padding(.vertical, 6)
        }
    }
    func toTrash(_ u: URL, _ size: Double) {
        guard confirm("Перемістити «\(u.lastPathComponent)» у Кошик?", "\(F.bytes(size)) звільняться після очищення Кошика. Якщо папка синхронізується з iCloud, файл зникне й на інших пристроях.", "У Кошик"), !App.demo else { return }
        bg { let ok = (try? FileManager.default.trashItem(at: u, resultingItemURL: nil)) != nil; ui { msg = ok ? "Файл у Кошику" : "Не вдалося перемістити файл"; if ok { files?.removeAll { $0.0 == u } } } }
    }
    func count() {
        if App.demo { busy = false; files = Cleaner.bigFiles(); return }
        busy = true
        let l = items
        bg { let s = l.map { $0.paths().reduce(0) { $0 + sizeOf($1) } }; let w = l.map { Array(Set($0.open())).sorted() }; ui { for i in 0..<items.count { items[i].size = s[i]; items[i].waiting = w[i] }; busy = false } }
    }
    func clean() {
        let l = items.filter { sel.contains($0.id) }, b = l.filter { $0.big && $0.size > 1e5 }
        if !b.isEmpty, !confirm("Очистити велике?", b.map { "• \($0.title), \(F.bytes($0.size)). \($0.note)" }.joined(separator: "\n"), "Очистити") { return }
        guard !App.demo else { return }
        busy = true
        let before = l.filter { !$0.trash }.reduce(0) { $0 + max(0, $1.size) }
        bg {
            let bad = l.reduce(0) { $0 + Cleaner.clean($1) }
            let left = l.filter { !$0.trash }.reduce(0.0) { $0 + $1.paths().reduce(0) { $0 + sizeOf($1) } }
            ui { msg = "Звільнено \(F.bytes(max(0, before - left)))" + (bad > 0 ? ", \(F.plural(bad, "об'єкт зайнятий", "об'єкти зайняті", "об'єктів зайняті"))" : ""); count() }
        }
    }
    func del(_ m: AIModel) {
        guard confirm("Видалити модель «\(m.name)»?", m.place == "Ollama" ? "Ollama зможе завантажити її знову." : "Вона піде в Кошик, звідки її можна повернути.", "Видалити") else { return }
        bg { let e = AIModels.delete(m), l = AIModels.find(); ui { msg = e ?? "Модель видалено"; models = l } }
    }
}
struct VolumePage: View {
    @State private var busy = false
    @State private var res: (String, Bool?)? = Prefs.d.string(forKey: "VolumeAt").map { ("Остання перевірка: \($0)", true) }
    var body: some View {
        VStack(spacing: 16) {
            Hero(icon: "wrench", color: res?.1 == false ? C.hex(0xD9730D) : res != nil && !busy ? C.hex(0x248A3D) : C.hex(0x0071E3), title: busy ? "Перевіряю диск…" : res?.0 ?? "Диск ще не перевіряли", sub: busy ? "Mac може ненадовго завмирати, це нормально." : "Шукає помилки у файловій системі, як «Перша допомога» в Дисковій утиліті.")
            Card { Text("Перевірка нічого не змінює й триває кілька хвилин. macOS попросить пароль адміністратора. Самі системні файли на Mac захищені підписом, тож окремо лагодити їх не треба.").t(13, .regular, C.ink2).fixedSize(horizontal: false, vertical: true)
                HStack { Btn("Перевірити", main: true, off: busy) { go() }; Btn("Відкрити Дискову утиліту") { if let u = NSWorkspace.shared.urlForApplication(withBundleIdentifier: "com.apple.DiskUtility") { NSWorkspace.shared.open(u) } } }.padding(.top, 12) }
        }
    }
    func go() {
        busy = true
        bg {
            let r = runAdmin("/usr/sbin/diskutil verifyVolume /", prompt: "«Тихий ПК» хоче перевірити диск на помилки.", timeout: 1800)
            let ok = r.out.contains("appears to be OK")
            ui { busy = false
                if ok { let d = F.ua(Date(), "d MMMM, HH:mm"); Prefs.d.set(d, forKey: "VolumeAt"); res = ("Помилок не знайдено", true) }
                else if r.out.contains("-128") || r.out.lowercased().contains("cancel") { res = ("Перевірку скасовано", nil) }
                else { res = ("Перевірка не пройшла. Відкрий Дискову утиліту", false) } }
        }
    }
}
struct CrashPage: View {
    @State private var r: (panics: [Date], apps: [Crash])?
    var body: some View {
        let clean = r.map { $0.panics.isEmpty && $0.apps.isEmpty } ?? false
        VStack(spacing: 16) {
            Hero(icon: "exclamationmark.triangle", color: r == nil ? C.hex(0x6E6E73) : clean ? C.hex(0x248A3D) : C.hex(0xD9730D), title: r == nil ? "Читаю звіти…" : clean ? "Збоїв не знайдено" : r!.panics.isEmpty ? "Деякі програми закривалися аварійно" : "Mac аварійно перезавантажувався", sub: "Аварійні перезавантаження за 90 днів і вильоти програм за 30.")
            if let x = r, !x.panics.isEmpty { Card("Аварійні перезавантаження") { ForEach(x.panics.prefix(8), id: \.self) { Text(F.ua($0, "d MMMM, HH:mm")).t(13).padding(.vertical, 3) } } }
            if let x = r, !x.apps.isEmpty { Card("Вильоти програм") { ForEach(x.apps.prefix(20)) { c in Row(c.app, "востаннє \(F.ua(c.last, "d MMMM, HH:mm"))") { Text(F.plural(c.count, "раз", "рази", "разів")).t(13, .semibold) } } } }
            HStack { Btn("Перевірити ще раз") { r = nil; load() }; Spacer() }
        }.onAppear(perform: load)
    }
    func load() { bg { let x = Crashes.scan(); ui { r = x } } }
}
struct SpeedPage: View {
    @ObservedObject var t = Stores.speed
    func mb(_ v: Double?) -> String { v.map { "\(F.n($0, $0 < 10 ? 1 : 0)) Мбіт/с" } ?? "—" }
    var body: some View {
        VStack(spacing: 16) {
            Hero(icon: "wifi", color: C.hex(0x0071E3), title: t.step ?? t.error ?? t.down.map { "Завантаження \(mb($0))" } ?? "Швидкість ще не перевіряли", sub: "Через сервери Cloudflare, близько 35 секунд. Витратить кількасот МБ, а на швидкому інтернеті й більше.", progress: t.step == nil ? nil : t.progress)
            Card { Stats([Stat("Завантаження", mb(t.down)), Stat("Відвантаження", mb(t.up)), Stat("Пінг", t.ping.map { "\(Int($0.rounded())) мс" } ?? "—"), Stat("Стабільність", t.jitter.map { "±\(F.n($0, 1)) мс" } ?? "—")]) }
            HStack { Btn("Перевірити швидкість", main: true, off: t.step != nil) { t.start() }; Spacer() }
            Card("VPN") {
                if t.vpn.isEmpty { Text("Перевір, чи працює VPN і звідки тебе бачать сайти.").t(13, .regular, C.ink2) }
                ForEach(0..<t.vpn.count, id: \.self) { i in Row(t.vpn[i].0) { Text(t.vpn[i].1).t(13, .semibold) } }
                Btn("Перевірити VPN") { t.checkVPN() }.padding(.top, 10)
            }
        }
    }
}

// ── Параметри ──
struct SettingsPage: View {
    @EnvironmentObject var e: Engine
    @ObservedObject var u = Updater.shared
    @ObservedObject var th = Theme.shared
    @State private var login = Login.on
    var body: some View {
        VStack(spacing: 16) {
            Card("Оновлення", "зараз версія \(App.version)") {
                Row(status, u.version.map { "Доступна версія \($0)." } ?? "") {
                    if u.version != nil { Btn("Оновити до \(u.version!)", main: true, off: u.state == .loading || u.state == .installing) { u.install() } }
                    else { Btn("Шукати оновлення", off: u.state == .checking) { u.check(quiet: false) } }
                }
                Line(); Toggler("Перевіряти оновлення", "Щогодини й одразу після запуску.", "UpdateCheck", true); Line()
                Toggler("Оновлювати самостійно", "Завантажить нову версію, перевірить її та поставить, коли Mac ніхто не чіпає.", "UpdateAuto", true)
            }
            Card("Запуск") {
                Flip(title: "Запускати разом із Mac", note: "Стартує тихо, лише значок у рядку меню.", on: login) { Login.set($0); login = App.demo ? $0 : Login.on }; Line()
                Toggler("Підсумок тижня", "У неділю ввечері: години роботи, найвища температура й вартість електрики.", "Weekly", true) { if $0 { Notify.ask() } }
            }
            Card("Вигляд") {
                Row("Тема") { Pick(items: [(Look.light, "Світла"), (.dark, "Темна"), (.glass, "Скло")], sel: th.look) { th.set($0) }.frame(width: 260) }; Line()
                Toggler("Температура в рядку меню", "Поруч зі значком вентилятора.", "BarTemp", true) { _ in Windows.bar() }; Line()
                Toggler("Живий вентилятор", "Значок крутиться тим швидше, що більше навантажений Mac.", "BarSpin", true); Line()
                Toggler("Вентилятор у Dock", "Значок програми крутиться, поки відкрите вікно.", "DockSpin", true) { _ in Windows.dock(true) }
            }
            Card("Дані") {
                if Quiet.low { Row("Дозвіл на перемикання режимів", Quiet.ready ? "Надано." : "Не надано.") { if Quiet.ready { Btn("Прибрати дозвіл") { bg { _ = Quiet.revoke(); Quiet.detect(); ui { e.objectWillChange.send() } } } } else { Btn("Надати дозвіл", main: true) { e.authorize() } } }; Line() }
                Row("Видалити всі дані програми", "Поверне звичайний режим, прибере автозапуск, статистику й налаштування та закриє програму.") { Btn("Видалити…", danger: true) { wipe() } }
            }
            HStack(spacing: 14) { Btn("Канал у Telegram") { NSWorkspace.shared.open(App.telegram) }; Btn("Код на GitHub") { NSWorkspace.shared.open(URL(string: "https://github.com/\(App.repo)")!) }; Spacer() }
        }
    }
    var status: String {
        switch u.state {
        case .idle: return "Оновлення"
        case .checking: return "Перевіряю…"
        case .latest: return "У тебе найновіша версія"
        case .found: return "Є нова версія"
        case .loading: return "Завантажую…"
        case .installing: return "Встановлюю…"
        case .failed(let s): return s
        }
    }
    func wipe() {
        guard confirm("Видалити всі дані «Тихого ПК»?", "Статистика енергії, батареї та ігор зникне назавжди. Саму програму потім перетягни в Кошик.", "Видалити"), !App.demo else { return }
        bg {
            _ = Quiet.apply(.normal, procs: [])
            if FileManager.default.fileExists(atPath: Quiet.rule) { _ = Quiet.revoke() }
            Login.set(false)
            try? FileManager.default.removeItem(at: App.support)
            Prefs.d.removePersistentDomain(forName: Bundle.main.bundleIdentifier ?? "")
            ui { exit(0) }
        }
    }
}

// ── Вікно ──
final class Nav: ObservableObject {
    @Published var sec = 0
    @Published var sub = 0
    @Published var wide = false
    @Published var search = false
    static let calm = 10, order = [0, 10, 1, 2, 3, 4, 5, 6, 7, 8, 9]      // порядок у меню
    func go(_ a: Int, _ b: Int) { sec = a; sub = min(b, max(0, Nav.subs(a).count - 1)) }
    static let secs = [("Огляд", "house"), ("Помічник", "bubble.left"), ("Датчики", "thermometer"), ("Програми", "square.grid.2x2"), ("Ігри", "gamecontroller"), ("Автоматика", "wand.and.stars"), ("Енергія", "bolt"), ("Захист", "checkmark.shield"), ("Догляд", "trash"), ("Параметри", "gearshape"), ("Тиша", "ear")]
    static let notes = ["Твій Mac з першого погляду.", "Спитай, що з Mac, відповім простими словами.", "Температури, батарея й диски.", "Що працює, що стартує разом із Mac і що пора видалити.", "Графіка під твій Mac і яка гра найбільше гріє.", "Налаштуй один раз, далі все саме.", "Скільки споживає Mac і скільки це коштує.", "Захист macOS, майнери й мережа.", "Очищення, перевірка диска, збої та інтернет.", "Запуск, оновлення, вигляд і дані.", "Менше шуму, більше спокою."]
    static func subs(_ i: Int) -> [String] {
        switch i {
        case 0: return ["Зведення", "Тест режимів", "Звіт"]
        case 2: return ["Показники", "Батарея", "Диски", "Охолодження"]
        case 3: return ["Запущені", "Автозапуск", "Видалення"]
        case 4: return ["Графіка", "Статистика"]
        case 7: return ["Захист macOS", "Майнери", "Мережа"]
        case 8: return ["Очищення", "Диск", "Збої", "Інтернет"]
        case 10: return ["Оцінка", "Шумомір", "Звуки", "Тиха година"]
        default: return []
        }
    }
}

struct UpdateButton: View {
    @ObservedObject var u = Updater.shared
    var title: String {
        switch u.state {
        case .loading: return "Завантажую…"
        case .installing: return "Встановлюю…"
        case .checking: return "Перевіряю…"
        default: break
        }
        if let v = u.version { return "Оновити до \(v)" }
        if case .failed = u.state { return "Спробувати ще раз" }
        return u.state == .latest ? "Найновіша версія ✓" : "Шукати оновлення"
    }
    var why: String? { if case .failed(let s) = u.state { return s }; return nil }
    var body: some View {
        let busy = u.state == .checking || u.state == .loading || u.state == .installing
        let cols = u.version == nil ? [C.hex(0x0071E3), C.hex(0x0071E3)] : [C.hex(0x0071E3), C.hex(0x8E44EC)]
        VStack(alignment: .leading, spacing: 8) {
            if let w = why { Text(w).t(11, .regular, C.ink2).fixedSize(horizontal: false, vertical: true).padding(.horizontal, 8) }
            Button(action: { if u.version != nil { u.install() } else { u.check(quiet: false) } }) {
                Text(title).font(.system(size: 12, weight: .semibold)).foregroundColor(.white).frame(maxWidth: .infinity).frame(height: 30)
                    .background(Capsule().fill(LinearGradient(gradient: Gradient(colors: cols), startPoint: .leading, endPoint: .trailing))).contentShape(Capsule())
            }.buttonStyle(PlainButtonStyle()).disabled(busy)
        }
    }
}

struct Root: View {
    @EnvironmentObject var e: Engine
    @EnvironmentObject var nav: Nav
    @ObservedObject var th = Theme.shared
    var body: some View {
        HStack(spacing: 0) {
            VStack(alignment: .leading, spacing: 2) {
                HStack(spacing: 9) { Logo(size: 28); Text("Тихий ПК").t(15, .bold); Spacer()
                    Button(action: { nav.search = true }) { Image(systemName: "magnifyingglass").font(.system(size: 12, weight: .semibold)).foregroundColor(C.blue).frame(width: 28, height: 28).background(Circle().fill(C.field)).contentShape(Circle()) }.buttonStyle(PlainButtonStyle()).accessibilityLabel(Text("Пошук"))
                }.padding(.horizontal, 8).padding(.bottom, 14)
                ForEach(Nav.order, id: \.self) { i in
                    Button(action: { nav.go(i, 0) }) {
                        HStack(spacing: 10) { Image(systemName: Nav.secs[i].1).font(.system(size: 13, weight: .medium)).frame(width: 20).foregroundColor(nav.sec == i ? .white : C.blue); Text(Nav.secs[i].0).t(13, .medium, nav.sec == i ? .white : nil); Spacer() }
                            .padding(.horizontal, 10).frame(height: 32).background(RoundedRectangle(cornerRadius: 8, style: .continuous).fill(nav.sec == i ? C.hex(0x0071E3) : Color.clear)).contentShape(Rectangle())
                    }.buttonStyle(PlainButtonStyle())
                }
                Spacer()
                UpdateButton()
                HStack { Text("Версія \(App.version)").t(11, .regular, C.ink2); Spacer()
                    Button(action: { NSWorkspace.shared.open(App.telegram) }) { Text("Telegram").t(11, .semibold, C.blue) }.buttonStyle(PlainButtonStyle()) }.padding(.horizontal, 8).padding(.top, 8)
            }.padding(.horizontal, 12).padding(.top, 40).padding(.bottom, 14).frame(width: 206).background(C.side)
            Rectangle().fill(C.line).frame(width: 1)
            GeometryReader { g in
                Group { if nav.sec == 1 {      // чат займає всю висоту, поле вводу завжди внизу
                    VStack(alignment: .leading, spacing: 10) { header; HelperPage() }.padding(24).frame(maxWidth: .infinity, maxHeight: .infinity)
                } else { ScrollView {
                    VStack(alignment: .leading, spacing: 16) {
                        header
                        let s = visible
                        if s.count > 1 { Pick(items: s.map { ($0.0, $0.1) }, sel: nav.sub) { nav.sub = $0 }.frame(maxWidth: 560) }
                        page.id("\(nav.sec)-\(nav.sub)-\(th.look.rawValue)")
                    }.padding(24).frame(maxWidth: 1240).frame(maxWidth: .infinity)
                }.id("\(nav.sec)-\(nav.sub)") } }
                .onAppear { nav.wide = g.size.width > 900 }.onChange(of: g.size.width) { nav.wide = $0 > 900 }
            }.padding(.top, 14)
        }
        .background(Group { if th.look == .glass { ZStack { Blur(); C.bg; Ambient() } } else { C.bg } })
        .overlay(Group { if nav.search { SearchPanel() } })
        .edgesIgnoringSafeArea(.top).frame(minWidth: 860, minHeight: 600)
    }
    var header: some View {
        HStack(alignment: .top) {
            VStack(alignment: .leading, spacing: 3) { Text(Nav.secs[nav.sec].0).t(26, .bold); Text(Nav.notes[nav.sec]).t(13, .regular, C.ink2) }
            Spacer()
            ThemePick()
        }
    }
    var visible: [(Int, String)] { Nav.subs(nav.sec).enumerated().map { ($0.offset, $0.element) }.filter { nav.sec != 2 || $0.0 != 1 || Machine.laptop } }
    @ViewBuilder var page: some View {
        switch (nav.sec, nav.sub) {
        case (0, 0): HomePage()
        case (0, 1): TestPage()
        case (0, _): ReportPage()
        case (2, 0): SensorsPage()
        case (2, 1): BatteryPage()
        default: page2
        }
    }
    @ViewBuilder var page2: some View {
        switch (nav.sec, nav.sub) {
        case (2, 2): DisksPage()
        case (2, _): DustPage()
        case (3, 0): ProcsPage()
        case (3, 1): AutorunPage()
        case (3, _): UninstallPage()
        case (4, 0): GraphicsPage()
        case (4, _): GameStatsPage()
        case (5, _): AutoPage()
        case (6, _): EnergyPage()
        default: page3
        }
    }
    @ViewBuilder var page3: some View {
        switch (nav.sec, nav.sub) {
        case (7, 0): GuardPage()
        case (7, 1): MinersPage()
        case (7, _): NetPage()
        case (8, 0): CleanPage()
        case (8, 1): VolumePage()
        case (8, 2): CrashPage()
        case (8, _): SpeedPage()
        case (10, 0): ScorePage()
        case (10, 1): NoisePage()
        case (10, 2): SoundsPage()
        case (10, _): CalmPage()
        default: SettingsPage()
        }
    }
}

// ── Вікно, рядок меню, Dock ──
final class Windows: NSObject, NSApplicationDelegate, NSWindowDelegate, NSMenuDelegate {
    static let me = Windows()
    static let nav = Nav()
    var win: NSWindow!, item: NSStatusItem?, angle = 0.0, spin: Timer?

    static func fan(_ size: CGFloat, _ angle: Double, _ color: NSColor) -> NSImage {
        NSImage(size: NSSize(width: size, height: size), flipped: false) { r in
            guard let c = NSGraphicsContext.current?.cgContext else { return false }
            c.translateBy(x: size / 2, y: size / 2); c.rotate(by: CGFloat(angle)); c.translateBy(x: -size / 2, y: -size / 2)
            c.addPath(FanShape().path(in: r).cgPath); c.setFillColor(color.cgColor); c.fillPath()
            return true
        }
    }
    // Лопатей чотири, тож за чверть оберту картинка повторюється: малюємо кадри один раз і далі лише міняємо їх.
    static let frames = 18
    static let barFrames: [NSImage] = (0..<frames).map { let i = fan(16, -Double($0) / Double(frames) * .pi / 2, .black); i.isTemplate = true; return i }
    static let dockFrames: [NSImage] = (0..<frames).map { k in
        let i = NSImage(size: NSSize(width: 128, height: 128)); i.lockFocus(); icon(128, -Double(k) / Double(frames) * .pi / 2).draw(in: NSRect(x: 0, y: 0, width: 128, height: 128)); i.unlockFocus(); return i }
    static func index(_ a: Double) -> Int { let q = Double.pi / 2, m = (-a).truncatingRemainder(dividingBy: q) / q; return min(frames - 1, max(0, Int(m * Double(frames)))) }
    static func icon(_ s: CGFloat, _ angle: Double) -> NSImage {
        NSImage(size: NSSize(width: s, height: s), flipped: false) { r in
            let b = NSBezierPath(roundedRect: r.insetBy(dx: s * 0.09, dy: s * 0.09), xRadius: s * 0.19, yRadius: s * 0.19)
            NSGradient(starting: NSColor(srgbRed: 0.25, green: 0.66, blue: 1, alpha: 1), ending: NSColor(srgbRed: 0, green: 0.38, blue: 0.84, alpha: 1))?.draw(in: b, angle: -90)
            fan(s * 0.58, angle, .white).draw(in: r.insetBy(dx: s * 0.21, dy: s * 0.21))
            return true
        }
    }

    static func style() {
        guard let w = me.win else { return }
        let l = Theme.shared.look
        w.appearance = NSAppearance(named: l == .light ? .aqua : .darkAqua)
        w.isOpaque = l != .glass
        w.backgroundColor = l == .glass ? .clear : l == .light ? NSColor(srgbRed: 0.96, green: 0.96, blue: 0.97, alpha: 1) : NSColor(srgbRed: 0.086, green: 0.086, blue: 0.09, alpha: 1)
    }

    func applicationDidFinishLaunching(_ n: Notification) {
        let first = Prefs.d.object(forKey: "FirstRun") == nil
        if !App.demo {
            // Другий примірник не потрібен: показуємо вже запущений.
            let twin = NSRunningApplication.runningApplications(withBundleIdentifier: Bundle.main.bundleIdentifier ?? "-").first { $0.processIdentifier != getpid() }
            if let t = twin { t.activate(options: []); exit(0) }
            if first { Prefs.d.set(true, forKey: "FirstRun") }
        }
        menu()
        win = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 960, height: 760), styleMask: [.titled, .closable, .miniaturizable, .resizable, .fullSizeContentView], backing: .buffered, defer: false)
        win.title = "Тихий ПК"; win.titlebarAppearsTransparent = true; win.titleVisibility = .hidden
        win.isReleasedWhenClosed = false; win.delegate = self
        win.contentView = NSHostingView(rootView: Root().environmentObject(Engine.shared).environmentObject(Windows.nav))
        win.center(); if !App.demo { win.setFrameAutosaveName("main") }
        Windows.style()
        Engine.shared.start()
        if !App.demo { Stores.silence.start() }
        if App.demo { Shots.run(win); return }
        item = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        item?.button?.imagePosition = .imageLeft
        let m = NSMenu(); m.delegate = self; item?.menu = m
        spin = Timer.scheduledTimer(withTimeInterval: 0.2, repeats: true) { _ in self.frame() }
        spin?.tolerance = 0.05
        if first { Notify.ask() }
        if !CommandLine.arguments.contains("--background") { show() } else { NSApp.setActivationPolicy(.accessory) }
        if let v = Prefs.d.string(forKey: "UpdatedTo") { Prefs.d.removeObject(forKey: "UpdatedTo"); Notify.send("«Тихий ПК» оновлено", "Тепер у тебе версія \(v).") }
    }
    func show() {
        NSApp.setActivationPolicy(.regular)
        win.makeKeyAndOrderFront(nil); NSApp.activate(ignoringOtherApps: true)
        Engine.shared.fast = true
        Windows.dock(true)
    }
    func windowWillClose(_ n: Notification) { Stores.noise.stop(); Engine.shared.fast = false; NSApp.setActivationPolicy(.accessory) }
    func applicationShouldHandleReopen(_ s: NSApplication, hasVisibleWindows f: Bool) -> Bool { show(); return true }
    func applicationDidBecomeActive(_ n: Notification) { if !App.demo, win != nil, !win.isVisible, !win.isMiniaturized { show() } }

    private var lastBar = "", ticks = 0
    private func frame() {
        let e = Engine.shared
        ticks += 1
        let spinOn = Prefs.bool("BarSpin", true) && !e.eco
        if spinOn { angle -= 0.08 + 0.9 * e.s.cpu / 100 }
        let temp = Prefs.bool("BarTemp", true) ? (e.s.hot.map { " \(Int($0))°" } ?? "") : ""
        // На спокійному Mac значок оновлюється рідше, щоб сам не витрачав заряд.
        if ticks % (e.s.cpu > 30 ? 1 : 3) == 0, spinOn || temp != lastBar || ticks < 4 {
            item?.button?.image = Windows.barFrames[Windows.index(angle)]
            if temp != lastBar || ticks < 4 { item?.button?.title = temp; lastBar = temp }
        }
        if win.isVisible, win.occlusionState.contains(.visible), ticks % 5 == 0 { Windows.dock(false) }
    }
    static func bar() { me.lastBar = "-" }
    static func dock(_ force: Bool) {
        let on = Prefs.bool("DockSpin", true) && !Engine.shared.eco
        if on { NSApp.applicationIconImage = dockFrames[index(me.angle)] } else if force { NSApp.applicationIconImage = nil }
    }

    func menuNeedsUpdate(_ m: NSMenu) {
        let e = Engine.shared
        m.removeAllItems()
        func add(_ t: String, _ s: Selector?, _ on: Bool = false, _ o: Any? = nil) { let i = NSMenuItem(title: t, action: s, keyEquivalent: ""); i.target = self; i.state = on ? .on : .off; i.representedObject = o; m.addItem(i) }
        add("Процесор \(F.deg(e.s.cpuTemp)) · \(F.pct(e.s.cpu)) · \(F.watt(e.watts(e.s).0))", nil)
        if let b = e.s.battery { add("Батарея \(b.percent)%", nil) }
        if let r = e.autoReason { add("Автоматика: \(r)", nil) }
        m.addItem(.separator())
        for x in Mode.allCases where x != .power || Quiet.high { add(x.title, #selector(setMode(_:)), e.mode == x && !e.eco && !e.ai, x.rawValue) }
        m.addItem(.separator())
        add("Еко, коли немає світла", #selector(eco), e.eco); add("ШІ, для локальних моделей", #selector(ai), e.ai)
        m.addItem(.separator())
        add(Stores.silence.till.map { "Тиха година, до \(F.ua($0, "HH:mm"))" } ?? "Тиха година", #selector(calm), Stores.silence.on); add("Тихі звуки", #selector(sounds), Stores.silence.sounding)
        m.addItem(.separator())
        add("Відкрити вікно", #selector(open)); add(Updater.shared.version.map { "Оновити до \($0)" } ?? "Шукати оновлення", #selector(update)); add("Вийти", #selector(quit))
    }
    @objc func setMode(_ s: NSMenuItem) { if let r = s.representedObject as? String, let m = Mode(rawValue: r) { Engine.shared.pick(m); if Engine.shared.needAuth { show() } } }
    @objc func eco() { Engine.shared.toggleEco(); if Engine.shared.needAuth { show() } }
    @objc func ai() { Engine.shared.toggleAI() }
    @objc func calm() { Stores.silence.toggleCalm() }
    @objc func sounds() { if Stores.silence.sounding { Stores.silence.stopSounds() } else { Stores.silence.playLast() } }
    @objc func find() { show(); Windows.nav.search.toggle() }
    @objc func open() { show() }
    @objc func update() { if Updater.shared.version != nil { Updater.shared.install() } else { Updater.shared.check(quiet: false); Windows.nav.go(9, 0); show() } }
    @objc func quit() { NSApp.terminate(nil) }

    private func menu() {
        let bar = NSMenu()
        func sub(_ t: String, _ items: [(String, Selector, String)]) { let i = NSMenuItem(), m = NSMenu(title: t); for x in items { m.addItem(NSMenuItem(title: x.0, action: x.1, keyEquivalent: x.2)) }; i.submenu = m; bar.addItem(i) }
        sub("Тихий ПК", [("Сховати", #selector(NSApplication.hide(_:)), "h"), ("Вийти", #selector(NSApplication.terminate(_:)), "q")])
        sub("Редагування", [("Вирізати", #selector(NSText.cut(_:)), "x"), ("Скопіювати", #selector(NSText.copy(_:)), "c"), ("Вставити", #selector(NSText.paste(_:)), "v"), ("Вибрати все", #selector(NSText.selectAll(_:)), "a")])
        let f = NSMenuItem(), fm = NSMenu(title: "Перехід"), fi = NSMenuItem(title: "Пошук по програмі", action: #selector(find), keyEquivalent: "k")
        fi.target = self; fm.addItem(fi); f.submenu = fm; bar.addItem(f)
        sub("Вікно", [("Закрити", #selector(NSWindow.performClose(_:)), "w"), ("Згорнути", #selector(NSWindow.performMiniaturize(_:)), "m"), ("На весь екран", #selector(NSWindow.toggleFullScreen(_:)), "f")])
        NSApp.mainMenu = bar
    }
}

/// Знімки всіх сторінок для перевірки на сервері збирання: --demo <папка>.
enum Shots {
    static var detail = false
    static func run(_ w: NSWindow) {
        guard let i = CommandLine.arguments.firstIndex(of: "--demo"), i + 1 < CommandLine.arguments.count else { return }
        let dir = URL(fileURLWithPath: CommandLine.arguments[i + 1])
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        w.setFrame(NSRect(x: 0, y: 0, width: 960, height: 1150), display: true)
        w.orderFrontRegardless()
        var jobs: [(Look, Int, Int, CGFloat)] = []
        for s in 0..<Nav.secs.count { for u in 0..<max(1, Nav.subs(s).count) { jobs.append((.light, s, u, 960)) } }
        for l in [Look.dark, .glass] { for s in [0, 1, 2, 8] { jobs.append((l, s, 0, 960)) } }
        for s in [0, 1, 2] { jobs.append((.light, s, 0, 1400)) }; jobs.append((.light, 3, 2, 1400)); jobs.append((.dark, 1, 0, 1400)); jobs.append((.light, 2, 1, 1400)); jobs.append((.glass, 2, 1, 1400)); jobs.append((.dark, 2, 1, 960)); jobs.append((.light, 10, 2, 1400)); jobs.append((.dark, 10, 0, 1400)); jobs.append((.dark, 10, 1, 960)); jobs.append((.glass, 10, 2, 960)); jobs.append((.glass, 10, 3, 960))
        func save(_ v: NSView, _ name: String, wait: Bool) {
            let x = NSWindow(contentRect: NSRect(origin: .zero, size: v.fittingSize), styleMask: [.borderless], backing: .buffered, defer: false)
            x.appearance = NSAppearance(named: .aqua); x.contentView = v; x.orderFrontRegardless()
            DispatchQueue.main.asyncAfter(deadline: .now() + 12) {
                if let r = v.bitmapImageRepForCachingDisplay(in: v.bounds) { v.cacheDisplay(in: v.bounds, to: r); try? r.representation(using: .png, properties: [:])?.write(to: dir.appendingPathComponent(name + ".png")) }
                exit(0)
            }
        }
        func next() {
            guard !jobs.isEmpty else {
                Theme.shared.set(.light)
                let e = Engine.shared, d = ReportData.collect(e, e.s, "Тихий", e.procs, e.watts(e.s), e.cooling)
                try? ReportView.render(d)?.representation(using: .png, properties: [:])?.write(to: dir.appendingPathComponent("report.png"))
                save(NSHostingView(rootView: HStack(spacing: 20) { TimeGrid(value: 22 * 60) { _ in }; VStack(spacing: 14) { ForEach(Games.all.filter { $0.steam == nil }) { Cover(g: $0, w: 200) } } }.padding(20).background(C.bg)), "light-time", wait: true)
                return
            }
            let j = jobs.removeFirst()
            w.setFrame(NSRect(x: 0, y: 0, width: j.3, height: 1150), display: true)
            detail = j.3 == 960
            Theme.shared.set(j.0); Windows.nav.go(j.1, j.2)
            if j.1 == Nav.calm { Stores.silence.demo(j.2); if j.2 == 1 { ui { Stores.noise.demo() } } }
            Windows.nav.search = j.0 == .dark && j.1 == Nav.calm && j.2 == 0
            if j.0 == .glass, j.1 == 2, j.2 == 1 { Engine.shared.bat = Array(Engine.shared.bat.suffix(1)) }       // перший день: ще без історії
            Updater.shared.state = j.0 == .dark ? .failed("GitHub тимчасово обмежив запити з твоєї мережі. Спробуй за годину або вимкни VPN.") : .idle
            if j.1 == 1, j.0 == .dark, j.3 == 1400 { Stores.helper.ask("Чому гріється?", Engine.shared, Windows.nav) }
            DispatchQueue.main.asyncAfter(deadline: .now() + 0.9) {
                if let v = w.contentView, let r = v.bitmapImageRepForCachingDisplay(in: v.bounds) {
                    v.cacheDisplay(in: v.bounds, to: r)
                    try? r.representation(using: .png, properties: [:])?.write(to: dir.appendingPathComponent("\(j.0.rawValue)-\(j.1)-\(j.2)-\(Int(j.3)).png"))
                }
                next()
            }
        }
        DispatchQueue.main.asyncAfter(deadline: .now() + 1.5) { next() }
    }
}

@main
enum Main {
    static func main() {
        if let i = CommandLine.arguments.firstIndex(of: "--icon"), i + 1 < CommandLine.arguments.count { makeIcon(CommandLine.arguments[i + 1]); return }
        if CommandLine.arguments.contains("--probe") { probe(); return }
        if CommandLine.arguments.contains("--noise-test") { Mic.test(); return }
        if CommandLine.arguments.contains("--calm-test") { let p = CalmPlayer(); p.synth.target[1] = 0.7; print("rain started \(p.play())"); Thread.sleep(forTimeInterval: 2); Mic.test(); return }
        if CommandLine.arguments.contains("--update-test") { Updater.test(); return }
        let a = NSApplication.shared
        a.delegate = Windows.me
        a.setActivationPolicy(.regular)
        a.run()
    }
    static func makeIcon(_ dir: String) {
        for (s, x) in [(16, 1), (16, 2), (32, 1), (32, 2), (128, 1), (128, 2), (256, 1), (256, 2), (512, 1), (512, 2)] {
            let p = s * x
            guard let r = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: p, pixelsHigh: p, bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0) else { continue }
            NSGraphicsContext.saveGraphicsState(); NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: r)
            Windows.icon(CGFloat(p), 0.35).draw(in: NSRect(x: 0, y: 0, width: p, height: p))
            NSGraphicsContext.restoreGraphicsState()
            try? r.representation(using: .png, properties: [:])?.write(to: URL(fileURLWithPath: dir).appendingPathComponent("icon_\(s)x\(s)\(x == 2 ? "@2x" : "").png"))
        }
    }
    /// Перевірка справжнього збору даних у терміналі.
    static func probe() {
        Wear.test(); Ear.test(); CalmSynth.test(); SilenceScore.test(); Search.test()
        let s = Sampler(); _ = s.sample(); Thread.sleep(forTimeInterval: 1); let x = s.sample()
        Quiet.detect()
        print("model \(Machine.model) chip \(Machine.chip) \(Machine.os) laptop \(Machine.laptop)")
        print("cpu \(x.cpu) gpu \(x.gpu ?? -1) cpuT \(x.cpuTemp ?? -1) gpuT \(x.gpuTemp ?? -1) fans \(x.fans) W \(x.watts ?? -1)")
        print("mem \(F.ram(x.memUsed))/\(F.ram(x.memTotal)) swap \(F.bytes(x.swap)) net \(x.down)/\(x.up) disk \(x.diskR)/\(x.diskW) free \(F.bytes(x.free))/\(F.bytes(x.total))")
        print("battery \(String(describing: x.battery))")
        print("battery system \(String(describing: SystemHealth.read()))"); Sampler.dump()
        precondition(SystemHealth.find(["SPPowerDataType": [["a": 1], ["sppower_battery_health_info": ["sppower_battery_cycle_count": 225, "sppower_battery_health_maximum_capacity": "91%"]]]]) == 91, "ємність")
        print("low \(Quiet.low) high \(Quiet.high) key \(Quiet.key) ready \(Quiet.ready) current \(Quiet.current())")
        let p = Proc.list(); print("procs \(p.count) top \(AppRow.group(p).sorted { $0.cpu > $1.cpu }.prefix(4).map { "\($0.name) \($0.cpu)" })")
        for c in Guard.checks() { print("guard \(c.title): \(c.value) \(String(describing: c.ok))") }
        print("disks \(Disks.list())"); print("autorun \(Autorun.list().prefix(5).map { $0.label })"); print("conns \(Net.connections(p).prefix(4).map { "\($0.app) \($0.remotes.count)" })")
        let c = Crashes.scan(); print("crashes \(c.panics.count) \(c.apps.count)")
        let rd = ReportData.collect(Engine.shared, x, "Звичайний", p, (7, true), (nil, nil, 0))
        print("report \(rd.model) | \(rd.system.map { "\($0.name): \($0.value)" }.joined(separator: " | "))")
        for i in Cleaner.items() { let u = i.paths(); print("clean \(i.id): \(u.count), allowed \(u.filter(Cleaner.allowed).count), \(F.bytes(u.reduce(0) { $0 + sizeOf($1) }))") }
        for u in ["", "Desktop", "Desktop/Диплом.docx", "Desktop/Знімок екрана/x.png", "Library", "Library/Caches", "Documents/x/y", "Library/Keychains/x", "../x/y"] { precondition(!Cleaner.allowed(App.home.appendingPathComponent(u)), "запобіжник: \(u)") }
        // Очищення справді видаляє дозволене й не чіпає решту.
        let t = App.home.appendingPathComponent("Library/Caches/tyhyi-test/a"), keep = App.home.appendingPathComponent("tyhyi-keep")
        try? FileManager.default.createDirectory(at: t, withIntermediateDirectories: true); try? Data([1]).write(to: keep)
        let bad = Cleaner.clean(CleanItem(id: "t", title: "", note: "", paths: { [t.deletingLastPathComponent(), keep] }))
        precondition(bad == 1 && !FileManager.default.fileExists(atPath: t.path) && FileManager.default.fileExists(atPath: keep.path), "очищення")
        try? FileManager.default.removeItem(at: keep)
        // Служба з Disabled у файлі має вмикатися й вимикатися.
        precondition(Autorun.parse("disabled services = {\n\t\"a.b\" => disabled\n\t\"c.d\" => enabled\n\t\"e\" => true\n}") == ["a.b": false, "c.d": true, "e": false], "launchctl")
        let ag = App.home.appendingPathComponent("Library/LaunchAgents/test.tyhyi.agent.plist")
        try? FileManager.default.createDirectory(at: ag.deletingLastPathComponent(), withIntermediateDirectories: true)
        (["Label": "test.tyhyi.agent", "ProgramArguments": ["/bin/sleep", "60"], "Disabled": true] as NSDictionary).write(to: ag, atomically: true)
        func item() -> AutoItem? { Autorun.list().first { $0.label == "test.tyhyi.agent" } }
        precondition(item()?.on == false, "служба: початок"); let e1 = Autorun.set(item()!, true); let on1 = item()?.on; let e2 = Autorun.set(item()!, false); let on2 = item()?.on
        print("agent \(e1 ?? "ok") \(on1 == true) \(e2 ?? "ok") \(on2 == false)"); precondition(on1 == true && on2 == false, "служба")
        try? FileManager.default.removeItem(at: ag)
        // Видалення: прибирає своє, не чіпає сусіда.
        precondition(Uninstaller.owns("com.x.App.plist", "com.x.App", []) && Uninstaller.owns("TEAM.com.x.App", "com.x.App", []) && !Uninstaller.owns("com.x.Apple", "com.x.App", []) && !Uninstaller.owns("com.x.App.beta.plist", "com.x.App", ["com.x.App.beta"]), "належність")
        precondition(!Uninstaller.allowedUser(App.home.appendingPathComponent("Library/Caches")) && !Uninstaller.allowedUser(App.home.appendingPathComponent("Library/Mail/x")) && !Uninstaller.allowedUser(App.home.appendingPathComponent("Library/Caches/../Mail")) && !Uninstaller.allowedSystem(URL(fileURLWithPath: "/Library/LaunchDaemons/a'b.plist")) && !Uninstaller.allowedSystem(URL(fileURLWithPath: "/Library/LaunchDaemons/com.apple.x.plist")), "запобіжник видалення")
        let fm = FileManager.default, apps = App.home.appendingPathComponent("Applications"), li = App.home.appendingPathComponent("Library")
        func mk(_ n: String, _ id: String) { let c = apps.appendingPathComponent("\(n).app/Contents"); try? fm.createDirectory(at: c, withIntermediateDirectories: true); (["CFBundleIdentifier": id, "CFBundleShortVersionString": "1", "CFBundlePackageType": "APPL"] as NSDictionary).write(to: c.appendingPathComponent("Info.plist"), atomically: true)
            for x in ["Caches/\(id)", "Application Support/\(n)"] { try? fm.createDirectory(at: li.appendingPathComponent(x), withIntermediateDirectories: true) }; try? Data([1]).write(to: li.appendingPathComponent("Preferences/\(id).plist")) }
        mk("TyhyiTest", "test.tyhyi.one"); mk("TyhyiTestBeta", "test.tyhyi.one.beta")
        let ins = Uninstaller.apps(), one = ins.first { $0.bundle == "test.tyhyi.one" }!, lf = Uninstaller.leftovers(one, ins)
        let bad2 = Uninstaller.remove(one, lf)
        func ex(_ p: String) -> Bool { fm.fileExists(atPath: li.appendingPathComponent(p).path) }
        print("uninstall \(lf.map { $0.url.lastPathComponent }.sorted()) bad \(bad2)")
        precondition(lf.count == 3 && bad2.isEmpty && !fm.fileExists(atPath: one.url.path) && !ex("Caches/test.tyhyi.one") && !ex("Preferences/test.tyhyi.one.plist") && ex("Caches/test.tyhyi.one.beta") && ex("Application Support/TyhyiTestBeta") && fm.fileExists(atPath: apps.appendingPathComponent("TyhyiTestBeta.app").path), "видалення")
        precondition(Updater.newer("1.10", "1.9") && !Updater.newer("1.0", "1.0"))
        print("probe ok")
    }
}
