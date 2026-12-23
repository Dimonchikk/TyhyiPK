// Тихий ПК для Mac — очищення, захист, мережа, автозапуск, диски, збої, ігри, інтернет.
import AppKit
import SwiftUI
import Darwin
import ImageIO

// ── Очищення ──
struct CleanItem: Identifiable {
    var id: String, title: String, note: String, big = false
    var paths: () -> [URL]
    var trash = false            // у Кошик замість видалення
    var open: () -> [String] = { [] }     // запущені програми, через які пункт пропускається
    var size: Double = -1
    var waiting: [String] = []
}

enum Cleaner {
    static let lib = App.home.appendingPathComponent("Library")
    static func h(_ p: String) -> URL { App.home.appendingPathComponent(p) }
    static func inside(_ ps: [String]) -> [URL] { ps.flatMap { children(h($0)) } }

    static let browsers = [("com.google.Chrome", "Google"), ("com.brave.Browser", "BraveSoftware"), ("org.mozilla.firefox", "Firefox"),
                           ("com.microsoft.edgemac", "Microsoft Edge"), ("com.operasoftware.Opera", "com.operasoftware.Opera"), ("company.thebrowser.Browser", "company.thebrowser.Browser")]
    static let dev = ["Homebrew", "pip", "Yarn", "CocoaPods", "go-build", "org.swift.swiftpm", "ms-playwright", "node-gyp", "typescript", "pnpm", "JetBrains"]

    static func running(_ id: String) -> Bool { !NSRunningApplication.runningApplications(withBundleIdentifier: id).isEmpty }

    /// Кеші звичайних програм: без системних (com.apple), без запущених програм, без браузерів та інструментів розробника.
    static func appCaches() -> [URL] {
        let skip = Set(browsers.map { $0.1 } + dev + ["CloudKit", "GeoServices", "FamilyCircle", "PassKit", Bundle.main.bundleIdentifier ?? "-"])
        let live = Set(NSWorkspace.shared.runningApplications.flatMap { [$0.bundleIdentifier, $0.localizedName].compactMap { $0 } })
        return children(lib.appendingPathComponent("Caches")).filter { u in
            let n = u.lastPathComponent
            return !n.hasPrefix("com.apple") && !n.hasPrefix(".") && !skip.contains(n) && !live.contains { n == $0 || n.hasPrefix($0 + ".") }
        }
    }
    /// Програми на Electron і Chromium (Discord, Slack, VS Code, Notion…) впізнаємо за папками «Code Cache» і «GPUCache».
    static let webDirs = ["Cache", "Code Cache", "GPUCache", "DawnCache", "DawnGraphiteCache", "DawnWebGPUCache", "CachedData", "CachedExtensionVSIXs", "Service Worker/CacheStorage", "Service Worker/ScriptCache", "Crashpad/completed", "logs"]
    static func electronApps() -> [URL] {
        let skip = Set(browsers.map { $0.1 } + ["Google", "BraveSoftware", "Microsoft Edge", "Arc", "Firefox", "TyhyiPK"])
        return children(lib.appendingPathComponent("Application Support")).filter { u in
            !skip.contains(u.lastPathComponent) && !u.lastPathComponent.hasPrefix("com.apple") && FileManager.default.fileExists(atPath: u.appendingPathComponent("GPUCache").path) && FileManager.default.fileExists(atPath: u.appendingPathComponent("Code Cache").path)
        }
    }
    static func alive(_ folder: String) -> String? {
        let f = folder.lowercased()
        return NSWorkspace.shared.runningApplications.first { a in
            let n = (a.localizedName ?? "").lowercased(), b = (a.bundleIdentifier ?? "").lowercased()
            return n == f || b.hasSuffix("." + f.replacingOccurrences(of: " ", with: "")) || (f == "code" && b == "com.microsoft.vscode")
        }?.localizedName
    }
    static func electron() -> [URL] { electronApps().filter { alive($0.lastPathComponent) == nil }.flatMap { a in webDirs.flatMap { children(a.appendingPathComponent($0)) } } }

    /// Профілі браузерів на Chromium: кеш сайтів, який браузер тримає поза папкою Caches.
    static let profiles = [("com.google.Chrome", "Google/Chrome"), ("com.brave.Browser", "BraveSoftware/Brave-Browser"), ("com.microsoft.edgemac", "Microsoft Edge"), ("company.thebrowser.Browser", "Arc/User Data"), ("com.operasoftware.Opera", "com.operasoftware.Opera"), ("com.openai.atlas", "com.openai.atlas/browser-data/host")]
    static func siteCache() -> [URL] {
        profiles.filter { !running($0.0) }.flatMap { b -> [URL] in
            let root = lib.appendingPathComponent("Application Support/" + b.1)
            let dirs = [root] + children(root).filter { $0.lastPathComponent == "Default" || $0.lastPathComponent.hasPrefix("Profile ") }
            return dirs.flatMap { d in webDirs.filter { $0 != "logs" }.flatMap { children(d.appendingPathComponent($0)) } } + ["GrShaderCache", "ShaderCache", "GraphiteDawnCache", "component_crx_cache", "extensions_crx_cache"].flatMap { children(root.appendingPathComponent($0)) }
        }
    }
    static func openNames(_ ids: [String]) -> [String] { ids.compactMap { NSRunningApplication.runningApplications(withBundleIdentifier: $0).first?.localizedName } }

    static func telegram() -> [URL] {
        if !openNames(["ru.keepcoder.Telegram", "com.tdesktop.Telegram", "org.telegram.desktop"]).isEmpty { return [] }
        var r: [URL] = []
        for g in children(lib.appendingPathComponent("Group Containers")) where g.lastPathComponent.hasSuffix("ru.keepcoder.Telegram") {
            for v in children(g) { for a in children(v) where a.lastPathComponent.hasPrefix("account-") { r += children(a.appendingPathComponent("postbox/media")) } }
        }
        let t = lib.appendingPathComponent("Application Support/Telegram Desktop/tdata/user_data")
        return r + ["cache", "media_cache"].flatMap { children(t.appendingPathComponent($0)) }
    }
    /// Кеш програм з App Store: кожна тримає його у своїй закритій папці.
    static func storeCaches() -> [URL] {
        children(lib.appendingPathComponent("Containers")).filter { u in let n = u.lastPathComponent; return !n.hasPrefix("com.apple.") && !running(n) }.flatMap { children($0.appendingPathComponent("Data/Library/Caches")) }
    }
    static func old(_ dir: String, _ ext: [String], days: Double, prefix: [String] = []) -> [URL] {
        let t = Date().addingTimeInterval(-days * 86400)
        return children(h(dir)).filter { u in
            ext.contains(u.pathExtension.lowercased()) && (prefix.isEmpty || prefix.contains { u.lastPathComponent.hasPrefix($0) })
                && ((try? u.resourceValues(forKeys: [.contentModificationDateKey]))?.contentModificationDate ?? Date()) < t
        }
    }
    static let shotNames = ["Знімок екрана", "Screenshot", "Screen Shot", "Снимок экрана"]
    static func installers() -> [URL] {
        let old = Date().addingTimeInterval(-30 * 86400)
        return children(h("Downloads")).filter {
            ["dmg", "pkg", "mpkg", "xip"].contains($0.pathExtension.lowercased())
                && ((try? $0.resourceValues(forKeys: [.contentModificationDateKey]))?.contentModificationDate ?? Date()) < old
        }
    }

    static func items() -> [CleanItem] {
        [
            CleanItem(id: "caches", title: "Кеш програм", note: "Програми створять його знову. Запущені програми не зачіпаються.", paths: { appCaches() + electron() }, open: { electronApps().compactMap { alive($0.lastPathComponent) } }),
            CleanItem(id: "browsers", title: "Кеш браузерів", note: "Паролі, вкладки й історія лишаються. Відкриті браузери пропускаються.", paths: {
                browsers.filter { !running($0.0) }.flatMap { children(lib.appendingPathComponent("Caches/\($0.1)")) } + siteCache() + (running("com.apple.Safari") ? [] : inside(["Library/Containers/com.apple.Safari/Data/Library/Caches"])) },
                open: { openNames(browsers.map { $0.0 } + ["com.apple.Safari", "com.openai.atlas"]) }),
            CleanItem(id: "telegram", title: "Telegram: завантажені фото й відео", note: "Чати лишаються. Медіа Telegram завантажить знову, коли відкриєш їх.", paths: telegram, open: { openNames(["ru.keepcoder.Telegram", "com.tdesktop.Telegram", "org.telegram.desktop"]) }),
            CleanItem(id: "store", title: "Кеш програм з App Store", note: "WhatsApp, Pages та інші. Документи цих програм не зачіпаються.", paths: storeCaches),
            CleanItem(id: "mail", title: "Відкриті вкладення Пошти", note: "Тимчасові копії. Самі листи з вкладеннями лишаються.", paths: { running("com.apple.mail") ? [] : inside(["Library/Containers/com.apple.mail/Data/Library/Mail Downloads"]) }, open: { openNames(["com.apple.mail"]) }),
            CleanItem(id: "games", title: "Журнали й кеш ігор", note: "Minecraft, Epic Games, Riot. Світи й збереження не зачіпаються.", paths: {
                inside(["Library/Application Support/minecraft/logs", "Library/Application Support/minecraft/crash-reports", "Library/Application Support/Epic/EpicGamesLauncher/Saved/Logs", "Library/Application Support/Epic/EpicGamesLauncher/Saved/webcache"]) }),
            CleanItem(id: "logs", title: "Журнали програм", note: "Старі записи про роботу програм.", paths: { children(lib.appendingPathComponent("Logs")).filter { $0.lastPathComponent != "DiagnosticReports" } }),
            CleanItem(id: "crash", title: "Звіти про збої", note: "Після очищення сторінка «Збої» стане порожньою.", paths: { inside(["Library/Logs/DiagnosticReports"]) }),
            CleanItem(id: "video", title: "Кеш відеоредакторів", note: "Premiere, After Effects, CapCut. Проєкти й відео не зачіпаються.", paths: {
                inside(["Library/Application Support/Adobe/Common/Media Cache Files", "Library/Application Support/Adobe/Common/Media Cache", "Movies/CapCut/User Data/Cache"]) }),
            CleanItem(id: "music", title: "Кеш Spotify і Steam", note: "Музика для слухання без інтернету може завантажитися знову.", paths: {
                (running("com.spotify.client") ? [] : inside(["Library/Application Support/Spotify/PersistentCache"]))
                    + (running("com.valvesoftware.steam") ? [] : inside(["Library/Application Support/Steam/appcache/httpcache", "Library/Application Support/Steam/logs"])) }, open: { openNames(["com.spotify.client", "com.valvesoftware.steam"]) }),
            CleanItem(id: "dev", title: "Кеш розробника", note: "Homebrew, npm, pip, Gradle, Cargo та інші: завантажаться знову, коли будуть потрібні.", paths: {
                dev.map { lib.appendingPathComponent("Caches/\($0)") } + inside([".npm/_cacache", ".npm/_logs", ".gradle/caches", ".cache/pip", ".cache/yarn", ".cache/uv", ".cache/puppeteer", ".cache/ms-playwright", ".cache/pre-commit", ".bun/install/cache", ".cargo/registry/cache", ".nuget/packages", "Library/pnpm/store"]) }),
            CleanItem(id: "derived", title: "Xcode: проміжні файли", note: "Перше збирання проєкту після цього буде довшим.", big: true, paths: {
                running("com.apple.dt.Xcode") ? [] : inside(["Library/Developer/Xcode/DerivedData"]) }),
            CleanItem(id: "support", title: "Xcode: файли для старих iPhone", note: "Xcode завантажить потрібні знову, коли підключиш пристрій.", big: true, paths: {
                running("com.apple.dt.Xcode") ? [] : inside(["Library/Developer/Xcode/iOS DeviceSupport", "Library/Developer/CoreSimulator/Caches"]) }),
            CleanItem(id: "gemini", title: "Chrome: вбудована ШІ-модель", note: "Модель Gemini Nano, кілька ГБ. Chrome може завантажити її знову, якщо не вимкнути це в його налаштуваннях.", big: true, paths: {
                running("com.google.Chrome") ? [] : inside(["Library/Application Support/Google/Chrome/OptGuideOnDeviceModel"]) }, open: { openNames(["com.google.Chrome"]) }),
            CleanItem(id: "ios", title: "Файли оновлень iPhone та iPad", note: "Лишаються після оновлення через кабель. Резервні копії не зачіпаються.", big: true, paths: {
                inside(["Library/iTunes/iPhone Software Updates", "Library/iTunes/iPad Software Updates"]) }),
            CleanItem(id: "archives", title: "Старі архіви в «Завантаженнях»", note: ".zip, .rar і .7z, старші за 2 місяці. Підуть у Кошик.", big: true, paths: { old("Downloads", ["zip", "rar", "7z", "gz", "tar"], days: 60) }, trash: true),
            CleanItem(id: "partial", title: "Недозавантажені файли", note: "Обірвані завантаження, старші за тиждень. Підуть у Кошик.", big: true, paths: { old("Downloads", ["crdownload", "part", "download", "partial", "opdownload"], days: 7) }, trash: true),
            CleanItem(id: "shots", title: "Старі знімки екрана на столі", note: "Старші за місяць. Підуть у Кошик. Якщо стіл в iCloud, зникнуть і на інших пристроях.", big: true, paths: { old("Desktop", ["png", "jpg", "mov"], days: 30, prefix: shotNames) }, trash: true),
            CleanItem(id: "installers", title: "Старі інсталятори в «Завантаженнях»", note: ".dmg і .pkg, старші за місяць. Підуть у Кошик, звідки їх можна повернути.", big: true, paths: installers, trash: true),
        ].map { i in
            var x = i
            if App.demo {
                x.size = ["caches": 2.1e9, "browsers": 1.3e9, "telegram": 4.8e9, "store": 6.1e8, "logs": 8e7, "music": 6.2e8, "dev": 1.9e9, "derived": 1.1e10, "gemini": 4.2e9, "archives": 2.7e9, "shots": 3.4e8, "installers": 3.2e9][i.id] ?? 0
                if i.id == "browsers" { x.waiting = ["Google Chrome"] }
            }
            return x
        }
    }

    /// Запобіжник: видаляється лише те, що лежить глибоко в домашній папці й не є посиланням.
    static func allowed(_ u: URL) -> Bool {
        let base = App.home.standardizedFileURL.path + "/", p = u.standardizedFileURL.path
        guard p.hasPrefix(base), !p.contains("/../") else { return false }
        let rel = p.dropFirst(base.count).split(separator: "/")
        guard rel.count >= 2, let top = rel.first, ["Library", "Downloads", "Movies", "Desktop", ".npm", ".gradle", ".cache", ".bun", ".cargo", ".nuget"].contains(String(top)) else { return false }
        if top == "Library" && rel.count < 3 { return false }
        if top == "Desktop" { return rel.count == 2 && shotNames.contains { rel[1].hasPrefix($0) } }
        if ["Documents", "Desktop", "Keychains", "Mobile Documents", "Mail", "Messages", "Photos"].contains(String(rel[1])) { return false }
        // Жодна папка на шляху не має бути посиланням кудись назовні.
        return u.deletingLastPathComponent().resolvingSymlinksInPath().path.hasPrefix(App.home.resolvingSymlinksInPath().path + "/")
    }

    /// Повертає, скільки не вдалося прибрати.
    static func clean(_ i: CleanItem) -> Int {
        var bad = 0
        for u in i.paths() where FileManager.default.fileExists(atPath: u.path) {
            guard allowed(u) else { bad += 1; continue }
            do { if i.trash { try FileManager.default.trashItem(at: u, resultingItemURL: nil) } else { try FileManager.default.removeItem(at: u) } } catch { bad += 1 }
        }
        return bad
    }

    /// Великі файли в папках користувача: людина сама вирішує, що з ними робити.
    static func bigFiles() -> [(URL, Double)] {
        if App.demo { return [(h("Movies/Відпустка.mov"), 6.3e9), (h("Downloads/ubuntu-26.04.iso"), 5.1e9), (h("Documents/Архів курсової.zip"), 1.2e9)] }
        let dirs = ["Downloads", "Desktop", "Documents", "Movies"].map { h($0).path }
        let r = run("/usr/bin/find", dirs + ["(", "-name", "*.app", "-o", "-name", "*.photoslibrary", "-o", "-name", "*.fcpbundle", "-o", "-name", "node_modules", "-o", "-name", ".git", ")", "-prune", "-o", "-type", "f", "-size", "+400000", "-print"], timeout: 120)
        return r.out.split(separator: "\n").compactMap { l -> (URL, Double)? in
            guard l.hasPrefix("/") else { return nil }
            let u = URL(fileURLWithPath: String(l))
            // Файли, що лежать лише в iCloud, місця на диску не займають.
            guard let n = (try? u.resourceValues(forKeys: [.totalFileAllocatedSizeKey]))?.totalFileAllocatedSize, n > 200_000_000 else { return nil }
            return (u, Double(n))
        }.sorted { $0.1 > $1.1 }.prefix(20).map { $0 }
    }

    static func biggest() -> [(URL, Double)] {
        if App.demo { return [("Steam", 41e9), ("MobileSync", 18e9), ("Google", 3.1e9), ("Telegram", 2.6e9)].map { (lib.appendingPathComponent("Application Support/" + $0.0), $0.1) } }
        let roots = ["Library/Application Support", "Library/Containers", "Library/Group Containers", "Library/Developer"].flatMap { inside([$0]) }
        return roots.map { ($0, sizeOf($0)) }.filter { $0.1 > 5e8 }.sorted { $0.1 > $1.1 }.prefix(12).map { $0 }
    }

    /// Що займає диск. Папки з фото, документами й завантаженнями macOS дозволяє рахувати лише після згоди людини.
    static func usage() -> [(String, Double, Color)] {
        if App.demo { return [("Програми", 62e9, C.blue), ("Бібліотека", 96e9, C.purple), ("Документи й стіл", 38e9, C.orange), ("Завантаження", 21e9, C.teal), ("Фото, відео, музика", 74e9, C.pink)] }
        func sum(_ p: [String]) -> Double { p.reduce(0) { $0 + sizeOf(h($1)) } }
        return [("Програми", sizeOf(URL(fileURLWithPath: "/Applications")), C.blue), ("Бібліотека", sum(["Library"]), C.purple), ("Документи й стіл", sum(["Documents", "Desktop"]), C.orange),
                ("Завантаження", sum(["Downloads"]), C.teal), ("Фото, відео, музика", sum(["Pictures", "Movies", "Music"]), C.pink)].filter { $0.1 > 5e7 }
    }
}

// ── ШІ-моделі на диску ──
struct AIModel: Identifiable { var name: String, place: String, size: Double, url: URL? = nil; var id: String { place + name } }
enum AIModels {
    static let ollama = ["/usr/local/bin/ollama", "/opt/homebrew/bin/ollama", "/Applications/Ollama.app/Contents/Resources/ollama"]
    static func find() -> [AIModel] {
        if App.demo { return [AIModel(name: "llama3.2:3b", place: "Ollama", size: 2.0e9), AIModel(name: "gemma-3-12b-it-Q4_K_M.gguf", place: "LM Studio", size: 7.3e9)] }
        var r: [AIModel] = []
        let m = App.home.appendingPathComponent(".ollama/models/manifests")
        if let en = FileManager.default.enumerator(at: m, includingPropertiesForKeys: [.isRegularFileKey]) {
            for case let u as URL in en where (try? u.resourceValues(forKeys: [.isRegularFileKey]))?.isRegularFile == true {
                guard let d = try? Data(contentsOf: u), let j = try? JSONSerialization.jsonObject(with: d) as? [String: Any], let l = j["layers"] as? [[String: Any]] else { continue }
                let c = u.pathComponents.suffix(3)
                guard c.count == 3 else { continue }
                let p = Array(c)
                r.append(AIModel(name: (p[0] == "library" ? "" : p[0] + "/") + p[1] + ":" + p[2], place: "Ollama", size: l.reduce(0) { $0 + (($1["size"] as? NSNumber)?.doubleValue ?? 0) }))
            }
        }
        for (place, dir) in [("LM Studio", ".lmstudio/models"), ("LM Studio", ".cache/lm-studio/models"), ("llama.cpp", "Library/Caches/llama.cpp"), ("Hugging Face", ".cache/huggingface/hub")] {
            let root = App.home.appendingPathComponent(dir)
            if place == "Hugging Face" {
                for u in children(root) where u.lastPathComponent.hasPrefix("models--") {
                    r.append(AIModel(name: u.lastPathComponent.dropFirst(8).replacingOccurrences(of: "--", with: "/"), place: place, size: sizeOf(u), url: u))
                }
            } else if let en = FileManager.default.enumerator(at: root, includingPropertiesForKeys: [.fileSizeKey]) {
                for case let u as URL in en where u.pathExtension == "gguf" {
                    r.append(AIModel(name: u.lastPathComponent, place: place, size: Double((try? u.resourceValues(forKeys: [.fileSizeKey]))?.fileSize ?? 0), url: u))
                }
            }
        }
        return r.sorted { $0.size > $1.size }
    }
    static func delete(_ m: AIModel) -> String? {
        if m.place == "Ollama" {
            guard let bin = ollama.first(where: { FileManager.default.isExecutableFile(atPath: $0) }) else { return "Не знайшов програму Ollama." }
            let r = run(bin, ["rm", m.name], timeout: 60)
            return r.code == 0 ? nil : "Ollama не видалила модель. Відкрий Ollama й спробуй ще раз."
        }
        guard let u = m.url else { return "Файл не знайдено." }
        do { try FileManager.default.trashItem(at: u, resultingItemURL: nil); return nil } catch { return "Не вдалося перемістити в Кошик." }
    }
}

// ── Захист ──
struct Check: Identifiable { var title: String, value: String, ok: Bool?, note: String; var id: String { title } }
enum Guard {
    static func checks() -> [Check] {
        if App.demo { return [Check(title: "Вбудований антивірус XProtect", value: "Працює · версія 5322", ok: true, note: "macOS оновлює його сама."), Check(title: "Gatekeeper", value: "Увімкнено", ok: true, note: "Не дає запускати програми, які Apple не перевірила."),
            Check(title: "Захист системи (SIP)", value: "Увімкнено", ok: true, note: "Сторонні програми не можуть змінити файли macOS."), Check(title: "Шифрування диска FileVault", value: "Увімкнено", ok: true, note: "Дані не прочитати без пароля, якщо Mac загубиться."),
            Check(title: "Брандмауер", value: "Вимкнено", ok: nil, note: "Корисний у чужих мережах Wi-Fi.")] }
        let xp = ["/Library/Apple/System/Library/CoreServices/XProtect.bundle", "/var/protected/xprotect/XProtect.bundle", "/System/Library/CoreServices/XProtect.bundle"]
            .compactMap { NSDictionary(contentsOfFile: $0 + "/Contents/Info.plist")?["CFBundleShortVersionString"] as? String }.compactMap { Int($0) }.max()
        let gk = run("/usr/sbin/spctl", ["--status"]).out, sip = run("/usr/bin/csrutil", ["status"]).out, fv = run("/usr/bin/fdesetup", ["status"]).out
        let fw = run("/usr/libexec/ApplicationFirewall/socketfilterfw", ["--getglobalstate"]).out.lowercased()
        func on(_ b: Bool) -> String { b ? "Увімкнено" : "Вимкнено" }
        let gOn = gk.contains("assessments enabled"), sOn = sip.contains("enabled"), fOn = fv.contains("FileVault is On"), wOn = fw.contains("enabled") && !fw.contains("disabled")
        return [
            Check(title: "Вбудований антивірус XProtect", value: xp.map { "Працює · версія \($0)" } ?? "Не вдалося перевірити", ok: xp != nil ? true : nil, note: "macOS оновлює його сама."),
            Check(title: "Gatekeeper", value: on(gOn), ok: gOn, note: "Не дає запускати програми, які Apple не перевірила."),
            Check(title: "Захист системи (SIP)", value: on(sOn), ok: sOn, note: "Сторонні програми не можуть змінити файли macOS."),
            Check(title: "Шифрування диска FileVault", value: on(fOn), ok: fOn ? true : nil, note: "Дані не прочитати без пароля, якщо Mac загубиться."),
            Check(title: "Брандмауер", value: on(wOn), ok: wOn ? true : nil, note: "Корисний у чужих мережах Wi-Fi."),
        ]
    }
}

struct Conn: Identifiable { var app: String, pid: Int32, remotes: [(String, Int)]; var id: Int32 { pid } }
enum Net {
    static let poolPorts: Set<Int> = [3333, 4444, 5555, 7777, 14433, 14444, 45560, 45700, 20535, 10128, 2222]
    static func connections(_ ps: [Proc]) -> [Conn] {
        if App.demo { return [Conn(app: "Safari", pid: 1, remotes: [("142.250.1.1", 443), ("151.101.1.1", 443)]), Conn(app: "Telegram", pid: 2, remotes: [("149.154.167.51", 443)])] }
        var pid: Int32 = 0, map: [Int32: [(String, Int)]] = [:]
        for l in run("/usr/sbin/lsof", ["-nP", "-iTCP", "-sTCP:ESTABLISHED", "-Fpn"], timeout: 30).out.split(separator: "\n") {
            if l.hasPrefix("p") { pid = Int32(l.dropFirst()) ?? 0 }
            else if l.hasPrefix("n"), let r = l.range(of: "->") {
                let a = l[r.upperBound...]
                guard let c = a.lastIndex(of: ":"), let port = Int(a[a.index(after: c)...]) else { continue }
                let host = String(a[..<c]).trimmingCharacters(in: CharacterSet(charactersIn: "[]"))
                if host == "127.0.0.1" || host == "::1" { continue }
                map[pid, default: []].append((host, port))
            }
        }
        return map.map { k, v in Conn(app: ps.first { $0.pid == k }?.app ?? "Процес \(k)", pid: k, remotes: v) }.sorted { $0.remotes.count > $1.remotes.count }
    }
}

struct Suspect: Identifiable { var app: String, pid: Int32, path: String, why: [String], sure: Bool; var id: Int32 { pid } }
enum Miners {
    static let words = ["xmrig", "xmr-stak", "nicehash", "phoenixminer", "nbminer", "lolminer", "gminer", "ethminer", "cpuminer", "ccminer", "nanominer", "teamredminer", "srbminer", "minerd", "minergate", "cgminer", "bfgminer", "wildrig", "honeyminer", "cryptotab"]
    static func scan(progress: @escaping (Double, String) -> Void) -> [Suspect] {
        progress(0.1, "Дивлюся, хто вантажить процесор…")
        let a = Proc.list()
        Thread.sleep(forTimeInterval: 4)
        progress(0.45, "Роблю другий замір…")
        let b = Proc.list()
        Thread.sleep(forTimeInterval: 2)
        progress(0.65, "Перевіряю з'єднання з майнінг-пулами…")
        let pools = Dictionary(uniqueKeysWithValues: Net.connections(b).filter { c in c.remotes.contains { Net.poolPorts.contains($0.1) } }.map { ($0.pid, true) })
        progress(0.85, "Перевіряю підписи програм…")
        var r: [Suspect] = []
        for p in b where p.pid != getpid() {
            let n = p.path.lowercased()
            let known = words.contains { n.contains($0) }, pool = pools[p.pid] == true
            let heavy = p.cpu > 60 && (a.first { $0.pid == p.pid }?.cpu ?? 0) > 60
            guard known || pool || (heavy && !p.system) else { continue }
            let signed = p.path.hasPrefix("/") && run("/usr/bin/codesign", ["--verify", p.path]).code == 0
            if !known && !pool && signed { continue }              // підписана програма, що просто зараз працює
            var why: [String] = []
            if known { why.append("назва як у відомого майнера") }
            if pool { why.append("з'єднання з портом, типовим для майнінг-пулів") }
            if heavy { why.append("довго вантажить процесор") }
            if !signed { why.append("немає цифрового підпису") }
            r.append(Suspect(app: p.app, pid: p.pid, path: p.path, why: why, sure: known || (pool && heavy)))
        }
        progress(1, "Готово")
        return r
    }
}

// ── Автозапуск ──
struct AutoItem: Identifiable { var label: String, program: String, file: URL, on: Bool, mine: Bool; var id: String { file.path }
    // Зрозумілі назви для служб, які трапляються найчастіше.
    static let known: [(String, String, String)] = [
        ("ollama", "Ollama", "Локальні ШІ-моделі, встановлені через Homebrew."),
        ("vboxwebsvc", "VirtualBox: вебслужба", "Потрібна лише для керування через мережу. VirtualBox сам тримає її вимкненою."),
        ("steamclean", "Steam: прибирання", "Прибирає залишки Steam після його видалення."),
        ("googleupdater", "Google: оновлення", "Оновлює Chrome та інші програми Google."), ("keystone", "Google: оновлення", "Оновлює Chrome та інші програми Google."),
        ("adsklicensing", "Autodesk: ліцензії", "Без неї AutoCAD, Fusion та інші програми Autodesk можуть не запуститися."),
        ("adskaccess", "Autodesk Access", "Оновлює програми Autodesk."), ("autodesk.cer", "Autodesk: звіти про збої", "Надсилає в Autodesk звіти про збої."),
        ("atlas.update", "ChatGPT Atlas: оновлення", "Оновлює ChatGPT Atlas."), ("flc-install", "FL Cloud: встановлення", "Встановлює плагіни FL Cloud."),
        ("ccxprocess", "Adobe Creative Cloud", "Фоновий процес Adobe.")]
    private var hit: (String, String, String)? { AutoItem.known.first { label.lowercased().contains($0.0) } }
    var title: String {
        if let h = hit { return h.1 }
        for c in program.split(separator: "/") where c.hasSuffix(".app") { return String(c.dropLast(4)) }
        return label
    }
    var note: String { (hit.map { $0.2 + "\n" } ?? "") + label }
}
enum Autorun {
    /// Рішення людини, яке пам'ятає launchd: true — увімкнено, false — вимкнено. Воно важливіше за позначку Disabled у файлі служби.
    static func overrides(_ domain: String) -> [String: Bool] { parse(run("/bin/launchctl", ["print-disabled", domain]).out) }
    static func parse(_ s: String) -> [String: Bool] {
        var r: [String: Bool] = [:]
        for l in s.split(separator: "\n") where l.contains("=>") {
            let p = l.split(separator: "\"")
            guard p.count >= 3 else { continue }
            let v = p[2]
            if v.contains("disabled") || v.contains("true") { r[String(p[1])] = false } else if v.contains("enabled") || v.contains("false") { r[String(p[1])] = true }
        }
        return r
    }
    static func list() -> [AutoItem] {
        if App.demo { return [("sh.brew.ollama", true, true), ("org.virtualbox.vboxwebsvc", false, true), ("com.google.GoogleUpdater.wake", true, true), ("com.autodesk.AdskLicensingService", true, false)].map { AutoItem(label: $0.0, program: "", file: URL(fileURLWithPath: "/" + $0.0), on: $0.1, mine: $0.2) } }
        let user = overrides("gui/\(getuid())"), system = overrides("system")
        var r: [AutoItem] = []
        for (dir, mine) in [(App.home.appendingPathComponent("Library/LaunchAgents"), true), (URL(fileURLWithPath: "/Library/LaunchAgents"), true), (URL(fileURLWithPath: "/Library/LaunchDaemons"), false)] {
            for u in children(dir) where u.pathExtension == "plist" {
                guard let d = NSDictionary(contentsOf: u) as? [String: Any], let l = d["Label"] as? String, l != Login.label, !l.hasPrefix("com.apple.") else { continue }
                let prog = (d["Program"] as? String) ?? (d["ProgramArguments"] as? [String])?.first ?? ""
                r.append(AutoItem(label: l, program: prog, file: u, on: (mine ? user : system)[l] ?? ((d["Disabled"] as? Bool) != true), mine: mine))
            }
        }
        return r
    }
    /// nil — вдалося; інакше текст помилки.
    static func set(_ i: AutoItem, _ on: Bool) -> String? {
        if App.demo { return nil }
        let domain = i.mine ? "gui/\(getuid())" : "system"
        if i.mine {
            run("/bin/launchctl", [on ? "enable" : "disable", "\(domain)/\(i.label)"])
            if on { run("/bin/launchctl", ["bootstrap", domain, i.file.path]) } else { run("/bin/launchctl", ["bootout", "\(domain)/\(i.label)"]) }
        } else {
            // Назва служби йде в команду адміністратора, тому приймаємо лише звичайні символи.
            guard i.label.range(of: #"^[A-Za-z0-9._-]+$"#, options: .regularExpression) != nil, i.file.path.range(of: #"^/Library/LaunchDaemons/[A-Za-z0-9._ -]+$"#, options: .regularExpression) != nil else { return "Незвична назва служби, тому її не змінено." }
            let c = on ? "/bin/launchctl enable system/\(i.label); /bin/launchctl bootstrap system '\(i.file.path)' 2>/dev/null; true" : "/bin/launchctl disable system/\(i.label); /bin/launchctl bootout system/\(i.label) 2>/dev/null; true"
            if runAdmin(c, prompt: "«Тихий ПК» \(on ? "вмикає" : "вимикає") службу «\(i.title)».").code != 0 { return "Без пароля адміністратора цю службу не змінити." }
        }
        let now = overrides(domain)[i.label]
        return now == on || (now == nil && on) ? nil : "macOS не дала змінити «\(i.title)»."
    }
}

/// Запуск самого «Тихого ПК» разом із системою. Файл у LaunchAgents працює однаково на всіх macOS від 11.
enum Login {
    static let label = "ua.brychnik.tyhyipk.login"
    static let file = App.home.appendingPathComponent("Library/LaunchAgents/\(label).plist")
    static var on: Bool { FileManager.default.fileExists(atPath: file.path) }
    static func set(_ v: Bool) {
        if App.demo { return }
        if v {
            try? FileManager.default.createDirectory(at: file.deletingLastPathComponent(), withIntermediateDirectories: true)
            let d: NSDictionary = ["Label": label, "ProgramArguments": ["/usr/bin/open", "-g", Bundle.main.bundlePath, "--args", "--background"], "RunAtLoad": true]
            d.write(to: file, atomically: true)
        } else { try? FileManager.default.removeItem(at: file) }
    }
}

// ── Диски ──
struct DiskInfo: Identifiable { var id: String, name: String, size: Double, ssd: Bool, status: String }
enum Disks {
    static func list() -> [DiskInfo] {
        if App.demo { return [DiskInfo(id: "disk0", name: "APPLE SSD AP0512Z", size: 500.3e9, ssd: true, status: "Verified")] }
        func plist(_ a: [String]) -> [String: Any]? {
            let o = run("/usr/sbin/diskutil", a, timeout: 30).out
            return (try? PropertyListSerialization.propertyList(from: Data(o.utf8), format: nil)) as? [String: Any]
        }
        var r: [DiskInfo] = []
        for d in (plist(["list", "-plist", "physical"])?["WholeDisks"] as? [String]) ?? [] {
            guard let i = plist(["info", "-plist", d]) else { continue }
            r.append(DiskInfo(id: d, name: (i["MediaName"] as? String) ?? d, size: (i["TotalSize"] as? NSNumber ?? i["Size"] as? NSNumber)?.doubleValue ?? 0,
                              ssd: (i["SolidState"] as? Bool) ?? false, status: (i["SMARTStatus"] as? String) ?? ""))
        }
        return r
    }
}

// ── Збої ──
struct Crash: Identifiable { var app: String, count: Int, last: Date; var id: String { app } }
enum Crashes {
    static func scan() -> (panics: [Date], apps: [Crash]) {
        if App.demo { return ([], [Crash(app: "Figma", count: 2, last: Date().addingTimeInterval(-86400 * 3))]) }
        var panics: [Date] = [], m: [String: (Int, Date)] = [:]
        for dir in [URL(fileURLWithPath: "/Library/Logs/DiagnosticReports"), App.home.appendingPathComponent("Library/Logs/DiagnosticReports")] {
            for u in children(dir) + children(dir.appendingPathComponent("Retired")) {
                let ext = u.pathExtension, n = u.deletingPathExtension().lastPathComponent
                guard ["ips", "crash", "panic"].contains(ext), let t = (try? u.resourceValues(forKeys: [.contentModificationDateKey]))?.contentModificationDate else { continue }
                let days = Date().timeIntervalSince(t) / 86400
                if ext == "panic" || n.lowercased().hasPrefix("panic") || n.lowercased().hasPrefix("kernel") { if days < 90 { panics.append(t) }; continue }
                if days > 30 || n.hasPrefix("JetsamEvent") || n.hasPrefix("Analytics") || n.hasPrefix("stacks") || n.contains(".diag") { continue }
                var app = n
                if let r = n.range(of: #"[-_]\d{4}-\d{2}-\d{2}"#, options: .regularExpression) { app = String(n[..<r.lowerBound]) }
                let o = m[app] ?? (0, .distantPast)
                m[app] = (o.0 + 1, max(o.1, t))
            }
        }
        return (panics.sorted(by: >), m.map { Crash(app: $0.key, count: $0.value.0, last: $0.value.1) }.sorted { $0.count > $1.count })
    }
}

// ── Інтернет ──
final class SpeedTest: NSObject, ObservableObject, URLSessionDataDelegate, URLSessionTaskDelegate {
    @Published var ping: Double?
    @Published var jitter: Double?
    @Published var down: Double?
    @Published var up: Double?
    @Published var step: String?
    @Published var progress = 0.0
    @Published var error: String?
    @Published var vpn: [(String, String)] = []
    private var got = 0.0, sent = 0.0
    private let lock = NSLock()
    private func add(_ n: Double, up: Bool) { lock.lock(); if up { sent += n } else { got += n }; lock.unlock() }
    private func value(up: Bool) -> Double { lock.lock(); defer { lock.unlock() }; return up ? sent : got }
    func urlSession(_ s: URLSession, dataTask: URLSessionDataTask, didReceive d: Data) { add(Double(d.count), up: false) }
    func urlSession(_ s: URLSession, task: URLSessionTask, didSendBodyData n: Int64, totalBytesSent: Int64, totalBytesExpectedToSend: Int64) { add(Double(n), up: true) }

    func start() {
        guard step == nil else { return }
        ping = nil; jitter = nil; down = nil; up = nil; error = nil; progress = 0.03; step = "Вимірюю пінг…"
        bg {
            let o = run("/sbin/ping", ["-c", "10", "-i", "0.2", "1.1.1.1"], timeout: 15).out
            var ts: [Double] = []
            for l in o.split(separator: "\n") {
                if let r = l.range(of: "time="), let w = l[r.upperBound...].split(separator: " ").first, let v = Double(w) { ts.append(v) }
            }
            var avg: Double?, jit: Double?
            if !ts.isEmpty { avg = ts.reduce(0, +) / Double(ts.count) }
            if ts.count > 1 {
                var sum = 0.0
                for i in 1..<ts.count { sum += abs(ts[i] - ts[i - 1]) }
                jit = sum / Double(ts.count - 1)
            }
            let av = avg, ji = jit
            ui { self.ping = av; self.jitter = ji; self.step = "Завантаження…"; self.progress = 0.12 }
            let d = self.measure(up: false, from: 0.12, to: 0.56) { v in ui { self.down = v } }
            ui { self.step = "Відвантаження…" }
            let u = self.measure(up: true, from: 0.56, to: 1) { v in ui { self.up = v } }
            ui {
                self.down = d; self.up = u; self.step = nil; self.progress = 1
                if d == nil && av == nil { self.error = "Немає зв'язку з інтернетом." } else if d == nil { self.error = "Сервер швидкості не відповів. Спробуй за хвилину." }
            }
        }
    }
    private func measure(up: Bool, from: Double, to: Double, live: @escaping (Double) -> Void) -> Double? {
        let s = URLSession(configuration: .ephemeral, delegate: self, delegateQueue: nil)
        let body = up ? Data(count: 25_000_000) : nil
        func launch() {
            for _ in 0..<4 {
                if let b = body { var r = URLRequest(url: URL(string: "https://speed.cloudflare.com/__up")!); r.httpMethod = "POST"; s.uploadTask(with: r, from: b).resume() }
                else { s.dataTask(with: URL(string: "https://speed.cloudflare.com/__down?bytes=50000000")!).resume() }
            }
        }
        launch()
        let begin = Date(), start0 = value(up: up)
        var base = start0, t0 = begin, warmed = false, speed: Double?
        while Date().timeIntervalSince(begin) < 14 {
            Thread.sleep(forTimeInterval: 0.4)
            let el = Date().timeIntervalSince(begin), v = value(up: up)
            if !warmed, el > 2.5 { warmed = true; base = v; t0 = Date() }        // розгін з'єднання не рахуємо
            else if warmed { let m = (v - base) * 8 / Date().timeIntervalSince(t0) / 1e6; if m > 0 { speed = m; live(m) } }
            ui { self.progress = from + (to - from) * el / 14 }
            let sem = DispatchSemaphore(value: 0); var n = 0
            s.getAllTasks { n = $0.count; sem.signal() }
            _ = sem.wait(timeout: .now() + 1)
            if n < 4 && el < 12 { launch() }
        }
        s.invalidateAndCancel()
        return speed
    }

    func checkVPN() {
        vpn = [("Перевіряю…", "")]
        bg {
            let act = run("/usr/sbin/scutil", ["--nc", "list"]).out.split(separator: "\n").filter { $0.contains("(Connected)") }.compactMap { $0.split(separator: "\"").dropFirst().first.map(String.init) }
            let route = run("/sbin/route", ["-n", "get", "1.1.1.1"]).out
            let tunnel = route.split(separator: "\n").contains { $0.contains("interface:") && ($0.contains("utun") || $0.contains("ppp") || $0.contains("ipsec")) }
            var t: [String: String] = [:]
            if let d = try? Data(contentsOf: URL(string: "https://www.cloudflare.com/cdn-cgi/trace")!) {
                for l in String(decoding: d, as: UTF8.self).split(separator: "\n") { let p = l.split(separator: "=", maxSplits: 1); if p.count == 2 { t[String(p[0])] = String(p[1]) } }
            }
            let loc = t["loc"].flatMap { Locale(identifier: "uk_UA").localizedString(forRegionCode: $0) } ?? "невідомо"
            ui { self.vpn = [("VPN", tunnel ? "Увімкнений" + (act.first.map { " · \($0)" } ?? "") : "Вимкнений"), ("Сайти бачать тебе з", loc), ("IP-адреса", t["ip"] ?? "—")] }
        }
    }
}

// ── Ігри ──
struct Game: Identifiable {
    var name: String, steam: Int?, weight: Int        // weight: 1 — важка, -1 — легка
    var apps: [String] = []
    var store: String? = nil      // номер у Microsoft Store — обкладинка для ігор, яких немає в Steam
    var page: String? = nil       // офіційна сторінка гри з картинкою для соцмереж
    var id: String { name }
}
/// Обкладинки: Steam, каталог Microsoft Store або офіційна сторінка гри. Завантажуються раз і лежать у папці програми.
enum Covers {
    private static let q = DispatchQueue(label: "covers", qos: .utility, attributes: .concurrent)
    static let direct = ["Minecraft": "https://store-images.s-microsoft.com/image/apps.415.13510798885735219.53a3b855-fde7-4304-925c-9db1cd1c34a8.b07e27c9-cdb1-4433-982b-7df0888f871c",
                         "World of Warcraft": "https://blz-contentstack-images.akamaized.net/v3/assets/blt9c12f249ac15c7ec/bltb5a24e5ab1e2cfb0/6a88e3589b942efdb6f74110/wow-thumbnail-homepage.jpg"]
    static func file(_ g: Game) -> URL { App.support.appendingPathComponent("cover-\(g.steam.map(String.init) ?? g.name.filter { $0.isLetter || $0.isNumber }).jpg") }

    static func get(_ g: Game, _ done: @escaping (NSImage) -> Void) {
        q.async {
            if let i = NSImage(contentsOf: file(g)) { ui { done(i) }; return }
            guard let d = download(g), let i = shrink(d) else { return }
            try? i.data.write(to: file(g))
            ui { done(i.image) }
        }
    }
    static func download(_ g: Game) -> Data? {
        for u in sources(g) { if let d = fetch(u), NSImage(data: d) != nil { return d } }
        return nil
    }
    private static func sources(_ g: Game) -> [String] {
        var r: [String] = []
        if let s = g.steam {
            r.append("https://shared.steamstatic.com/store_item_assets/steam/apps/\(s)/header.jpg")
            r += match(fetch("https://store.steampowered.com/api/appdetails?appids=\(s)&filters=basic"), #""header_image"\s*:\s*"([^"]+)""#)
        }
        if let s = g.store, let d = fetch("https://displaycatalog.mp.microsoft.com/v7.0/products?market=US&languages=en-us&bigIds=\(s)") {
            for kind in ["TitledHeroArt", "SuperHeroArt"] {
                for o in match(d, "(\\{[^{}]*\"ImagePurpose\"\\s*:\\s*\"\(kind)\"[^{}]*\\})") { r += match(Data(o.utf8), #""Uri"\s*:\s*"([^"]+)""#).map { $0.hasPrefix("//") ? "https:" + $0 + "?w=960" : $0 } }
            }
        }
        if let p = g.page { r += match(fetch(p), #"property="og:image"[^>]*content="([^"]+)""#) }
        if let d = direct[g.name] { r.append(d) }
        return r
    }
    private static func match(_ d: Data?, _ pattern: String) -> [String] {
        guard let d = d, let re = try? NSRegularExpression(pattern: pattern) else { return [] }
        let s = String(decoding: d, as: UTF8.self)
        return re.matches(in: s, range: NSRange(s.startIndex..., in: s)).compactMap { Range($0.range(at: 1), in: s).map { String(s[$0]).replacingOccurrences(of: "\\/", with: "/") } }
    }
    private static func fetch(_ s: String) -> Data? {
        guard let u = URL(string: s), u.scheme == "https" else { return nil }
        var out: Data?
        let sem = DispatchSemaphore(value: 0)
        URLSession.shared.dataTask(with: URLRequest(url: u, timeoutInterval: 20)) { d, r, _ in
            if (r as? HTTPURLResponse)?.statusCode == 200, let d = d, d.count < 16 << 20 { out = d }
            sem.signal()
        }.resume()
        _ = sem.wait(timeout: .now() + 25)
        return out
    }
    /// Зменшити до 480 точок завширшки, щоб список не тримав у пам'яті великі картинки.
    private static func shrink(_ d: Data) -> (image: NSImage, data: Data)? {
        guard let s = CGImageSourceCreateWithData(d as CFData, nil),
              let c = CGImageSourceCreateThumbnailAtIndex(s, 0, [kCGImageSourceCreateThumbnailFromImageAlways: true, kCGImageSourceThumbnailMaxPixelSize: 480, kCGImageSourceCreateThumbnailWithTransform: true] as CFDictionary),
              let j = NSBitmapImageRep(cgImage: c).representation(using: .jpeg, properties: [.compressionFactor: 0.85]), let i = NSImage(data: j) else { return nil }
        return (i, j)
    }
}

enum Games {
    static let all: [Game] = [
        Game(name: "Minecraft", steam: nil, weight: -1, apps: ["Minecraft", "Prism Launcher", "TLauncher"], store: "9NBLGGH2JHXJ"),
        Game(name: "Roblox", steam: nil, weight: -1, apps: ["Roblox"], store: "9NBLGGGZM6WM"),
        Game(name: "Dota 2", steam: 570, weight: 0), Game(name: "League of Legends", steam: nil, weight: -1, apps: ["League of Legends", "Riot Client"], store: "9PB301R051CQ"),
        Game(name: "World of Warcraft", steam: nil, weight: 0, apps: ["World of Warcraft"], page: "https://worldofwarcraft.blizzard.com/en-us/"),
        Game(name: "Baldur's Gate 3", steam: 1086940, weight: 1), Game(name: "Cyberpunk 2077", steam: 1091500, weight: 1),
        Game(name: "No Man's Sky", steam: 275850, weight: 1), Game(name: "Resident Evil Village", steam: 1196590, weight: 1, apps: ["Resident Evil Village"]),
        Game(name: "Resident Evil 4", steam: 2050650, weight: 1, apps: ["Resident Evil 4"]), Game(name: "Valheim", steam: 892970, weight: 0),
        Game(name: "Rust", steam: 252490, weight: 1), Game(name: "Euro Truck Simulator 2", steam: 227300, weight: 0),
        Game(name: "Civilization VI", steam: 289070, weight: 0), Game(name: "Cities: Skylines", steam: 255710, weight: 1),
        Game(name: "Hades", steam: 1145360, weight: -1), Game(name: "Factorio", steam: 427520, weight: -1),
        Game(name: "Stardew Valley", steam: 413150, weight: -1), Game(name: "Terraria", steam: 105600, weight: -1),
        Game(name: "Hollow Knight", steam: 367520, weight: -1), Game(name: "Disco Elysium", steam: 632470, weight: 0),
    ]
    static let presets = ["Низькі", "Середні", "Високі"]
    static let steamDir = App.home.appendingPathComponent("Library/Application Support/Steam")
    static var libs: [URL] {
        var r = [steamDir.appendingPathComponent("steamapps")]
        if let t = try? String(contentsOf: r[0].appendingPathComponent("libraryfolders.vdf")) {
            for l in t.split(separator: "\n") where l.contains("\"path\"") { let p = l.split(separator: "\""); if p.count >= 4 { r.append(URL(fileURLWithPath: String(p[3])).appendingPathComponent("steamapps")) } }
        }
        return r
    }
    static func installed(_ g: Game) -> Bool {
        if App.demo { return ["Minecraft", "Hades"].contains(g.name) }
        let fm = FileManager.default
        for a in g.apps + [g.name] where fm.fileExists(atPath: "/Applications/\(a).app") || fm.fileExists(atPath: "/Applications/\(a)") || fm.fileExists(atPath: App.home.path + "/Applications/\(a).app") { return true }
        if let s = g.steam { return libs.contains { fm.fileExists(atPath: $0.appendingPathComponent("appmanifest_\(s).acf").path) } }
        return false
    }
    /// Назва гри, яка зараз запущена. Лаунчери (Steam, Riot) грою не вважаються.
    static func running(_ ps: [Proc]) -> String? {
        for p in ps where !p.system {
            if let r = p.path.range(of: "/steamapps/common/") { return p.path[r.upperBound...].split(separator: "/").first.map(String.init) }
            if p.path.contains("/minecraft/runtime/") || p.path.contains("RobloxPlayer") { return p.path.contains("Roblox") ? "Roblox" : "Minecraft" }
            if p.path.contains("LeagueofLegends.app") || p.path.contains("League Of Legends.app") { return "League of Legends" }
            if p.path.contains("World of Warcraft") && p.path.contains("/MacOS/") { return "World of Warcraft" }
        }
        return nil
    }
    static var recommended: Int {           // 0…2 для середньої за вимогливістю гри
        let ram = Double(ProcessInfo.processInfo.physicalMemory) / 1073741824
        if !Machine.apple { return 0 }
        if Machine.chip.contains("Max") || Machine.chip.contains("Ultra") { return 2 }
        return Machine.chip.contains("Pro") && ram >= 16 ? 2 : ram >= 16 ? 1 : 0
    }
    static func recommend(_ g: Game) -> Int { max(0, min(2, recommended - g.weight)) }
    static func advice(_ p: Int) -> [(String, String)] {
        [("Роздільна здатність", ["1440×900 або масштаб 60–70%", "масштаб 75–85%", "рідна екрана"][p]), ("Масштабування MetalFX / FSR", ["Продуктивність", "Баланс", "Якість"][p]),
         ("Текстури", ["Низькі", "Середні", "Високі"][p]), ("Тіні", ["Низькі", "Низькі", "Середні"][p]), ("Ефекти й обробка", ["Низькі", "Середні", "Високі"][p]),
         ("Дальність огляду", ["Мала", "Середня", "Велика"][p]), ("Трасування променів", "Вимкнено"), ("Ліміт кадрів", ["60", "60", "60 або частота екрана"][p])]
    }

    // Minecraft програма налаштовує сама: змінює лише ті рядки, які вже є у файлі, і зберігає копію.
    static let mc = App.home.appendingPathComponent("Library/Application Support/minecraft/options.txt")
    static var mcCopy: URL { App.support.appendingPathComponent("minecraft-options.txt") }
    static func canWrite(_ g: Game) -> Bool { g.name == "Minecraft" && FileManager.default.fileExists(atPath: mc.path) }
    static func apply(_ p: Int) -> String? {
        guard running(Proc.list()) != "Minecraft" else { return "Спершу закрий Minecraft." }
        guard let t = try? String(contentsOf: mc, encoding: .utf8) else { return "Не вдалося прочитати файл налаштувань." }
        let v: [String: [String]] = ["renderDistance": ["8", "12", "16"], "simulationDistance": ["6", "8", "12"], "graphicsMode": ["0", "0", "1"], "ao": ["false", "true", "true"], "particles": ["2", "1", "0"],
                                     "entityShadows": ["false", "true", "true"], "biomeBlendRadius": ["0", "2", "2"], "mipmapLevels": ["2", "4", "4"], "renderClouds": ["\"false\"", "\"fast\"", "\"true\""], "entityDistanceScaling": ["0.75", "1.0", "1.0"]]
        if !FileManager.default.fileExists(atPath: mcCopy.path) { guard (try? t.write(to: mcCopy, atomically: true, encoding: .utf8)) != nil else { return "Не вдалося зберегти копію, тому нічого не змінено." } }
        let out = t.components(separatedBy: "\n").map { l -> String in
            guard let c = l.firstIndex(of: ":"), let n = v[String(l[..<c])] else { return l }
            return String(l[...c]) + n[p]
        }.joined(separator: "\n")
        return (try? out.write(to: mc, atomically: true, encoding: .utf8)) != nil ? nil : "Не вдалося записати файл налаштувань."
    }
    static func restore() -> String? {
        guard running(Proc.list()) != "Minecraft" else { return "Спершу закрий Minecraft." }
        guard let t = try? String(contentsOf: mcCopy, encoding: .utf8), (try? t.write(to: mc, atomically: true, encoding: .utf8)) != nil else { return "Копії налаштувань немає." }
        try? FileManager.default.removeItem(at: mcCopy)
        return nil
    }
}

// ── Тест режимів ──
final class ModeTest: ObservableObject {
    struct R { var temp: Double?, watts: Double?, speed: Double }
    @Published var step: String?
    @Published var progress = 0.0
    @Published var normal: R?
    @Published var quiet: R?
    @Published var error: String?
    func start(_ e: Engine) {
        guard step == nil, Stores.noise.step == nil, !App.demo else { return }
        guard Quiet.low, Quiet.ready else { error = Quiet.low ? "Спершу дозволь перемикати режими на «Зведенні»." : "На цьому Mac немає режиму малого споживання, порівнювати нічого."; return }
        error = nil; normal = nil; quiet = nil; step = "Починаю…"
        let before = Quiet.current()
        Quiet.unfinished = before
        bg {
            run("/usr/bin/sudo", ["-n", "/usr/bin/pmset", "-a", Quiet.key, "0"])
            let a = self.load("Звичайний режим", 0, e)
            ui { self.normal = a; self.step = "Пауза, щоб Mac охолов…" }
            Thread.sleep(forTimeInterval: 30)
            run("/usr/bin/sudo", ["-n", "/usr/bin/pmset", "-a", Quiet.key, "1"])
            let b = self.load("Тихий режим", 0.55, e)
            run("/usr/bin/sudo", ["-n", "/usr/bin/pmset", "-a", Quiet.key, "\(before)"]); Quiet.unfinished = nil
            ui { self.quiet = b; self.step = nil; self.progress = 1 }
        }
    }
    private func load(_ name: String, _ from: Double, _ e: Engine) -> R {
        let n = ProcessInfo.processInfo.activeProcessorCount, end = Date().addingTimeInterval(60), g = DispatchGroup(), lock = NSLock()
        var total = 0.0, temps: [Double] = [], watts: [Double] = []
        for _ in 0..<n {
            let t = Thread { var x = 1.0001, c = 0.0
                while Date() < end { for i in 1...200_000 { x = (x * 1.0000001 + Double(i)).squareRoot() }; c += 1 }
                lock.lock(); total += x > 0 ? c : 0; lock.unlock(); g.leave() }
            g.enter(); t.qualityOfService = .userInitiated; t.start()
        }
        while Date() < end {
            Thread.sleep(forTimeInterval: 1)
            let left = end.timeIntervalSinceNow
            ui { self.step = "\(name): ще \(max(0, Int(left))) с"; self.progress = from + 0.45 * (1 - left / 60)
                if left < 25 { if let t = e.s.cpuTemp { lock.lock(); temps.append(t); lock.unlock() }; if let w = e.s.watts { lock.lock(); watts.append(w); lock.unlock() } } }
        }
        g.wait()
        lock.lock(); defer { lock.unlock() }
        return R(temp: temps.isEmpty ? nil : temps.reduce(0, +) / Double(temps.count), watts: watts.isEmpty ? nil : watts.reduce(0, +) / Double(watts.count), speed: total)
    }
}
