// Тихий ПК для Mac — оновлення. Релізи для Mac мають теги mac-1.0, mac-1.1 …, тому не плутаються з Windows-версією.
// Завантажений архів звіряється з контрольною сумою SHA-256, яку показує GitHub, і лише тоді ставиться.
import AppKit
import CryptoKit
import SwiftUI

final class Updater: ObservableObject {
    static let shared = Updater()
    enum State: Equatable { case idle, checking, latest, found, loading, installing, failed(String) }
    @Published var state: State = .idle
    @Published var version: String?
    private var asset: (url: URL, digest: String)?
    private var last = Date.distantPast, tried: String?
    private let started = Date()

    static func newer(_ a: String, _ b: String) -> Bool {
        let x = a.split(separator: ".").map { Int($0) ?? 0 }, y = b.split(separator: ".").map { Int($0) ?? 0 }
        for i in 0..<max(x.count, y.count) {
            let p = i < x.count ? x[i] : 0, q = i < y.count ? y[i] : 0
            if p != q { return p > q }
        }
        return false
    }

    func tick(_ e: Engine) {
        if Prefs.bool("UpdateCheck", true), Date().timeIntervalSince(last) > 3300, state != .loading, state != .installing { check(quiet: true) }
        guard Prefs.bool("UpdateAuto", true), state == .found, asset != nil, Stores.noise.step == nil, !Stores.silence.on, !Stores.silence.sounding, Stores.test.step == nil, let v = version, v != tried, canReplace else { return }
        // Одразу після запуску або коли Mac 3 хвилини ніхто не чіпає і гра не запущена.
        let any = CGEventType(rawValue: ~0)!
        let idle = CGEventSource.secondsSinceLastEventType(.combinedSessionState, eventType: any)
        if Date().timeIntervalSince(started) < 90 || (idle > 180 && Games.running(e.procs) == nil) { tried = v; install() }
    }

    func check(quiet: Bool) {
        if App.demo { return }
        last = Date()
        if !quiet { state = .checking }
        Updater.find(after: App.version) { hit, err in
            ui {
                if self.state == .loading || self.state == .installing { return }
                if let h = hit { self.version = h.version; self.asset = h.digest.map { (h.url, $0) }; self.state = .found }
                else if let e = err {
                    self.last = Date().addingTimeInterval(-2400)        // сама спробує ще раз за чверть години
                    if !quiet || self.state == .checking { self.state = .failed(e) }
                } else { self.version = nil; self.state = quiet && self.state != .checking ? .idle : .latest }
            }
        }
    }

    struct Hit { let version: String; let url: URL; let digest: String? }

    private static func get(_ s: String, _ done: @escaping (Data?, Int, Error?) -> Void) {
        var r = URLRequest(url: URL(string: s)!, timeoutInterval: 20)
        r.setValue("TyhyiPK-mac/\(App.version)", forHTTPHeaderField: "User-Agent")
        r.cachePolicy = .reloadIgnoringLocalCacheData
        URLSession.shared.dataTask(with: r) { d, resp, e in done(d, (resp as? HTTPURLResponse)?.statusCode ?? 0, e) }.resume()
    }

    /// Спершу питає API GitHub. Воно відповідає лише 60 разів на годину на одну адресу (через VPN вона спільна),
    /// тож коли API відмовляє, номер версії береться зі звичайної стрічки релізів, яка такого обмеження не має.
    static func find(after cur: String, _ done: @escaping (Hit?, String?) -> Void) {
        get("https://api.github.com/repos/\(App.repo)/releases?per_page=40") { d, code, _ in
            if code == 200, let d = d, let list = (try? JSONSerialization.jsonObject(with: d)) as? [[String: Any]] { done(pick(list, cur), nil); return }
            feed(after: cur, api: code, done)
        }
    }

    static func pick(_ list: [[String: Any]], _ cur: String) -> Hit? {
        var best: Hit?
        for rel in list {
            guard let tag = rel["tag_name"] as? String, tag.hasPrefix("mac-"), (rel["draft"] as? Bool) != true else { continue }
            let v = String(tag.dropFirst(4))
            guard newer(v, best?.version ?? cur), let assets = rel["assets"] as? [[String: Any]] else { continue }
            for a in assets where (a["name"] as? String) == "TyhyiPK-mac.zip" {
                if let u = (a["browser_download_url"] as? String).flatMap(URL.init), u.scheme == "https", u.host == "github.com",
                   let g = a["digest"] as? String, g.hasPrefix("sha256:") { best = Hit(version: v, url: u, digest: String(g.dropFirst(7)).lowercased()) }
            }
        }
        return best
    }

    static func tags(_ atom: String) -> [String] {
        guard let re = try? NSRegularExpression(pattern: "/releases/tag/mac-([0-9]+(?:\\.[0-9]+)*)\"") else { return [] }
        return re.matches(in: atom, range: NSRange(atom.startIndex..., in: atom)).compactMap { Range($0.range(at: 1), in: atom).map { String(atom[$0]) } }
    }

    static func feed(after cur: String, api: Int, _ done: @escaping (Hit?, String?) -> Void) {
        get("https://github.com/\(App.repo)/releases.atom") { d, code, e in
            guard code == 200, let d = d else {
                if e != nil { done(nil, "Немає зв'язку з GitHub. Перевір інтернет або VPN."); return }
                done(nil, api == 403 || api == 429 ? "GitHub тимчасово обмежив запити з твоєї мережі. Спробуй за годину або вимкни VPN." : "GitHub не відповів (код \(api)). Спробуй пізніше."); return
            }
            var best = cur
            for v in tags(String(decoding: d, as: UTF8.self)) where newer(v, best) { best = v }
            guard best != cur else { done(nil, nil); return }
            let base = "https://github.com/\(App.repo)/releases/download/mac-\(best)/TyhyiPK-mac.zip"
            get(base + ".sha256") { d, code, _ in
                let sum = code == 200 ? String(decoding: (d ?? Data()).prefix(64), as: UTF8.self).lowercased() : ""
                let ok = sum.count == 64 && sum.allSatisfy { $0.isHexDigit }
                done(Hit(version: best, url: URL(string: base)!, digest: ok ? sum : nil), nil)
            }
        }
    }

    /// Перевірка на сервері збирання: чи бачить версія 1.1 новіші, обома способами.
    static func test() {
        precondition(tags("<link href=\"https://github.com/a/b/releases/tag/mac-1.10\"/><link href=\"https://github.com/a/b/releases/tag/v5.9\"/>") == ["1.10"])
        for (name, f) in [("api+feed", { find(after: "1.1", $0) }), ("feed", { feed(after: "1.1", api: 403, $0) })] as [(String, (@escaping (Hit?, String?) -> Void) -> Void)] {
            let s = DispatchSemaphore(value: 0)
            f { h, e in print("update \(name): \(h?.version ?? "-") digest \(h?.digest ?? "-") error \(e ?? "-")"); s.signal() }
            _ = s.wait(timeout: .now() + 70)
        }
    }

    /// Програму можна замінити, лише якщо вона лежить у звичайній папці, а не відкрита просто з «Завантажень» у режимі карантину.
    var canReplace: Bool {
        let p = Bundle.main.bundlePath
        return p.hasSuffix(".app") && !p.contains("/AppTranslocation/") && !p.hasPrefix("/Volumes/")
            && FileManager.default.isWritableFile(atPath: (p as NSString).deletingLastPathComponent) && FileManager.default.isWritableFile(atPath: p)
    }

    func install() {
        guard let v = version else { return }
        // Без контрольної суми сама не ставить: відкриває сторінку релізу.
        guard let a = asset else { NSWorkspace.shared.open(URL(string: "https://github.com/\(App.repo)/releases/tag/mac-\(v)")!); return }
        guard canReplace else { state = .failed("Перенеси «Тихий ПК» у папку «Програми» й відкрий звідти — тоді оновлення стане саме."); return }
        state = .loading
        URLSession.shared.downloadTask(with: a.url) { f, _, _ in
            let err: String? = {
                guard let f = f, let data = try? Data(contentsOf: f) else { return "Не вдалося завантажити оновлення." }
                let sum = SHA256.hash(data: data).map { String(format: "%02x", $0) }.joined()
                guard sum == a.digest else { return "Файл оновлення пошкоджений, тому його не встановлено." }
                let fm = FileManager.default, dir = fm.temporaryDirectory.appendingPathComponent("tyhyi-\(UUID().uuidString)")
                try? fm.createDirectory(at: dir, withIntermediateDirectories: true)
                let zip = dir.appendingPathComponent("u.zip")
                guard (try? data.write(to: zip)) != nil, run("/usr/bin/ditto", ["-xk", zip.path, dir.path], timeout: 60).code == 0,
                      let app = children(dir).first(where: { $0.pathExtension == "app" }), let b = Bundle(url: app),
                      b.bundleIdentifier == Bundle.main.bundleIdentifier, b.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String == v,
                      run("/usr/bin/codesign", ["--verify", "--deep", app.path]).code == 0 else { return "Архів оновлення не пройшов перевірку." }
                ui { self.state = .installing }
                let cur = Bundle.main.bundleURL, old = cur.deletingLastPathComponent().appendingPathComponent(".TyhyiPK-old.app")
                try? fm.removeItem(at: old)
                do { try fm.moveItem(at: cur, to: old) } catch { return "Немає доступу до папки програми." }
                do { try fm.copyItem(at: app, to: cur) } catch {
                    try? fm.removeItem(at: cur); try? fm.moveItem(at: old, to: cur)      // повертаємо стару версію
                    return "Не вдалося замінити програму, стара версія на місці."
                }
                try? fm.removeItem(at: old); try? fm.removeItem(at: dir)
                Prefs.d.set(v, forKey: "UpdatedTo")
                return nil
            }()
            ui { if let e = err { self.state = .failed(e) } else { self.relaunch() } }
        }.resume()
    }

    private func relaunch() {
        let p = Process()
        p.executableURL = URL(fileURLWithPath: "/bin/sh")
        p.arguments = ["-c", "while /bin/kill -0 \"$1\" 2>/dev/null; do sleep 0.3; done; /usr/bin/open \"$2\"", "sh", "\(getpid())", Bundle.main.bundlePath]
        try? p.run()
        NSApp.terminate(nil)
    }
}
