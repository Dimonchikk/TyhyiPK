// Тихий ПК для Mac — спільне: шляхи, налаштування, запуск команд, формати чисел.
// Вимоги: macOS 11 і новіші, Intel та Apple Silicon. Усе, що новіше за 11, — лише за #available.
import AppKit
import SwiftUI

enum App {
    static let version = "1.5"
    static let repo = "Dimonchikk/TyhyiPK"
    static let telegram = URL(string: "https://t.me/tyhyi_pk")!
    static let releases = URL(string: "https://github.com/Dimonchikk/TyhyiPK/releases")!
    /// Знімки вікон на сервері збирання: вигадані показники, жодних дій із системою.
    static let demo = CommandLine.arguments.contains("--demo")
    static let home = FileManager.default.homeDirectoryForCurrentUser
    static let support: URL = {
        let u = home.appendingPathComponent("Library/Application Support/TyhyiPK")
        try? FileManager.default.createDirectory(at: u, withIntermediateDirectories: true)
        return u
    }()
}

enum Prefs {
    static let d = UserDefaults.standard
    static func bool(_ k: String, _ def: Bool) -> Bool { d.object(forKey: k) == nil ? def : d.bool(forKey: k) }
    static func num(_ k: String, _ def: Double) -> Double { d.object(forKey: k) == nil ? def : d.double(forKey: k) }
    static func str(_ k: String, _ def: String) -> String { d.string(forKey: k) ?? def }
}

struct CmdResult { var out: String; var code: Int32 }

/// Запустити системну команду без оболонки. Викликати лише у фоні.
@discardableResult
func run(_ path: String, _ args: [String], timeout: Double = 20) -> CmdResult {
    let p = Process(), pipe = Pipe()
    p.executableURL = URL(fileURLWithPath: path)
    p.arguments = args
    var env = ProcessInfo.processInfo.environment
    env["LC_ALL"] = "en_US.UTF-8"      // крапка в дробах, англійські назви полів
    p.environment = env
    p.standardOutput = pipe
    p.standardError = pipe
    p.standardInput = FileHandle.nullDevice
    do { try p.run() } catch { return CmdResult(out: error.localizedDescription, code: -1) }
    let killer = DispatchWorkItem { if p.isRunning { p.terminate() } }
    DispatchQueue.global().asyncAfter(deadline: .now() + timeout, execute: killer)
    let data = pipe.fileHandleForReading.readDataToEndOfFile()
    p.waitUntilExit()
    killer.cancel()
    return CmdResult(out: String(decoding: data, as: UTF8.self), code: p.terminationStatus)
}

/// Команда з правами адміністратора: macOS сама показує вікно з паролем, програма його не бачить.
func runAdmin(_ command: String, prompt: String, timeout: Double = 900) -> CmdResult {
    func q(_ s: String) -> String { "\"" + s.replacingOccurrences(of: "\\", with: "\\\\").replacingOccurrences(of: "\"", with: "\\\"") + "\"" }
    return run("/usr/bin/osascript", ["-e", "do shell script \(q(command)) with prompt \(q(prompt)) with administrator privileges"], timeout: timeout)
}

func bg(_ work: @escaping () -> Void) { DispatchQueue.global(qos: .utility).async(execute: work) }
func ui(_ work: @escaping () -> Void) { DispatchQueue.main.async(execute: work) }

enum F {
    static func deg(_ v: Double?) -> String { v.map { "\(Int($0.rounded()))°" } ?? "—" }
    static func pct(_ v: Double?) -> String { v.map { "\(Int($0.rounded()))%" } ?? "—" }
    static func watt(_ v: Double?) -> String { v.map { $0 < 10 ? n($0, 1) + " Вт" : "\(Int($0.rounded())) Вт" } ?? "—" }
    static func n(_ v: Double, _ digits: Int) -> String { String(format: "%.\(digits)f", v).replacingOccurrences(of: ".", with: ",") }
    /// Електрика: малі числа — у Вт·год, щоб не бачити «0,00 кВт·год».
    static func energy(_ k: Double) -> String { k < 0.1 ? n(k * 1000, k < 0.01 ? 1 : 0) + " Вт·год" : n(k, 2) + " кВт·год" }
    static func bytes(_ b: Double) -> String {
        if b >= 1e9 { return n(b / 1e9, b >= 1e11 ? 0 : 1) + " ГБ" }      // десяткові ГБ, як у Finder
        if b >= 1e6 { return "\(Int((b / 1e6).rounded())) МБ" }
        return "\(Int((b / 1e3).rounded())) КБ"
    }
    static func ram(_ b: Double) -> String { n(b / 1073741824, 1) + " ГБ" }
    static func speed(_ b: Double) -> String { b >= 1e6 ? n(b / 1e6, 1) + " МБ/с" : "\(Int(b / 1e3)) КБ/с" }
    static func time(_ sec: Double) -> String {
        let m = Int(sec / 60)
        return m >= 60 ? "\(m / 60) год \(m % 60) хв" : "\(m) хв"
    }
    static func day(_ d: Date) -> String {
        let f = DateFormatter(); f.locale = Locale(identifier: "en_US_POSIX"); f.dateFormat = "yyyy-MM-dd"
        return f.string(from: d)
    }
    static func date(_ s: String) -> Date? {
        let f = DateFormatter(); f.locale = Locale(identifier: "en_US_POSIX"); f.dateFormat = "yyyy-MM-dd"
        return f.date(from: s)
    }
    static func ua(_ d: Date, _ format: String) -> String {
        let f = DateFormatter(); f.locale = Locale(identifier: "uk_UA"); f.dateFormat = format
        return f.string(from: d)
    }
    /// 1 програма, 2 програми, 5 програм
    static func plural(_ n: Int, _ one: String, _ few: String, _ many: String) -> String {
        let a = n % 100, b = n % 10
        let w = a >= 11 && a <= 14 ? many : b == 1 ? one : (2...4).contains(b) ? few : many
        return "\(n) \(w)"
    }
}

func loadJSON<T: Decodable>(_ name: String, _ def: T) -> T {
    if App.demo { return def }
    guard let d = try? Data(contentsOf: App.support.appendingPathComponent(name)) else { return def }
    return (try? JSONDecoder().decode(T.self, from: d)) ?? def
}
func saveJSON<T: Encodable>(_ name: String, _ v: T) {
    if App.demo { return }
    if let d = try? JSONEncoder().encode(v) { try? d.write(to: App.support.appendingPathComponent(name), options: .atomic) }
}

func sizeOf(_ url: URL) -> Double {
    guard FileManager.default.fileExists(atPath: url.path) else { return 0 }
    let r = run("/usr/bin/du", ["-skx", url.path], timeout: 180)
    // du може поскаржитися на закриті папки — рядок із сумою все одно останній.
    for line in r.out.split(separator: "\n").reversed() {
        let f = line.split(separator: "\t")
        if f.count == 2, let kb = Double(f[0].trimmingCharacters(in: .whitespaces)) { return kb * 1024 }
    }
    return 0
}
func children(_ u: URL) -> [URL] {
    (try? FileManager.default.contentsOfDirectory(at: u, includingPropertiesForKeys: [.isDirectoryKey, .contentModificationDateKey])) ?? []
}
