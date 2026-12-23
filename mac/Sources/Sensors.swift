// Тихий ПК для Mac — датчики. Нічого не ставить у систему: читає те, що macOS віддає звичайній програмі.
// Intel: температури, вентилятори й споживання — із SMC. Apple Silicon: температури — через IOHID, решта — із SMC.
import Foundation
import IOKit
import Darwin

struct BatteryInfo: Equatable {
    var percent = 0, cycles = 0
    var health: Double?          // максимальна ємність, % від заводської
    var designMah = 0, fullMah = 0
    var charging = false, plugged = false
    var watts: Double?           // споживання, коли працює від батареї
    var into: Double?            // потужність заряджання
    var temp: Double?
    var minutes: Int?            // скільки лишилось до розряду або до повного
}

struct Snapshot {
    var time = Date()
    var cpu = 0.0
    var gpu: Double?
    var cpuTemp: Double?, gpuTemp: Double?
    var fans: [Double] = []
    var watts: Double?           // виміряне споживання всього Mac
    var memUsed = 0.0, memTotal = 1.0, swap = 0.0
    var down = 0.0, up = 0.0, diskR = 0.0, diskW = 0.0
    var free = 0.0, total = 1.0
    var battery: BatteryInfo?
    var hot: Double? { [cpuTemp, gpuTemp].compactMap { $0 }.max() }
    var fan: Double? { fans.max() }
}

// ── SMC ──
final class SMC {
    private var conn: io_connect_t = 0
    private var infos: [String: (size: UInt32, type: UInt32)] = [:]
    private(set) var ok = false

    init() {
        let s = IOServiceGetMatchingService(0, IOServiceMatching("AppleSMC"))
        guard s != 0 else { return }
        ok = IOServiceOpen(s, mach_task_self_, 0, &conn) == kIOReturnSuccess
        IOObjectRelease(s)
    }

    // Запит SMC — рівно 80 байтів: ключ @0, розмір @28, тип @32, результат @40, команда @42, дані @48.
    private func call(_ input: [UInt8]) -> [UInt8]? {
        var out = [UInt8](repeating: 0, count: 80), n = 80
        let r = input.withUnsafeBytes { i in
            out.withUnsafeMutableBytes { o in IOConnectCallStructMethod(conn, 2, i.baseAddress, 80, o.baseAddress, &n) }
        }
        return r == kIOReturnSuccess && out[40] == 0 ? out : nil
    }
    private func put(_ b: inout [UInt8], _ v: UInt32, _ at: Int) { for i in 0..<4 { b[at + i] = UInt8(truncatingIfNeeded: v >> UInt32(8 * i)) } }
    private func get(_ b: [UInt8], _ at: Int) -> UInt32 {
        var v: UInt32 = 0
        for i in 0..<4 { v |= UInt32(b[at + i]) << UInt32(8 * i) }
        return v
    }
    private func code(_ s: String) -> UInt32 { s.utf8.reduce(UInt32(0)) { ($0 << 8) | UInt32($1) } }

    /// Двобайтове число батареї: на Apple Silicon молодший байт перший, на Intel — старший. Неправдоподібне значення пробуємо навпаки.
    func word(_ key: String, _ range: ClosedRange<Int>) -> Int? {
        guard read(key) != nil, let b = last[key], b.count == 2 else { return nil }
        let le = Int(b[0]) | Int(b[1]) << 8, be = Int(b[0]) << 8 | Int(b[1])
        return (Machine.apple ? [le, be] : [be, le]).first { range.contains($0) }
    }
    private var last: [String: [UInt8]] = [:]

    func read(_ key: String) -> Double? {
        guard ok, key.utf8.count == 4 else { return nil }
        if infos[key] == nil {
            var q = [UInt8](repeating: 0, count: 80)
            put(&q, code(key), 0); q[42] = 9
            guard let a = call(q) else { infos[key] = (0, 0); return nil }
            infos[key] = (get(a, 28), get(a, 32))
        }
        guard let info = infos[key], info.size > 0, info.size <= 32 else { return nil }
        var q = [UInt8](repeating: 0, count: 80)
        put(&q, code(key), 0); put(&q, info.size, 28); q[42] = 5
        guard let a = call(q) else { return nil }
        let b = Array(a[48..<(48 + Int(info.size))])
        if key.hasPrefix("B0") { last[key] = b }
        let word: UInt16 = b.count >= 2 ? (UInt16(b[0]) << 8) | UInt16(b[1]) : 0
        if info.type == code("flt "), b.count == 4 { return Double(Float(bitPattern: get(b, 0))) }
        if info.type == code("ui8 ") { return Double(b[0]) }
        if b.count == 2 {
            if info.type == code("ui16") { return Double(word) }
            if info.type == code("sp78") { return Double(Int16(bitPattern: word)) / 256 }
            if info.type == code("fpe2") { return Double(word) / 4 }
            if info.type == code("sp96") { return Double(Int16(bitPattern: word)) / 64 }
        }
        return nil
    }
}

// ── Внутрішні датчики Apple Silicon (недокументований IOHID; якщо його немає — просто не буде температури) ──
@_silgen_name("IOHIDEventSystemClientCreate") private func HIDCreate(_ a: CFAllocator?) -> Unmanaged<AnyObject>?
@_silgen_name("IOHIDEventSystemClientSetMatching") private func HIDMatch(_ c: AnyObject, _ m: CFDictionary) -> Int32
@_silgen_name("IOHIDEventSystemClientCopyServices") private func HIDServices(_ c: AnyObject) -> Unmanaged<CFArray>?
@_silgen_name("IOHIDServiceClientCopyProperty") private func HIDProp(_ s: AnyObject, _ k: CFString) -> Unmanaged<AnyObject>?
@_silgen_name("IOHIDServiceClientCopyEvent") private func HIDEvent(_ s: AnyObject, _ t: Int64, _ o: Int32, _ x: Int64) -> Unmanaged<AnyObject>?
@_silgen_name("IOHIDEventGetFloatValue") private func HIDFloat(_ e: AnyObject, _ f: Int32) -> Double

final class HIDTemps {
    private var client: AnyObject?
    private var services: [(name: String, ref: AnyObject)] = []

    init() {
        #if arch(arm64)
        guard let c = HIDCreate(kCFAllocatorDefault)?.takeRetainedValue() else { return }
        client = c
        _ = HIDMatch(c, ["PrimaryUsagePage": 0xff00, "PrimaryUsage": 5] as CFDictionary)
        for s in (HIDServices(c)?.takeRetainedValue() as [AnyObject]?) ?? [] {
            if let n = HIDProp(s, "Product" as CFString)?.takeRetainedValue() as? String { services.append((n, s)) }
        }
        #endif
    }

    private(set) var battery: Double?

    func read() -> (cpu: Double?, gpu: Double?) {
        battery = nil
        var cpu: [Double] = [], gpu: [Double] = [], die: [Double] = []
        for (name, s) in services {
            guard let e = HIDEvent(s, 15, 0, 0)?.takeRetainedValue() else { continue }
            let t = HIDFloat(e, 15 << 16)
            guard t > 5, t < 125 else { continue }
            if name.lowercased().contains("battery") { battery = max(battery ?? 0, t) }
            else if name.hasPrefix("GPU") { gpu.append(t) }
            else if name.hasPrefix("pACC") || name.hasPrefix("eACC") { cpu.append(t) }
            else if name.contains("tdie") { die.append(t) }
        }
        func avgTop(_ a: [Double]) -> Double? {          // середнє з трьох найгарячіших — без випадкових стрибків
            let t = a.sorted(by: >).prefix(3)
            return t.isEmpty ? nil : t.reduce(0, +) / Double(t.count)
        }
        return (avgTop(cpu.isEmpty ? die : cpu), avgTop(gpu))
    }
}

final class Sampler {
    private let smc = SMC()
    private let hid = HIDTemps()
    private var lastCPU: [UInt32] = []
    private var lastNet: [String: (UInt32, UInt32)] = [:]
    private var lastDisk: (Double, Double)?
    private var lastTime: Date?

    func sample() -> Snapshot {
        if App.demo { return Demo.snapshot }
        var s = Snapshot()
        let dt = lastTime.map { max(0.2, s.time.timeIntervalSince($0)) }
        lastTime = s.time
        s.cpu = cpuLoad()
        s.gpu = gpuLoad()
        let t = hid.read()
        s.cpuTemp = t.cpu ?? firstTemp(["TC0P", "TC0D", "TC0E", "TC0F", "TCXC", "TC0C"])
        s.gpuTemp = t.gpu ?? firstTemp(["TG0P", "TG0D", "TCGC"])
        let count = Int(smc.read("FNum") ?? 0)
        if count > 0 && count < 9 { s.fans = (0..<count).compactMap { smc.read("F\($0)Ac") } }
        s.battery = battery()
        if let w = smc.read("PSTR"), w > 0.3, w < 600 { s.watts = w }
        if let b = s.battery, !b.plugged, let w = b.watts { s.watts = w }
        memory(&s)
        if let dt = dt { rates(&s, dt) } else { var x = Snapshot(); rates(&x, 1) }
        if let v = try? App.home.resourceValues(forKeys: [.volumeAvailableCapacityForImportantUsageKey, .volumeTotalCapacityKey]) {
            s.free = Double(v.volumeAvailableCapacityForImportantUsage ?? 0)
            s.total = Double(max(1, v.volumeTotalCapacity ?? 1))
        }
        return s
    }

    private func firstTemp(_ keys: [String]) -> Double? {
        for k in keys { if let t = smc.read(k), t > 5, t < 125 { return t } }
        return nil
    }

    private func cpuLoad() -> Double {
        var info = host_cpu_load_info()
        var n = mach_msg_type_number_t(MemoryLayout<host_cpu_load_info>.stride / MemoryLayout<integer_t>.stride)
        let r = withUnsafeMutablePointer(to: &info) { p in
            p.withMemoryRebound(to: integer_t.self, capacity: Int(n)) { host_statistics(mach_host_self(), HOST_CPU_LOAD_INFO, $0, &n) }
        }
        guard r == KERN_SUCCESS else { return 0 }
        let now: [UInt32] = [info.cpu_ticks.0, info.cpu_ticks.1, info.cpu_ticks.2, info.cpu_ticks.3]   // user, system, idle, nice
        let old = lastCPU
        lastCPU = now
        guard old.count == 4 else { return 0 }
        let d = (0..<4).map { Double(now[$0] &- old[$0]) }
        let all = d.reduce(0, +)
        return all > 0 ? 100 * (all - d[2]) / all : 0
    }

    private func gpuLoad() -> Double? {
        var it: io_iterator_t = 0
        guard IOServiceGetMatchingServices(0, IOServiceMatching("IOAccelerator"), &it) == kIOReturnSuccess else { return nil }
        defer { IOObjectRelease(it) }
        var best: Double?
        while true {
            let e = IOIteratorNext(it)
            if e == 0 { break }
            if let p = IORegistryEntryCreateCFProperty(e, "PerformanceStatistics" as CFString, kCFAllocatorDefault, 0)?.takeRetainedValue() as? [String: Any],
               let v = (p["Device Utilization %"] ?? p["GPU Activity(%)"]) as? NSNumber { best = max(best ?? 0, v.doubleValue) }
            IOObjectRelease(e)
        }
        return best
    }

    private func memory(_ s: inout Snapshot) {
        s.memTotal = Double(ProcessInfo.processInfo.physicalMemory)
        var v = vm_statistics64()
        var n = mach_msg_type_number_t(MemoryLayout<vm_statistics64>.stride / MemoryLayout<integer_t>.stride)
        let r = withUnsafeMutablePointer(to: &v) { p in
            p.withMemoryRebound(to: integer_t.self, capacity: Int(n)) { host_statistics64(mach_host_self(), HOST_VM_INFO64, $0, &n) }
        }
        if r == KERN_SUCCESS {      // як «Використано» в Моніторі активності
            let pages = Double(v.internal_page_count) - Double(v.purgeable_count) + Double(v.wire_count) + Double(v.compressor_page_count)
            s.memUsed = max(0, pages) * Double(getpagesize())
        }
        var sw = xsw_usage(), len = MemoryLayout<xsw_usage>.stride
        if sysctlbyname("vm.swapusage", &sw, &len, nil, 0) == 0 { s.swap = Double(sw.xsu_used) }
    }

    private func rates(_ s: inout Snapshot, _ dt: Double) {
        var ifa: UnsafeMutablePointer<ifaddrs>?
        if getifaddrs(&ifa) == 0 {
            var p = ifa, d = 0.0, u = 0.0
            while let i = p {
                let name = String(cString: i.pointee.ifa_name)
                if name.hasPrefix("en"), let a = i.pointee.ifa_addr, a.pointee.sa_family == UInt8(AF_LINK), let raw = i.pointee.ifa_data {
                    let x = raw.assumingMemoryBound(to: if_data.self).pointee
                    if let l = lastNet[name] { d += Double(x.ifi_ibytes &- l.0); u += Double(x.ifi_obytes &- l.1) }   // лічильник 32-бітний, &- враховує перехід через нуль
                    lastNet[name] = (x.ifi_ibytes, x.ifi_obytes)
                }
                p = i.pointee.ifa_next
            }
            freeifaddrs(ifa)
            s.down = d / dt; s.up = u / dt
        }
        var it: io_iterator_t = 0, r = 0.0, w = 0.0
        if IOServiceGetMatchingServices(0, IOServiceMatching("IOBlockStorageDriver"), &it) == kIOReturnSuccess {
            while true {
                let e = IOIteratorNext(it)
                if e == 0 { break }
                if let st = IORegistryEntryCreateCFProperty(e, "Statistics" as CFString, kCFAllocatorDefault, 0)?.takeRetainedValue() as? [String: Any] {
                    r += (st["Bytes (Read)"] as? NSNumber)?.doubleValue ?? 0
                    w += (st["Bytes (Write)"] as? NSNumber)?.doubleValue ?? 0
                }
                IOObjectRelease(e)
            }
            IOObjectRelease(it)
            if let l = lastDisk { s.diskR = max(0, r - l.0) / dt; s.diskW = max(0, w - l.1) / dt }
            lastDisk = (r, w)
        }
    }

    /// Для перевірки: які поля про батарею віддає ця macOS (без серійних номерів).
    static func dump() {
        let e = IOServiceGetMatchingService(0, IOServiceMatching("AppleSmartBattery"))
        var un: Unmanaged<CFMutableDictionary>?
        if e != 0, IORegistryEntryCreateCFProperties(e, &un, kCFAllocatorDefault, 0) == kIOReturnSuccess, let d = un?.takeRetainedValue() as? [String: Any] {
            print("battery keys \(d.keys.sorted())"); print("battery inner \((d["BatteryData"] as? [String: Any])?.keys.sorted() ?? [])")
        }
        let s = SMC(), h = HIDTemps(); _ = h.read()
        print("battery smc \(s.word("B0DC", 1000...20000) ?? -1) \(s.word("B0FC", 500...20000) ?? -1) temp \(h.battery ?? s.read("TB0T") ?? -1)")
    }

    private func battery() -> BatteryInfo? {
        let e = IOServiceGetMatchingService(0, IOServiceMatching("AppleSmartBattery"))
        guard e != 0 else { return nil }
        defer { IOObjectRelease(e) }
        var un: Unmanaged<CFMutableDictionary>?
        guard IORegistryEntryCreateCFProperties(e, &un, kCFAllocatorDefault, 0) == kIOReturnSuccess,
              let d = un?.takeRetainedValue() as? [String: Any], (d["BatteryInstalled"] as? Bool) ?? true else { return nil }
        // У macOS 27 частини полів угорі вже немає: дивимось і вкладений розділ BatteryData, а далі питаємо контролер живлення (SMC).
        let inner = d["BatteryData"] as? [String: Any] ?? [:]
        func i(_ k: String) -> Int? { ((d[k] ?? inner[k]) as? NSNumber)?.intValue }
        func pos(_ v: Int?) -> Int? { v.flatMap { $0 > 0 ? $0 : nil } }
        var b = BatteryInfo()
        // Apple Silicon: Current/MaxCapacity — відсотки; Intel: мА·год. Частка однакова.
        let cur = i("CurrentCapacity") ?? 0, mx = max(1, i("MaxCapacity") ?? 100)
        b.percent = min(100, Int((Double(cur) * 100 / Double(mx)).rounded()))
        b.cycles = i("CycleCount") ?? smc.word("B0CT", 0...5000) ?? 0
        b.designMah = pos(i("DesignCapacity")) ?? smc.word("B0DC", 1000...20000) ?? 0
        b.fullMah = pos(i("NominalChargeCapacity")) ?? pos(i("AppleRawMaxCapacity")) ?? (mx > 100 ? mx : smc.word("B0FC", 500...20000) ?? 0)
        // Максимальна ємність — та сама, що в «Системних налаштуваннях»; якщо macOS її не каже — рахуємо самі.
        if let h = SystemHealth.value { b.health = h }
        else if b.designMah > 0, b.fullMah > 0 { b.health = min(100, 100 * Double(b.fullMah) / Double(b.designMah)) }
        b.charging = (d["IsCharging"] as? Bool) ?? false
        b.plugged = (d["ExternalConnected"] as? Bool) ?? false
        if let t = i("Temperature"), t > 0, t < 10000 { b.temp = Double(t) / 100 }
        else { b.temp = hid.battery ?? firstTemp(["TB0T", "TB1T", "TB2T"]) }
        if let v = i("Voltage"), let a = (d["InstantAmperage"] ?? d["Amperage"]) as? NSNumber {
            let amp = Double(a.int64Value)
            if !b.plugged, amp < 0, amp > -30000 { b.watts = Double(v) * -amp / 1e6 }
            if b.plugged, amp > 0, amp < 30000 { b.into = Double(v) * amp / 1e6 }
        }
        if let m = i("TimeRemaining"), m > 0, m < 6000 { b.minutes = m }
        return b
    }
}

/// Максимальна ємність батареї за даними самої macOS. Читається рідко й у фоні: запит триває секунду-дві.
enum SystemHealth {
    private static let lock = NSLock()
    private static var v: Double?, at: Date?
    static var value: Double? {
        lock.lock(); defer { lock.unlock() }
        if at == nil || Date().timeIntervalSince(at!) > 6 * 3600 { at = Date(); bg { let x = read(); lock.lock(); if x != nil { v = x }; lock.unlock() } }
        return v
    }
    static func read() -> Double? {
        let o = run("/usr/sbin/system_profiler", ["SPPowerDataType", "-json"], timeout: 40).out
        guard let j = try? JSONSerialization.jsonObject(with: Data(o.utf8)) else { return nil }
        return find(j)
    }
    static func find(_ x: Any) -> Double? {
        if let a = x as? [Any] { return a.lazy.compactMap(find).first }
        guard let d = x as? [String: Any] else { return nil }
        if let s = d["sppower_battery_health_maximum_capacity"] {
            let n = Double("\(s)".filter { $0.isNumber })
            if let n = n, n > 0, n <= 100 { return n }
        }
        return d.values.lazy.compactMap(find).first
    }
}

enum Machine {
    static func sys(_ k: String) -> String {
        var n = 0
        guard sysctlbyname(k, nil, &n, nil, 0) == 0, n > 0 else { return "" }
        var b = [CChar](repeating: 0, count: n)
        sysctlbyname(k, &b, &n, nil, 0)
        return String(cString: b)
    }
    static let model = App.demo ? "Mac14,2" : sys("hw.model")
    static let chip = App.demo ? "Apple M2" : sys("machdep.cpu.brand_string").replacingOccurrences(of: "(R)", with: "").replacingOccurrences(of: "(TM)", with: "")
    static let apple = chip.hasPrefix("Apple")
    static let laptop: Bool = {
        if App.demo { return true }
        let e = IOServiceGetMatchingService(0, IOServiceMatching("AppleSmartBattery"))
        if e != 0 { IOObjectRelease(e) }
        return e != 0
    }()
    static var os: String {
        let v = ProcessInfo.processInfo.operatingSystemVersion
        return "macOS \(v.majorVersion).\(v.minorVersion)"
    }
}

enum Demo {
    static var snapshot: Snapshot {
        var s = Snapshot()
        s.cpu = 18; s.gpu = 9; s.cpuTemp = 47; s.gpuTemp = 43; s.watts = 8.4
        s.memTotal = 16 * 1073741824; s.memUsed = 9.2 * 1073741824; s.swap = 3e8
        s.down = 1.4e6; s.up = 9e4; s.diskR = 3e6; s.diskW = 1.1e6; s.free = 142e9; s.total = 494e9
        s.battery = BatteryInfo(percent: 74, cycles: 212, health: 91, designMah: 4563, fullMah: 4152, charging: false, plugged: false, watts: 8.4, temp: 30.4, minutes: 402)
        return s
    }
}
