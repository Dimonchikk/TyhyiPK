// Тихий ПК для Mac — кольори, теми й елементи інтерфейсу.
import AppKit
import SwiftUI

enum Look: String, CaseIterable { case light, dark, glass }

final class Theme: ObservableObject {
    static let shared = Theme()
    @Published var look: Look = Look(rawValue: Prefs.str("Look", "")) ?? (NSApp.effectiveAppearance.bestMatch(from: [.aqua, .darkAqua]) == .darkAqua ? .dark : .light)
    func set(_ l: Look) { look = l; if !App.demo { Prefs.d.set(l.rawValue, forKey: "Look") }; Windows.style() }
}

enum C {
    static var l: Look { Theme.shared.look }
    static func hex(_ v: UInt32, _ a: Double = 1) -> Color { Color(.sRGB, red: Double(v >> 16 & 255) / 255, green: Double(v >> 8 & 255) / 255, blue: Double(v & 255) / 255, opacity: a) }
    static var bg: Color { l == .light ? hex(0xF5F5F7) : l == .dark ? hex(0x161617) : hex(0x101018, 0.35) }
    static var side: Color { l == .light ? hex(0xECECEF) : l == .dark ? hex(0x1D1D1F) : hex(0xFFFFFF, 0.05) }
    static var card: Color { l == .light ? .white : l == .dark ? hex(0x242426) : hex(0xFFFFFF, 0.10) }
    static var field: Color { l == .light ? hex(0xE8E8ED) : l == .dark ? hex(0x323235) : hex(0xFFFFFF, 0.14) }
    static var line: Color { l == .light ? hex(0x000000, 0.08) : hex(0xFFFFFF, l == .dark ? 0.09 : 0.16) }
    static var ink: Color { l == .light ? hex(0x1D1D1F) : hex(0xF5F5F7) }
    static var ink2: Color { l == .light ? hex(0x5F5F66) : l == .dark ? hex(0xA1A1A8) : hex(0xFFFFFF, 0.74) }
    static var blue: Color { l == .light ? hex(0x0071E3) : hex(0x2997FF) }
    static var green: Color { l == .light ? hex(0x248A3D) : hex(0x30D158) }
    static var orange: Color { l == .light ? hex(0xC93400) : hex(0xFF9F0A) }
    static var red: Color { l == .light ? hex(0xD70015) : hex(0xFF453A) }
    static var gray: Color { l == .light ? hex(0x6E6E73) : hex(0x98989D) }
    static let purple = hex(0xAF52DE), teal = hex(0x32ADC7), pink = hex(0xFF5C87)
}

struct Blur: NSViewRepresentable {
    func makeNSView(context: Context) -> NSVisualEffectView {
        let v = NSVisualEffectView(); v.material = .hudWindow; v.blendingMode = .behindWindow; v.state = .active; return v
    }
    func updateNSView(_ v: NSVisualEffectView, context: Context) {}
}

struct FanShape: Shape {
    func path(in r: CGRect) -> Path {
        var p = Path()
        let c = CGPoint(x: r.midX, y: r.midY), R = min(r.width, r.height) / 2
        for i in 0..<4 {
            let a = Double(i) * .pi / 2
            func pt(_ d: Double, _ o: Double) -> CGPoint { CGPoint(x: c.x + R * CGFloat(d * cos(a + o)), y: c.y + R * CGFloat(d * sin(a + o))) }
            p.move(to: pt(0.16, 0))
            p.addCurve(to: pt(0.95, 0.95), control1: pt(0.55, -0.45), control2: pt(1.05, 0.15))
            p.addCurve(to: pt(0.16, 1.2), control1: pt(0.8, 1.35), control2: pt(0.45, 1.05))
            p.closeSubpath()
        }
        p.addEllipse(in: CGRect(x: c.x - R * 0.17, y: c.y - R * 0.17, width: R * 0.34, height: R * 0.34))
        return p
    }
}
struct Logo: View {
    var size: CGFloat
    var body: some View {
        ZStack {
            RoundedRectangle(cornerRadius: size * 0.24, style: .continuous).fill(LinearGradient(gradient: Gradient(colors: [C.hex(0x3FA9FF), C.hex(0x0062D6)]), startPoint: .top, endPoint: .bottom))
            FanShape().fill(Color.white).padding(size * 0.17)
        }.frame(width: size, height: size)
    }
}

extension View {
    func t(_ size: CGFloat = 13, _ w: Font.Weight = .regular, _ c: Color? = nil) -> some View { font(.system(size: size, weight: w)).foregroundColor(c ?? C.ink) }
}

private struct FillKey: EnvironmentKey { static let defaultValue = false }
extension EnvironmentValues { var fillCard: Bool { get { self[FillKey.self] } set { self[FillKey.self] = newValue } } }

/// Тло картки. У темі «Скло» — напівпрозоре, зі світлим відблиском по верхньому краю.
struct Plate: View {
    var body: some View {
        let r = RoundedRectangle(cornerRadius: 14, style: .continuous)
        if C.l == .glass {
            r.fill(LinearGradient(gradient: Gradient(colors: [C.hex(0xFFFFFF, 0.17), C.hex(0xFFFFFF, 0.07)]), startPoint: .topLeading, endPoint: .bottomTrailing))
                .overlay(r.strokeBorder(LinearGradient(gradient: Gradient(colors: [C.hex(0xFFFFFF, 0.50), C.hex(0xFFFFFF, 0.10), C.hex(0xFFFFFF, 0.20)]), startPoint: .topLeading, endPoint: .bottomTrailing), lineWidth: 1))
        } else { r.fill(C.card).overlay(r.strokeBorder(C.line, lineWidth: 1)) }
    }
}

struct Card<V: View>: View {
    @Environment(\.fillCard) var fill
    var title: String?, sub: String?
    @ViewBuilder var content: () -> V
    init(_ title: String? = nil, _ sub: String? = nil, @ViewBuilder content: @escaping () -> V) { self.title = title; self.sub = sub; self.content = content }
    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            if let h = title {
                HStack(alignment: .firstTextBaseline, spacing: 8) {
                    Text(h).t(15, .semibold)
                    if let s = sub { Text(s).t(12, .regular, C.ink2).fixedSize(horizontal: false, vertical: true) }
                    Spacer(minLength: 0)
                }.padding(.horizontal, 4)
            }
            VStack(alignment: .leading, spacing: 0, content: content)
                .padding(16).frame(maxWidth: .infinity, maxHeight: fill ? .infinity : nil, alignment: .topLeading)
                .background(Plate())
        }
    }
}
struct Line: View { var body: some View { Rectangle().fill(C.line).frame(height: 1).padding(.vertical, 10) } }

/// Велика картка-висновок угорі сторінки.
struct Hero: View {
    var icon: String, color: Color, title: String, sub: String
    var progress: Double? = nil
    var body: some View {
        HStack(spacing: 14) {
            Image(systemName: icon).font(.system(size: 21, weight: .semibold)).foregroundColor(.white).frame(width: 44, height: 44)
                .background(RoundedRectangle(cornerRadius: 12, style: .continuous).fill(color))
            VStack(alignment: .leading, spacing: 3) {
                Text(title).t(18, .semibold).fixedSize(horizontal: false, vertical: true)
                if !sub.isEmpty { Text(sub).t(13, .regular, C.ink2).fixedSize(horizontal: false, vertical: true) }
                if let p = progress { Bar(value: p, color: C.blue).frame(height: 6).padding(.top, 5) }
            }
            Spacer(minLength: 0)
        }
        .padding(16).background(Plate())
    }
}
struct Bar: View {
    var value: Double, color: Color
    var body: some View {
        GeometryReader { g in
            ZStack(alignment: .leading) { Capsule().fill(C.field); Capsule().fill(color).frame(width: max(g.size.height, g.size.width * CGFloat(min(1, max(0, value))))) }
        }
    }
}
struct Stat: View {
    var name: String, value: String, color: Color? = nil
    init(_ n: String, _ v: String, _ c: Color? = nil) { name = n; value = v; color = c }
    var body: some View {
        VStack(alignment: .leading, spacing: 3) {
            Text(name).t(12, .regular, C.ink2).lineLimit(1)
            Text(value).t(20, .semibold, color).lineLimit(1).minimumScaleFactor(0.6)
        }.frame(maxWidth: .infinity, alignment: .leading)
    }
}
struct Stats: View {
    var items: [Stat]
    init(_ i: [Stat]) { items = i }
    var body: some View { HStack(alignment: .top, spacing: 12) { ForEach(0..<items.count, id: \.self) { items[$0] } } }
}

struct Btn: View {
    var title: String, main = false, danger = false, off = false, act: () -> Void
    init(_ t: String, main: Bool = false, danger: Bool = false, off: Bool = false, _ a: @escaping () -> Void) { title = t; self.main = main; self.danger = danger; self.off = off; act = a }
    var body: some View {
        Button(action: act) {
            Text(title).font(.system(size: 13, weight: .semibold)).lineLimit(1).foregroundColor(main ? .white : danger ? C.red : C.ink)
                .padding(.horizontal, 14).frame(height: 30)
                .background(Capsule().fill(main ? C.hex(0x0071E3) : C.field)).contentShape(Capsule())
        }.buttonStyle(PlainButtonStyle()).disabled(off).opacity(off ? 0.45 : 1)
    }
}

/// Перемикач із кількох варіантів.
struct Pick<T: Hashable>: View {
    var items: [(T, String)], sel: T?, color: (T) -> Color = { _ in C.hex(0x0071E3) }, act: (T) -> Void
    var body: some View {
        HStack(spacing: 2) {
            ForEach(0..<items.count, id: \.self) { i in
                let on = items[i].0 == sel
                Button(action: { act(items[i].0) }) {
                    Text(items[i].1).font(.system(size: 13, weight: on ? .semibold : .medium)).lineLimit(1).minimumScaleFactor(0.8).foregroundColor(on ? .white : C.ink)
                        .padding(.horizontal, 8).frame(maxWidth: .infinity).frame(height: 28)
                        .background(Capsule().fill(on ? color(items[i].0) : Color.clear)).contentShape(Capsule())
                }.buttonStyle(PlainButtonStyle())
            }
        }.padding(3).background(Capsule().fill(C.field))
    }
}

/// Рядок налаштування з перемикачем, що пам'ятає вибір.
struct Toggler: View {
    var title: String, note: String, key: String, def: Bool, changed: (Bool) -> Void
    @State private var on: Bool
    init(_ t: String, _ n: String, _ k: String, _ d: Bool, _ c: @escaping (Bool) -> Void = { _ in }) { title = t; note = n; key = k; def = d; changed = c; _on = State(initialValue: Prefs.bool(k, d)) }
    var body: some View {
        Flip(title: title, note: note, on: on) { on = $0; Prefs.d.set($0, forKey: key); changed($0); Engine.shared.evaluate() }
    }
}
struct Flip: View {
    var title: String, note: String, on: Bool, act: (Bool) -> Void
    var body: some View {
        HStack(spacing: 12) {
            VStack(alignment: .leading, spacing: 2) {
                Text(title).t(13, .semibold)
                if !note.isEmpty { Text(note).t(12, .regular, C.ink2).fixedSize(horizontal: false, vertical: true) }
            }
            Spacer(minLength: 8)
            Toggle("", isOn: Binding(get: { on }, set: act)).toggleStyle(SwitchToggleStyle(tint: C.green)).labelsHidden().accessibilityLabel(Text(title))
        }
    }
}

struct Row<V: View>: View {
    var title: String, note: String
    @ViewBuilder var right: () -> V
    init(_ t: String, _ n: String = "", @ViewBuilder right: @escaping () -> V) { title = t; note = n; self.right = right }
    var body: some View {
        HStack(spacing: 12) {
            VStack(alignment: .leading, spacing: 2) {
                Text(title).t(13, .semibold).lineLimit(2)
                if !note.isEmpty { Text(note).t(12, .regular, C.ink2).fixedSize(horizontal: false, vertical: true) }
            }
            Spacer(minLength: 8)
            right()
        }.padding(.vertical, 6)
    }
}
struct Pill: View {
    var text: String, color: Color
    init(_ t: String, _ c: Color) { text = t; color = c }
    var body: some View { Text(text).t(11, .semibold, color).padding(.horizontal, 8).padding(.vertical, 3).background(Capsule().fill(color.opacity(0.16))) }
}

struct Chart: View {
    var lines: [([(Double, Double)], Color)]          // x 0…1, y у справжніх одиницях
    var lo: Double, hi: Double, unit: String
    var step: Double? = nil                           // крок сітки; без нього — три лінії
    var x: [String] = []                              // підписи під графіком, зліва направо
    var dot = false                                   // крапка на останньому значенні
    var body: some View {
        GeometryReader { g in
            let w = g.size.width - 36, h = g.size.height - (x.isEmpty ? 8 : 28)
            let n = step.map { max(1, Int(((hi - lo) / $0).rounded())) } ?? 2
            ZStack(alignment: .topLeading) {
                ForEach(0..<(n + 1), id: \.self) { i in
                    let v = hi - (hi - lo) * Double(i) / Double(n), y = 4 + h * CGFloat(i) / CGFloat(n)
                    Rectangle().fill(C.line).frame(width: w, height: 1).offset(x: 36, y: y)
                    Text("\(Int(v.rounded()))\(unit)").t(11, .regular, C.ink2).offset(y: y - 7)
                }
                ForEach(0..<lines.count, id: \.self) { n in
                    if lines[n].0.count > 1 { area(lines[n].0, w, h).fill(lines[n].1.opacity(0.16)) }
                    path(lines[n].0, w, h).stroke(lines[n].1, style: StrokeStyle(lineWidth: 2, lineCap: .round, lineJoin: .round))
                    if dot, let q = lines[n].0.last { Circle().fill(lines[n].1).frame(width: 9, height: 9).position(pt(q, w, h)) }
                }
                if !x.isEmpty {
                    HStack(spacing: 0) { ForEach(0..<x.count, id: \.self) { i in Text(x[i]).t(11, .regular, C.ink2); if i < x.count - 1 { Spacer(minLength: 4) } } }
                        .frame(width: w).offset(x: 36, y: h + 11)
                }
            }
        }
    }
    func pt(_ q: (Double, Double), _ w: CGFloat, _ h: CGFloat) -> CGPoint { CGPoint(x: 36 + w * CGFloat(q.0), y: 4 + h * CGFloat((hi - min(hi, max(lo, q.1))) / max(0.001, hi - lo))) }
    func path(_ v: [(Double, Double)], _ w: CGFloat, _ h: CGFloat) -> Path {
        Path { p in for (i, q) in v.enumerated() { if i == 0 { p.move(to: pt(q, w, h)) } else { p.addLine(to: pt(q, w, h)) } } }
    }
    func area(_ v: [(Double, Double)], _ w: CGFloat, _ h: CGFloat) -> Path {
        var p = path(v, w, h)
        p.addLine(to: CGPoint(x: 36 + w * CGFloat(v[v.count - 1].0), y: 4 + h)); p.addLine(to: CGPoint(x: 36 + w * CGFloat(v[0].0), y: 4 + h)); p.closeSubpath()
        return p
    }
}
struct Dot: View { var c: Color, s: String; init(_ c: Color, _ s: String) { self.c = c; self.s = s }
    var body: some View { HStack(spacing: 5) { Circle().fill(c).frame(width: 8, height: 8); Text(s).t(12, .regular, C.ink2) } } }

/// Дві колонки на широкому вікні, одна — на звичайному.
struct Cols<A: View, B: View>: View {
    @EnvironmentObject var nav: Nav
    var a: A, b: B
    init(@ViewBuilder _ c: () -> TupleView<(A, B)>) { let v = c().value; a = v.0; b = v.1 }
    var body: some View {
        if nav.wide { HStack(alignment: .top, spacing: 16) { a.frame(maxWidth: .infinity); b.frame(maxWidth: .infinity) }.environment(\.fillCard, true).fixedSize(horizontal: false, vertical: true) } else { VStack(spacing: 16) { a; b } }
    }
}

func confirm(_ title: String, _ text: String, _ yes: String) -> Bool {
    let a = NSAlert(); a.messageText = title; a.informativeText = text
    a.addButton(withTitle: yes); a.addButton(withTitle: "Скасувати")
    return a.runModal() == .alertFirstButtonReturn
}

/// Піктограма «Скло»: прозора пластинка з двома відблисками.
struct GlassIcon: View {
    var body: some View {
        ZStack {
            RoundedRectangle(cornerRadius: 4, style: .continuous).fill(LinearGradient(gradient: Gradient(colors: [Color.primary.opacity(0.35), Color.primary.opacity(0.05)]), startPoint: .topLeading, endPoint: .bottomTrailing))
            Path { p in p.move(to: CGPoint(x: 4, y: 8.5)); p.addLine(to: CGPoint(x: 8.5, y: 4)); p.move(to: CGPoint(x: 6.5, y: 11)); p.addLine(to: CGPoint(x: 11, y: 6.5)) }
                .stroke(style: StrokeStyle(lineWidth: 1.4, lineCap: .round))
            RoundedRectangle(cornerRadius: 4, style: .continuous).strokeBorder(lineWidth: 1.4)
        }.frame(width: 15, height: 15)
    }
}
struct ThemePick: View {
    @ObservedObject var th = Theme.shared
    var body: some View {
        HStack(spacing: 2) {
            ForEach(Look.allCases, id: \.self) { l in
                let on = th.look == l
                Button(action: { th.set(l) }) {
                    Group {
                        if l == .glass { GlassIcon() } else { Image(systemName: l == .light ? "sun.max.fill" : "moon.fill").font(.system(size: 13, weight: .medium)) }
                    }.foregroundColor(on ? .white : C.ink2).frame(width: 36, height: 28).background(Capsule().fill(on ? C.hex(0x0071E3) : Color.clear)).contentShape(Capsule())
                }.buttonStyle(PlainButtonStyle()).help(l == .light ? "Світла тема" : l == .dark ? "Темна тема" : "Тема «Скло»").accessibilityLabel(Text(l == .light ? "Світла тема" : l == .dark ? "Темна тема" : "Тема «Скло»"))
            }
        }.padding(3).background(Capsule().fill(C.field))
    }
}

/// Значки програм: система віддає їх повільно, тому кожен беремо один раз.
enum Icons {
    private static var cache: [String: NSImage] = [:]
    static func of(_ path: String) -> NSImage {
        if let i = cache[path] { return i }
        let i = NSWorkspace.shared.icon(forFile: path)
        cache[path] = i
        return i
    }
}

/// Вибір часу: година й хвилини кнопками.
struct TimeGrid: View {
    var value: Int, act: (Int) -> Void
    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            Text("Година").t(12, .semibold, C.ink2)
            grid(Array(0..<24), value / 60) { act($0 * 60 + value % 60) }
            Text("Хвилини").t(12, .semibold, C.ink2).padding(.top, 4)
            grid(Array(stride(from: 0, to: 60, by: 5)), value % 60) { act(value / 60 * 60 + $0) }
        }.padding(14).frame(width: 268)
    }
    func grid(_ v: [Int], _ sel: Int, _ f: @escaping (Int) -> Void) -> some View {
        VStack(spacing: 4) { ForEach(0..<(v.count / 6), id: \.self) { r in HStack(spacing: 4) { ForEach(0..<6) { c in
            let n = v[r * 6 + c], on = n == sel
            Button(action: { f(n) }) { Text(String(format: "%02d", n)).font(.system(size: 13, weight: on ? .bold : .medium).monospacedDigit()).foregroundColor(on ? .white : C.ink).frame(width: 36, height: 28)
                .background(RoundedRectangle(cornerRadius: 8, style: .continuous).fill(on ? C.hex(0x0071E3) : C.field)).contentShape(Rectangle()) }.buttonStyle(PlainButtonStyle())
        } } } }
    }
}

/// М'які кольорові плями для теми «Скло»: крізь них і розмиті шпалери вікно не здається пласким.
struct Ambient: View {
    var body: some View {
        GeometryReader { g in
            ZStack {
                spot(0x2E7BFF, 0.42, 0.95, 0.0, g.size); spot(0xA24BFF, 0.34, 0.45, 1.05, g.size); spot(0x18C6C6, 0.24, 0.08, 0.35, g.size); spot(0xFF5CA8, 0.18, 1.0, 0.85, g.size)
            }
        }.allowsHitTesting(false)
    }
    func spot(_ c: UInt32, _ a: Double, _ x: CGFloat, _ y: CGFloat, _ s: CGSize) -> some View {
        RadialGradient(gradient: Gradient(colors: [C.hex(c, a), C.hex(c, 0)]), center: UnitPoint(x: x, y: y), startRadius: 0, endRadius: max(s.width, s.height) * 0.55)
    }
}
