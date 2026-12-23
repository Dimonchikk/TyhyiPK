// Тихий ПК для Mac — режими, автоматика, енергія, батарея, охолодження.
import AppKit
import SwiftUI
import IOKit.pwr_mgt
import UserNotifications

enum Mode: String, CaseIterable, Identifiable {
    case veryQuiet, quiet, normal, power
    var id: String { rawValue }
    var title: String {
        switch self {
        case .veryQuiet: return "Дуже тихий"
        case .quiet: return "Тихий"
        case .normal: return "Звичайний"
        case .power: return "Потужний"
        }
    }
    var color: Color {
        switch self {
        case .veryQuiet: return C.blue
        case .quiet: return C.green
        case .normal: return C.gray
        case .power: return C.orange
        }
    }
    var note: String {
        switch self {
        case .veryQuiet: return Quiet.low
            ? "Режим малого споживання macOS, а важкі фонові програми \(Machine.apple ? "йдуть на ощадні ядра" : "отримують найнижчий пріоритет"). Найтихіше."
            : "Важкі фонові програми отримують найнижчий пріоритет, тож Mac менше гріється."
        case .quiet: return Quiet.low
            ? "Режим малого споживання macOS: процесор не розганяється до максимуму, Mac холодніший і тихіший."
            : "На цьому Mac немає режиму малого споживання, тому притишуються лише найважчі фонові програми."
        case .normal: return "Налаштування macOS без змін."
        case .power: return "Режим високої потужності macOS: вентилятори крутяться швидше, зате довгі задачі не сповільнюються."
        }
    }
}

/// Керування живленням: лише вбудовані засоби macOS (pmset, taskpolicy).
enum Quiet {
    static var low = App.demo          // є «Режим малого споживання»
    static var high = false            // є «Режим високої потужності»
    static var key = "lowpowermode"    // нові macOS на деяких Mac: powermode
    static let rule = "/etc/sudoers.d/tyhyi-pk"
    static var ready = App.demo        // дозвіл уже надано
    static var slowed: Set<Int32> = []

    static func detect() {
        if App.demo { return }
        let cap = run("/usr/bin/pmset", ["-g", "cap"]).out, cur = run("/usr/bin/pmset", ["-g", "custom"]).out
        let all = cap + cur
        high = all.contains("highpowermode") || cur.contains(" powermode")
        key = cur.contains(" powermode") ? "powermode" : "lowpowermode"
        low = all.contains("lowpowermode") || cur.contains(" powermode")
        if #available(macOS 12, *) { } else { low = false; high = false }
        ready = FileManager.default.fileExists(atPath: rule) && run("/usr/bin/sudo", ["-n", "-l", "/usr/bin/pmset", "-a", key, "1"]).code == 0
    }

    /// Режим, який треба повернути, якщо програму закриють посеред тесту.
    static var unfinished: Int?
    static func current() -> Int {
        let o = run("/usr/bin/pmset", ["-g"]).out
        for line in o.split(separator: "\n") {
            let p = line.split(separator: " ")
            if p.count >= 2, p[0] == Substring(key), let v = Int(p[1]) { return v }
        }
        return 0
    }

    /// Один раз спитати пароль і дозволити собі рівно ці команди pmset — щоб автоматика не просила пароль щоразу.
    static func authorize() -> Bool {
        let values = key == "powermode" ? ["0", "1", "2"] : ["0", "1"]
        let cmds = values.map { "/usr/bin/pmset -a \(key) \($0)" }.joined(separator: ", ")
        let line = "#\(getuid()) ALL=(root) NOPASSWD: \(cmds)"
        let sh = "t=$(/usr/bin/mktemp /tmp/tyhyi.XXXXXX) && /bin/echo '\(line)' > $t && /usr/sbin/visudo -cf $t && /bin/mkdir -p /etc/sudoers.d && /usr/bin/install -m 0440 -o root -g wheel $t \(rule); r=$?; /bin/rm -f $t; exit $r"
        let ok = runAdmin(sh, prompt: "«Тихий ПК» просить дозвіл перемикати режим живлення. Пароль потрібен лише один раз.").code == 0
        detect()
        return ok && ready
    }
    static func revoke() -> Bool { runAdmin("/bin/rm -f \(rule)", prompt: "«Тихий ПК» прибирає свій дозвіл на перемикання режиму живлення.").code == 0 }

    static func apply(_ m: Mode, procs: [Proc]) -> Bool {
        if App.demo { return true }
        var ok = true
        if low {
            let v = m == .veryQuiet || m == .quiet ? "1" : m == .power && high && key == "powermode" ? "2" : "0"
            if Int(v) != current() { ok = ready && run("/usr/bin/sudo", ["-n", "/usr/bin/pmset", "-a", key, v]).code == 0 }
        }
        if ok, m == .veryQuiet || (m == .quiet && !low) { slowHeavy(procs) } else { restore() }
        return ok
    }

    /// Важкі програми користувача, з якими він зараз не працює, — на ощадні ядра. Дія зворотна.
    static func slowHeavy(_ procs: [Proc]) {
        let front = NSWorkspace.shared.frontmostApplication?.processIdentifier ?? 0
        let frontApp = procs.first { $0.pid == front }?.app
        for p in procs where p.cpu > 25 && p.mine && !p.system && p.app != frontApp && p.pid != getpid() && !slowed.contains(p.pid) {
            if run("/usr/sbin/taskpolicy", ["-b", "-p", "\(p.pid)"]).code == 0 { slowed.insert(p.pid) }
        }
        if let a = frontApp { for p in procs where p.app == a && slowed.contains(p.pid) { unslow(p.pid) } }
    }
    static func unslow(_ pid: Int32) { run("/usr/sbin/taskpolicy", ["-B", "-p", "\(pid)"]); slowed.remove(pid) }
    static func restore() { for p in slowed { unslow(p) } }
}

struct Proc: Identifiable {
    var pid: Int32, cpu: Double, mem: Double, path: String, mine: Bool
    var id: Int32 { pid }
    var app: String {
        for c in path.split(separator: "/") where c.hasSuffix(".app") { return String(c.dropLast(4)) }
        return (path as NSString).lastPathComponent
    }
    var system: Bool { ["/System/", "/usr/libexec/", "/usr/sbin/", "/sbin/", "/Library/Apple/"].contains { path.hasPrefix($0) } }

    static func list() -> [Proc] {
        if App.demo {
            return [("/Applications/Safari.app/Contents/MacOS/Safari", 6.1, 1.4), ("/Applications/Telegram.app/Contents/MacOS/Telegram", 2.2, 0.5),
                    ("/Applications/Xcode.app/Contents/MacOS/Xcode", 31.0, 2.1), ("/System/Library/CoreServices/Finder.app/Contents/MacOS/Finder", 0.4, 0.2),
                    ("/Applications/Spotify.app/Contents/MacOS/Spotify", 1.8, 0.4)].enumerated().map {
                Proc(pid: Int32($0.offset + 500), cpu: $0.element.1, mem: $0.element.2 * 1e9, path: $0.element.0, mine: true) }
        }
        let me = "\(getuid())"
        return run("/bin/ps", ["-Axo", "pid=,uid=,pcpu=,rss=,comm="]).out.split(separator: "\n").compactMap { l in
            let f = l.split(separator: " ", maxSplits: 4, omittingEmptySubsequences: true)
            guard f.count == 5, let pid = Int32(f[0]), let c = Double(f[2]), let m = Double(f[3]) else { return nil }
            return Proc(pid: pid, cpu: c, mem: m * 1024, path: f[4].trimmingCharacters(in: .whitespaces), mine: f[1] == me)
        }
    }
}

struct AppRow: Identifiable {
    var name: String, cpu: Double, mem: Double, pids: [Int32], system: Bool, bundle: String?
    var id: String { name }
    static func group(_ ps: [Proc]) -> [AppRow] {
        Dictionary(grouping: ps, by: { $0.app }).map { k, v in
            var b: String?
            if let p = v.first(where: { $0.path.contains(".app/") })?.path, let r = p.range(of: ".app/") { b = String(p[..<r.lowerBound]) + ".app" }
            return AppRow(name: k, cpu: v.reduce(0) { $0 + $1.cpu }, mem: v.reduce(0) { $0 + $1.mem }, pids: v.map { $0.pid },
                          system: v.allSatisfy { $0.system || !$0.mine }, bundle: b)
        }
    }
}

struct DayStat: Codable { var kwh = 0.0, sec = 0.0, maxTemp = 0.0 }
struct GameStat: Codable { var name = "", sec = 0.0, tempSum = 0.0, maxTemp = 0.0, quiet = false }
struct HeatDay: Codable { var idleSum = 0.0, idleN = 0.0, loadSum = 0.0, loadN = 0.0 }
struct BatPoint: Codable { var day = "", health = 0.0, cycles = 0, design = 0 }

final class Engine: ObservableObject {
    static let shared = Engine()
    @Published var s = Snapshot()
    @Published var history: [(Date, Double?, Double?)] = []      // 10 хвилин температур
    @Published var userMode = Mode(rawValue: Prefs.str("Mode", "normal")) ?? .normal
    @Published var mode: Mode = .normal
    @Published var autoReason: String?
    @Published var eco = Prefs.bool("Eco", false)
    @Published var ai = false
    @Published var procs: [Proc] = []
    @Published var days: [String: DayStat] = [:]
    @Published var games: [String: GameStat] = [:]
    @Published var heat: [String: HeatDay] = [:]
    @Published var bat: [BatPoint] = []
    @Published var needAuth = false
    @Published var modeError: String?
    @Published var awake = false
    @Published var ready = false
    var watchProcs = false                 // відкрито список програм
    var fast = false                       // відкрите вікно: частіше оновлювати

    private let sampler = Sampler(), q = DispatchQueue(label: "sampler", qos: .utility)
    private var timer: DispatchSourceTimer?
    private var tick = 0, applying = false, want: Mode = .normal
    private var hotSince: Date?, overheated = false, downSince: Date?, quietSince: Date?
    private var held: String?              // автоматика, яку людина щойно відхилила ручним вибором
    private var awakeID: IOPMAssertionID = 0
    private var lastSave = Date(), lastAdd: Date?

    func start() {
        days = loadJSON("energy.json", [:]); games = loadJSON("games.json", [:]); heat = loadJSON("cooling.json", [:]); bat = loadJSON("battery.json", [])
        if App.demo { demo(); return }
        q.async {
            Quiet.detect()
            _ = self.sampler.sample()
            let ps = Proc.list(), low = Quiet.current()
            ui {
                self.procs = ps
                self.ready = true
                self.mode = low == 1 ? .quiet : .normal
                if Prefs.d.object(forKey: "Mode") == nil { self.userMode = self.mode }     // перший запуск: нічого не міняємо
                self.want = self.mode
                self.evaluate()
            }
        }
        let t = DispatchSource.makeTimerSource(queue: q)
        t.schedule(deadline: .now() + 1.5, repeating: 2)
        t.setEventHandler { [weak self] in self?.step() }
        t.resume()
        timer = t
        NotificationCenter.default.addObserver(forName: NSApplication.willTerminateNotification, object: nil, queue: nil) { _ in self.quit() }
    }

    private func step() {
        tick += 1
        let slow = !fast && (eco ? tick % 5 != 0 : tick % 2 != 0)
        if slow { return }
        let snap = sampler.sample()
        let ps: [Proc]? = tick % (watchProcs ? 2 : 10) == 0 ? Proc.list() : nil
        ui { self.take(snap, ps) }
    }

    private func take(_ snap: Snapshot, _ ps: [Proc]?) {
        s = snap
        if let p = ps { procs = p }
        history.append((snap.time, snap.cpuTemp, snap.gpuTemp))
        history.removeAll { snap.time.timeIntervalSince($0.0) > 600 }
        account(snap)
        evaluate()
        if want == .veryQuiet, ps != nil { let p = procs; q.async { Quiet.slowHeavy(p) } }
        Summary.check(self)
        Updater.shared.tick(self)
    }

    // ── Режими ──
    func pick(_ m: Mode) {
        eco = false; Prefs.d.set(false, forKey: "Eco"); ai = false
        userMode = m; Prefs.d.set(m.rawValue, forKey: "Mode")
        held = autoReason
        evaluate()
    }
    func toggleEco() { eco.toggle(); if eco { ai = false }; Prefs.d.set(eco, forKey: "Eco"); evaluate() }
    func toggleAI() { ai.toggle(); if ai { eco = false; Prefs.d.set(false, forKey: "Eco") }; evaluate() }

    func evaluate() {
        guard ready else { return }
        overheat()
        let game = Games.running(procs)
        let a = automatic(game)
        autoReason = a?.1
        if held != nil, held != autoReason { held = nil }
        var m = userMode
        if eco { m = .veryQuiet } else if Stores.silence.on, held == nil || overheated { m = .quiet } else if ai { m = Quiet.high ? .power : .normal } else if let a = a, held == nil || overheated { m = a.0 }
        want = m
        keepAwake()
        apply()
    }

    private func automatic(_ game: String?) -> (Mode, String)? {
        if overheated { return (.quiet, "Mac перегрівся") }
        if Stores.silence.on { return (.quiet, "тиха година") }
        if Prefs.bool("AutoGame", false), let g = game { return (games[g]?.quiet == true ? .quiet : autoMode("GameMode", .normal), "запущено гру \(g)") }
        if Prefs.bool("AutoAI", false), AIWatch.busy(procs) { return (Quiet.high ? .power : .normal, "працює ШІ-модель") }
        if Prefs.bool("AutoBattery", false), let b = s.battery, !b.plugged { return (autoMode("BatteryMode", .quiet), "Mac від батареї") }
        if Prefs.bool("AutoNight", false), night() { return (autoMode("NightMode", .quiet), "ніч") }
        return nil
    }
    private func autoMode(_ k: String, _ def: Mode) -> Mode { Mode(rawValue: Prefs.str(k, def.rawValue)) ?? def }
    private func night() -> Bool {
        let c = Calendar.current.dateComponents([.hour, .minute], from: Date())
        let now = (c.hour ?? 0) * 60 + (c.minute ?? 0), a = Int(Prefs.num("NightFrom", 1320)), b = Int(Prefs.num("NightTo", 420))
        return a <= b ? now >= a && now < b : now >= a || now < b
    }
    private func overheat() {
        guard Prefs.bool("AutoHeat", true), let t = s.hot else { overheated = false; hotSince = nil; return }
        let limit = Prefs.num("HeatLimit", 98)
        if t >= limit { if hotSince == nil { hotSince = Date() }; if Date().timeIntervalSince(hotSince!) > 10 { overheated = true } }
        else { hotSince = nil; if t < limit - 15 { overheated = false } }
    }

    private func apply() {
        guard want != mode, !applying, !App.demo else { if App.demo { mode = want }; return }
        if Quiet.low && !Quiet.ready { needAuth = true; return }
        applying = true
        let m = want, p = procs
        q.async {
            let ok = Quiet.apply(m, procs: p)
            ui {
                self.applying = false
                if ok { self.mode = m; self.modeError = nil }
                else { self.modeError = "macOS не дала перемкнути режим. Надай дозвіл ще раз."; Quiet.ready = false; self.needAuth = true }
            }
        }
    }
    func authorize() {
        bg {
            let ok = Quiet.authorize()
            ui { self.needAuth = !ok; self.modeError = ok ? nil : "Дозвіл не надано, тому режим не змінено."; if ok { self.evaluate() } }
        }
    }

    // ── Не засинати ──
    private func keepAwake() {
        var need = ai
        if Prefs.bool("AwakeDownload", false) {
            if s.down > 500_000 { quietSince = nil; if downSince == nil { downSince = Date() } }
            else { if quietSince == nil { quietSince = Date() }; if Date().timeIntervalSince(quietSince!) > 120 { downSince = nil } }
            if let d = downSince, Date().timeIntervalSince(d) > 20 { need = true }
        }
        guard need != awake, !App.demo else { return }
        if need {
            awake = IOPMAssertionCreateWithName(kIOPMAssertionTypePreventUserIdleSystemSleep as CFString, IOPMAssertionLevel(kIOPMAssertionLevelOn), "Тихий ПК" as CFString, &awakeID) == kIOReturnSuccess
        } else { IOPMAssertionRelease(awakeID); awake = false }
    }

    func quit() {
        if App.demo { return }
        save()
        if let v = Quiet.unfinished { run("/usr/bin/sudo", ["-n", "/usr/bin/pmset", "-a", Quiet.key, "\(v)"]) }
        Quiet.restore()
        // Режим, який увімкнула сама автоматика, після виходу не лишаємо.
        if mode != userMode, !eco { _ = Quiet.apply(userMode == .veryQuiet ? .quiet : userMode, procs: []) }
        Quiet.restore()
    }

    // ── Облік: енергія, ігри, охолодження, батарея ──
    var tariff: Double { Prefs.num("Tariff", 4.32) }
    /// Споживання зараз: виміряне, а якщо датчика немає — приблизне.
    func watts(_ x: Snapshot) -> (Double, Bool) {
        if let w = x.watts { return (w, true) }
        return ((Machine.laptop ? 5 : 8) + (Machine.apple ? 22 : 45) * x.cpu / 100, false)
    }
    private func account(_ x: Snapshot) {
        let k = F.day(x.time)
        var d = days[k] ?? DayStat()
        d.maxTemp = max(d.maxTemp, x.hot ?? 0)
        if let l = lastAdd {
            let dt = x.time.timeIntervalSince(l)
            if dt > 0, dt < 25 {        // довша перерва — сон
                let plugged = x.battery?.plugged ?? true
                d.kwh += watts(x).0 / (plugged ? 0.88 : 1) * dt / 3.6e6
                d.sec += dt
                if let g = Games.running(procs), let t = x.hot {
                    var st = games[g] ?? GameStat(name: g)
                    st.name = g; st.sec += dt; st.tempSum += t * dt; st.maxTemp = max(st.maxTemp, t)
                    games[g] = st
                }
                if let t = x.cpuTemp, x.cpu < 12 || x.cpu > 60 {
                    var h = heat[k] ?? HeatDay()
                    if x.cpu < 12 { h.idleSum += t * dt; h.idleN += dt } else { h.loadSum += t * dt; h.loadN += dt }
                    heat[k] = h
                }
            }
        }
        lastAdd = x.time
        days[k] = d
        if let b = x.battery, let h = b.health { note(b, h, k) }
        if Date().timeIntervalSince(lastSave) > 60 { save() }
    }
    private func note(_ b: BatteryInfo, _ h: Double, _ day: String) {
        if let l = bat.last, h - l.health > 12 || (l.cycles > 30 && b.cycles < l.cycles / 2) { bat = []; Prefs.d.set(day, forKey: "BatReplaced") }      // поставили нову батарею
        if bat.last?.day == day { bat[bat.count - 1] = BatPoint(day: day, health: h, cycles: b.cycles, design: b.designMah) }
        else { bat.append(BatPoint(day: day, health: h, cycles: b.cycles, design: b.designMah)) }
    }
    func save() {
        lastSave = Date()
        let old = F.day(Date().addingTimeInterval(-400 * 86400))
        days = days.filter { $0.key >= old }; heat = heat.filter { $0.key >= old }
        saveJSON("energy.json", days); saveJSON("games.json", games); saveJSON("cooling.json", heat); saveJSON("battery.json", bat)
    }

    func kwh(last n: Int, before: Int = 0) -> Double {
        (0..<n).reduce(0) { $0 + (days[F.day(Date().addingTimeInterval(-Double($1 + before) * 86400))]?.kwh ?? 0) }
    }
    var monthKwh: Double { let p = String(F.day(Date()).prefix(7)); return days.filter { $0.key.hasPrefix(p) }.reduce(0) { $0 + $1.value.kwh } }
    var monthForecast: Double? {
        let p = String(F.day(Date()).prefix(7)), n = days.filter { $0.key.hasPrefix(p) && $0.value.sec > 0 }.count
        guard n >= 3, let len = Calendar.current.range(of: .day, in: .month, for: Date())?.count else { return nil }
        let passed = Calendar.current.component(.day, from: Date())
        return monthKwh / Double(passed) * Double(len)
    }

    /// Наскільки гарячіший Mac при тому самому навантаженні проти перших тижнів: (різниця під навантаженням, у спокої).
    var cooling: (load: Double?, idle: Double?, days: Int) {
        let keys = heat.keys.sorted()
        guard keys.count >= 14 else { return (nil, nil, keys.count) }
        func avg(_ ks: ArraySlice<String>, _ load: Bool) -> Double? {
            let v = ks.compactMap { heat[$0] }
            let n = v.reduce(0) { $0 + (load ? $1.loadN : $1.idleN) }, sum = v.reduce(0) { $0 + (load ? $1.loadSum : $1.idleSum) }
            return n > 600 ? sum / n : nil
        }
        func diff(_ l: Bool) -> Double? { if let a = avg(keys.prefix(7), l), let b = avg(keys.suffix(7), l) { return b - a }; return nil }
        return (diff(true), diff(false), keys.count)
    }

    private func demo() {
        s = Demo.snapshot; ready = true; mode = .quiet; userMode = .quiet; procs = Proc.list()
        for i in 0..<120 { history.append((Date().addingTimeInterval(Double(i - 120) * 5), 46 + 5 * sin(Double(i) / 9), 42 + 3 * cos(Double(i) / 11))) }
        for i in 0..<20 { days[F.day(Date().addingTimeInterval(-Double(i) * 86400))] = DayStat(kwh: 0.05 + 0.03 * abs(sin(Double(i))), sec: 21000, maxTemp: 71) }
        for i in 0..<9 { bat.append(BatPoint(day: F.day(Date().addingTimeInterval(Double(i - 8) * 30 * 86400)), health: 96 - Double(i) * 0.62, cycles: 60 + i * 19, design: 4563)) }
        games = ["Minecraft": GameStat(name: "Minecraft", sec: 15000, tempSum: 15000 * 72, maxTemp: 84), "Hades": GameStat(name: "Hades", sec: 5200, tempSum: 5200 * 66, maxTemp: 75)]
    }
}

enum AIWatch {
    /// Чи завантажено локальну модель (сама відкрита Ollama без моделі не рахується).
    static func busy(_ ps: [Proc]) -> Bool {
        ps.contains { p in
            let n = (p.path as NSString).lastPathComponent.lowercased()
            if n == "llama-server" || n == "llama-cli" || n.hasPrefix("mlx_lm") { return true }
            return p.mem > 1.5e9 && (n.contains("ollama") || p.path.contains("LM Studio.app") || p.path.contains(".lmstudio/"))
        }
    }
}

enum Notify {
    static func ask() { if !App.demo { UNUserNotificationCenter.current().requestAuthorization(options: [.alert, .sound]) { _, _ in } } }
    static func send(_ title: String, _ text: String) {
        if App.demo { return }
        let c = UNMutableNotificationContent()
        c.title = title; c.body = text
        UNUserNotificationCenter.current().add(UNNotificationRequest(identifier: UUID().uuidString, content: c, trigger: nil))
    }
}

/// Підсумок тижня — у неділю ввечері.
enum Summary {
    static func text(_ e: Engine) -> String {
        let k = e.kwh(last: 7)
        let v = (0..<7).compactMap { e.days[F.day(Date().addingTimeInterval(-Double($0) * 86400))] }
        return "Працював \(F.time(v.reduce(0) { $0 + $1.sec })), найвища температура \(F.deg(v.map { $0.maxTemp }.max())), електрика \(F.energy(k)) ≈ \(F.n(k * e.tariff, 2)) ₴."
    }
    static func check(_ e: Engine) {
        guard Prefs.bool("Weekly", true) else { return }
        let c = Calendar(identifier: .gregorian).dateComponents([.weekday, .hour], from: Date()), d = F.day(Date())
        guard c.weekday == 1, (c.hour ?? 0) >= 19, Prefs.str("WeeklyLast", "") != d else { return }
        Prefs.d.set(d, forKey: "WeeklyLast")
        Notify.send("Підсумок тижня", text(e))
    }
}
