// Тихий ПК для Mac — примусове видалення програм разом із залишками.
// Програма й дані користувача йдуть у Кошик. Назавжди видаляються лише службові файли в /Library, і то після окремого пояснення.
import AppKit
import SwiftUI

struct InstalledApp: Identifiable {
    var url: URL, name: String, bundle: String, version: String
    var id: String { url.path }
}
struct Leftover: Identifiable {
    var url: URL, kind: String, size: Double, system: Bool
    var id: String { url.path }
}

enum Uninstaller {
    static func apps() -> [InstalledApp] {
        if App.demo {
            return [("Audacity", "org.audacityteam.audacity", "3.7"), ("Discord", "com.hnc.Discord", "0.0.340"), ("Spotify", "com.spotify.client", "1.2"), ("VirtualBox", "org.virtualbox.app.VirtualBox", "7.1"), ("Safari", "a.b", "1"), ("Telegram", "a.c", "1"), ("Visual Studio Code", "a.d", "1"), ("Unzip - RAR ZIP 7Z Unarchiver", "a.e", "1")]
                .map { InstalledApp(url: URL(fileURLWithPath: "/Applications/\($0.0).app"), name: $0.0, bundle: $0.1, version: $0.2) }
        }
        var r: [InstalledApp] = []
        func add(_ u: URL) {
            guard let b = Bundle(url: u), let id = b.bundleIdentifier, !id.hasPrefix("com.apple."), id != Bundle.main.bundleIdentifier else { return }
            r.append(InstalledApp(url: u, name: u.deletingPathExtension().lastPathComponent, bundle: id, version: (b.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String) ?? ""))
        }
        for root in [URL(fileURLWithPath: "/Applications"), App.home.appendingPathComponent("Applications")] {
            for u in children(root) {
                if u.pathExtension == "app" { add(u) }
                else if (try? u.resourceValues(forKeys: [.isDirectoryKey]))?.isDirectory == true { for v in children(u) where v.pathExtension == "app" { add(v) } }      // Adobe, Autodesk тримають програми в папках
            }
        }
        return r.sorted { $0.name.localizedCaseInsensitiveCompare($1.name) == .orderedAscending }
    }

    /// Чи належить файл саме цій програмі. Сусіда з довшим ідентифікатором (Chrome і Chrome Canary) не чіпаємо.
    static func owns(_ file: String, _ id: String, _ others: [String]) -> Bool {
        let f = file.lowercased(), i = id.lowercased()
        guard i.split(separator: ".").count >= 2 else { return false }
        func hit(_ x: String) -> Bool { f == x || f.hasPrefix(x + ".") || f.hasSuffix("." + x) || f.contains("." + x + ".") }
        return hit(i) && !others.contains { let o = $0.lowercased(); return o != i && o.hasPrefix(i + ".") && hit(o) }
    }

    static let places: [(String, String)] = [
        ("Application Support", "дані програми"), ("Caches", "кеш"), ("Preferences", "налаштування"), ("Preferences/ByHost", "налаштування"), ("Containers", "дані програми"), ("Group Containers", "спільні дані"),
        ("Saved Application State", "стан вікон"), ("Logs", "журнали"), ("HTTPStorages", "дані сайтів"), ("WebKit", "дані сайтів"), ("Cookies", "дані сайтів"), ("Application Scripts", "скрипти"), ("LaunchAgents", "автозапуск")]

    static func leftovers(_ a: InstalledApp, _ all: [InstalledApp], base: URL = App.home.appendingPathComponent("Library")) -> [Leftover] {
        if App.demo { return [("Application Support/Discord", "дані програми", 412e6), ("Caches/com.hnc.Discord", "кеш", 138e6), ("Preferences/com.hnc.Discord.plist", "налаштування", 9e3)].map { Leftover(url: base.appendingPathComponent($0.0), kind: $0.1, size: $0.2, system: false) } }
        let others = all.map { $0.bundle }
        let twin = all.contains { $0.id != a.id && $0.name.lowercased() == a.name.lowercased() }
        var r: [Leftover] = []
        for (dir, kind) in places {
            for u in children(base.appendingPathComponent(dir)) {
                let n = u.lastPathComponent
                if n.hasPrefix("com.apple.") || n == "ByHost" { continue }
                let named = !twin && ["Application Support", "Caches", "Logs"].contains(dir) && n.lowercased() == a.name.lowercased() && a.name.count > 2
                if named || owns(n, a.bundle, others) { r.append(Leftover(url: u, kind: kind, size: sizeOf(u), system: false)) }
            }
        }
        for (dir, kind) in [("/Library/LaunchAgents", "служба"), ("/Library/LaunchDaemons", "служба"), ("/Library/PrivilegedHelperTools", "помічник")] {
            for u in children(URL(fileURLWithPath: dir)) where !u.lastPathComponent.hasPrefix("com.apple.") {
                var mine = owns(u.lastPathComponent, a.bundle, others)
                if !mine, u.pathExtension == "plist", let d = NSDictionary(contentsOf: u) as? [String: Any] {      // служба, що запускає файл зсередини цієї програми
                    mine = (((d["ProgramArguments"] as? [String]) ?? []) + [d["Program"] as? String].compactMap { $0 }).contains { $0.hasPrefix(a.url.path + "/") }
                }
                if mine { r.append(Leftover(url: u, kind: kind, size: sizeOf(u), system: true)) }
            }
        }
        return r
    }

    static func allowedUser(_ u: URL) -> Bool {
        let base = App.home.appendingPathComponent("Library").standardizedFileURL.path + "/", p = u.standardizedFileURL.path
        guard p.hasPrefix(base) else { return false }
        let rel = String(p.dropFirst(base.count))
        return places.contains { rel.hasPrefix($0.0 + "/") && rel.count > $0.0.count + 1 && !(rel.dropFirst($0.0.count + 1).contains("/")) }
    }
    static func allowedSystem(_ u: URL) -> Bool {
        let p = u.standardizedFileURL.path
        return ["/Library/LaunchAgents/", "/Library/LaunchDaemons/", "/Library/PrivilegedHelperTools/"].contains { p.hasPrefix($0) && !p.dropFirst($0.count).isEmpty && !p.dropFirst($0.count).contains("/") }
            && p.range(of: #"^[A-Za-z0-9._/ -]+$"#, options: .regularExpression) != nil && !u.lastPathComponent.hasPrefix("com.apple.")
    }

    static func trash(_ u: URL) -> Bool {
        if (try? FileManager.default.trashItem(at: u, resultingItemURL: nil)) != nil { return true }
        // Програму, яку ставив інший користувач або інсталятор, може прибрати Finder: він сам спитає пароль.
        run("/usr/bin/osascript", ["-e", "on run argv", "-e", "tell application \"Finder\" to delete (POSIX file (item 1 of argv) as alias)", "-e", "end run", u.path], timeout: 180)
        return !FileManager.default.fileExists(atPath: u.path)
    }

    static func close(_ a: InstalledApp) {
        let run1 = NSWorkspace.shared.runningApplications.filter { $0.bundleURL?.standardizedFileURL == a.url.standardizedFileURL }
        run1.forEach { $0.terminate() }
        for _ in 0..<20 where run1.contains(where: { !$0.isTerminated }) { Thread.sleep(forTimeInterval: 0.2) }
        run1.filter { !$0.isTerminated }.forEach { $0.forceTerminate() }
        for p in Proc.list() where p.path.hasPrefix(a.url.path + "/") && p.pid > 1 { kill(p.pid, SIGKILL) }
    }

    /// Повертає перелік того, що не вдалося прибрати.
    static func remove(_ a: InstalledApp, _ l: [Leftover]) -> [String] {
        close(a)
        var bad: [String] = []
        for x in l where !x.system && x.url.path.contains("/LaunchAgents/") { if let n = (NSDictionary(contentsOf: x.url) as? [String: Any])?["Label"] as? String { run("/bin/launchctl", ["bootout", "gui/\(getuid())/\(n)"]) } }
        if !trash(a.url) { return [a.name] }         // саму програму не прибрали — її даних не чіпаємо
        for x in l where !x.system { if !allowedUser(x.url) || !trash(x.url) { bad.append(x.url.lastPathComponent) } }
        let sys = l.filter { $0.system && allowedSystem($0.url) }
        if !sys.isEmpty {
            var c: [String] = []
            for x in sys {
                if x.url.pathExtension == "plist" { c.append("/bin/launchctl bootout \(x.url.path.contains("LaunchDaemons") ? "system" : "gui/\(getuid())") '\(x.url.path)' 2>/dev/null") }
                c.append("/bin/rm -f '\(x.url.path)'")
            }
            _ = runAdmin(c.joined(separator: "; ") + "; true", prompt: "«Тихий ПК» прибирає служби програми «\(a.name)».")
            bad += sys.filter { FileManager.default.fileExists(atPath: $0.url.path) }.map { $0.url.lastPathComponent }
        }
        return bad
    }
}

struct AppTile: View {
    var a: InstalledApp, act: () -> Void
    @State private var over = false
    var body: some View {
        Button(action: act) {
            VStack(spacing: 8) {
                Image(nsImage: Icons.of(a.url.path)).resizable().frame(width: 58, height: 58)
                Text(a.name).t(12, .medium).multilineTextAlignment(.center).lineLimit(2).frame(height: 32, alignment: .top)
            }.padding(.top, 12).padding(.horizontal, 6).padding(.bottom, 4).frame(maxWidth: .infinity)
                .background(RoundedRectangle(cornerRadius: 14, style: .continuous).fill(over ? C.field : Color.clear)).contentShape(Rectangle())
        }.buttonStyle(PlainButtonStyle()).onHover { over = $0 }.help(a.version.isEmpty ? a.name : "\(a.name), версія \(a.version)")
    }
}
struct UninstallPage: View {
    @State private var apps: [InstalledApp]?
    @State private var find = ""
    @State private var sel: InstalledApp?
    @State private var parts: [Leftover]?
    @State private var off = Set<String>()
    @State private var appSize = 0.0
    @State private var busy = false
    @State private var msg: (String, String, Bool)?
    var chosen: [Leftover] { (parts ?? []).filter { !off.contains($0.id) } }
    var body: some View {
        let l = (apps ?? []).filter { find.isEmpty || $0.name.lowercased().contains(find.lowercased()) }
        VStack(spacing: 16) {
            if let m = msg { Hero(icon: m.2 ? "checkmark" : "exclamationmark", color: m.2 ? C.hex(0x248A3D) : C.hex(0xD9730D), title: m.0, sub: m.1) }
            else { Hero(icon: "xmark.bin", color: C.hex(0x0071E3), title: busy ? "Видаляю…" : apps == nil ? "Шукаю програми…" : F.plural(apps!.count, "програма", "програми", "програм"), sub: "Закриє програму, навіть якщо вона зависла, і прибере її разом із залишками в Кошик.") }
            if let a = sel {
                Card {
                    HStack(spacing: 12) {
                        Image(nsImage: Icons.of(a.url.path)).resizable().frame(width: 40, height: 40)
                        VStack(alignment: .leading, spacing: 2) { Text(a.name).t(17, .semibold); Text("Версія \(a.version) · \(a.bundle)").t(12, .regular, C.ink2) }
                        Spacer(); Text(appSize > 0 ? F.bytes(appSize) : "…").t(13, .semibold)
                    }
                    Line()
                    if let p = parts {
                        Text(p.isEmpty ? "Залишків не знайдено." : "Разом із програмою. Зніми позначку, щоб щось залишити.").t(13, .regular, C.ink2).padding(.bottom, 4)
                        ForEach(p) { x in
                            Button(action: { if off.contains(x.id) { off.remove(x.id) } else { off.insert(x.id) } }) {
                                HStack(spacing: 10) {
                                    Image(systemName: off.contains(x.id) ? "circle" : "checkmark.circle.fill").font(.system(size: 16)).foregroundColor(off.contains(x.id) ? C.ink2 : C.blue)
                                    VStack(alignment: .leading, spacing: 1) { Text(x.url.lastPathComponent).t(13, .medium).lineLimit(1); Text(x.kind + (x.system ? ", для всієї системи" : "")).t(12, .regular, C.ink2) }
                                    Spacer(); Text(F.bytes(x.size)).t(12, .regular, C.ink2)
                                }.padding(.vertical, 4).contentShape(Rectangle())
                            }.buttonStyle(PlainButtonStyle())
                        }
                    } else { Text("Шукаю залишки…").t(13, .regular, C.ink2) }
                    HStack { Btn("Видалити", danger: true, off: busy || parts == nil) { go(a) }; Btn("Назад", off: busy) { sel = nil }; Btn("Показати у Finder") { NSWorkspace.shared.activateFileViewerSelecting([a.url]) } }.padding(.top, 12)
                }
            }
            if sel == nil {
                HStack { Image(systemName: "magnifyingglass").foregroundColor(C.ink2); TextField("Знайти програму", text: $find).textFieldStyle(PlainTextFieldStyle()).t(13) }.padding(.horizontal, 14).frame(height: 36).background(Capsule().fill(C.field))
                // Сітка значків, як у «Програмах» macOS.
                LazyVGrid(columns: [GridItem(.adaptive(minimum: 108, maximum: 150), spacing: 10)], spacing: 14) { ForEach(l) { a in AppTile(a: a) { pick(a) }.disabled(busy) } }.padding(.top, 6)
                if apps != nil, l.isEmpty { Text("Такої програми немає.").t(13, .regular, C.ink2) }
                Text("Натисни програму, щоб побачити, що буде видалено. Програм самої macOS тут немає: система не дозволяє їх видаляти.").t(12, .regular, C.ink2).fixedSize(horizontal: false, vertical: true).frame(maxWidth: .infinity, alignment: .leading)
            }
        }.onAppear(perform: load)
    }
    func load() { bg { let a = Uninstaller.apps(); ui { apps = a; if App.demo, Shots.detail { pick(a[1]) } } } }
    func pick(_ a: InstalledApp) {
        sel = a; parts = nil; off = []; msg = nil; appSize = 0
        let all = apps ?? []
        bg { let p = Uninstaller.leftovers(a, all), s = App.demo ? 361e6 : sizeOf(a.url); ui { if sel?.id == a.id { parts = p; appSize = s } } }
    }
    func go(_ a: InstalledApp) {
        let c = chosen, sys = c.filter { $0.system }.count
        var t = "Програма закриється, незбережене зникне. Вона й \(F.plural(c.count - sys, "залишок", "залишки", "залишків")) підуть у Кошик, звідки їх можна повернути."
        if sys > 0 { t += " Ще \(F.plural(sys, "службу", "служби", "служб")) для всієї системи буде видалено назавжди, macOS попросить пароль." }
        guard confirm("Видалити «\(a.name)»?", t, "Видалити"), !App.demo else { return }
        busy = true
        let total = appSize + c.reduce(0) { $0 + $1.size }
        bg {
            let bad = Uninstaller.remove(a, c), list = Uninstaller.apps()
            ui {
                busy = false; apps = list; sel = nil
                if bad == [a.name] { msg = ("«\(a.name)» не видалено", "macOS не дала прибрати програму. Дозволь «Тихому ПК» керувати програмами: Системні налаштування → Приватність і безпека → Керування програмами.", false) }
                else { msg = ("«\(a.name)» видалено", "\(F.bytes(total)) чекають у Кошику, місце звільниться після його очищення." + (bad.isEmpty ? "" : " Не вдалося прибрати: \(bad.joined(separator: ", "))."), bad.isEmpty) }
            }
        }
    }
}
