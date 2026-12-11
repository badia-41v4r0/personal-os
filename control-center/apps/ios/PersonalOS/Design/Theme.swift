import SwiftUI
#if os(iOS)
import UIKit
#else
import AppKit
#endif

// Paleta «Calma» del diseño aprobado (privado/diseno/6-fusion.html): claro y oscuro con colores dinámicos.

extension Color {
    /// Un color que cambia solo con el modo claro/oscuro del sistema. `0xRRGGBB`.
    init(light: UInt32, dark: UInt32, darkAlpha: Double = 1) {
        #if os(iOS)
        self.init(uiColor: UIColor { trait in
            if trait.userInterfaceStyle == .dark {
                return UIColor(rgb: dark, alpha: darkAlpha)
            }
            return UIColor(rgb: light, alpha: 1)
        })
        #else
        self.init(nsColor: NSColor(name: nil, dynamicProvider: { apariencia in
            if apariencia.bestMatch(from: [.aqua, .darkAqua]) == .darkAqua {
                return NSColor(rgb: dark, alpha: darkAlpha)
            }
            return NSColor(rgb: light, alpha: 1)
        }))
        #endif
    }
}

#if os(iOS)
extension UIColor {
    convenience init(rgb: UInt32, alpha: Double = 1) {
        self.init(red: CGFloat((rgb >> 16) & 0xFF) / 255, green: CGFloat((rgb >> 8) & 0xFF) / 255,
                  blue: CGFloat(rgb & 0xFF) / 255, alpha: CGFloat(alpha))
    }
}
#else
extension NSColor {
    convenience init(rgb: UInt32, alpha: Double = 1) {
        self.init(srgbRed: CGFloat((rgb >> 16) & 0xFF) / 255, green: CGFloat((rgb >> 8) & 0xFF) / 255,
                  blue: CGFloat(rgb & 0xFF) / 255, alpha: CGFloat(alpha))
    }
}
#endif

enum Calma {
    static let bg = Color(light: 0xF7F4EF, dark: 0x161513)
    static let surface = Color(light: 0xFFFDFA, dark: 0x201E1B)
    static let fill = Color(light: 0xEFEAE2, dark: 0x2A2723)
    static let line = Color(light: 0xE6E0D6, dark: 0x2F2B27)
    static let line2 = Color(light: 0xD8D0C4, dark: 0x3E3A34)
    static let t3 = Color(light: 0xA0978A, dark: 0x7A7368)
    static let t2 = Color(light: 0x6F675D, dark: 0xA89F93)
    static let ink = Color(light: 0x2B2723, dark: 0xEEE8DF)

    static let acc = Color(light: 0x557A66, dark: 0x8FBA9F)
    static let accInk = Color(light: 0x3F6151, dark: 0xA9CDB6)
    static let accSoft = Color(light: 0xE4ECE5, dark: 0x8FBA9F, darkAlpha: 0.14)
    static let warn = Color(light: 0xA8742A, dark: 0xD9A65A)
    static let warnSoft = Color(light: 0xF4EAD8, dark: 0xD9A65A, darkAlpha: 0.14)
    static let info = Color(light: 0x4D7192, dark: 0x8DB0D1)
    static let infoSoft = Color(light: 0xE2EAF1, dark: 0x8DB0D1, darkAlpha: 0.14)
    static let plum = Color(light: 0x866589, dark: 0xC2A3C5)
    static let plumSoft = Color(light: 0xEFE6EF, dark: 0xC2A3C5, darkAlpha: 0.14)
    static let bad = Color(light: 0xB0503C, dark: 0xE08A76)
    static let badSoft = Color(light: 0xF5E2DC, dark: 0xE08A76, darkAlpha: 0.14)

    // La portada «Periódico»: papel y rojo de cabecera.
    static let paper = Color(light: 0xF4EEE1, dark: 0x1B1916)
    static let red = Color(light: 0xAE2418, dark: 0xE0705F)

    static let rSm: CGFloat = 14
    static let rMd: CGFloat = 20
    static let rLg: CGFloat = 28
}

extension Font {
    /// Titulares de la portada: serif, y crece con el tamaño de letra del usuario.
    static func titular(_ style: Font.TextStyle = .largeTitle) -> Font {
        .system(style, design: .serif).weight(.semibold)
    }
    static func cifra(_ style: Font.TextStyle = .title) -> Font {
        .system(style, design: .serif).weight(.medium).monospacedDigit()
    }
    static let sobretitulo = Font.caption.weight(.bold)
}

// MARK: - Componentes

struct TarjetaCalma: ViewModifier {
    var relleno: Color = Calma.surface
    func body(content: Content) -> some View {
        content
            .padding(16)
            .background(relleno, in: RoundedRectangle(cornerRadius: Calma.rMd, style: .continuous))
            .overlay(RoundedRectangle(cornerRadius: Calma.rMd, style: .continuous).stroke(Calma.line, lineWidth: 1))
    }
}

extension View {
    func tarjeta(_ relleno: Color = Calma.surface) -> some View { modifier(TarjetaCalma(relleno: relleno)) }
}

enum Tono {
    case acc, warn, info, plum, bad, neutro

    var fondo: Color {
        switch self {
        case .acc: return Calma.accSoft
        case .warn: return Calma.warnSoft
        case .info: return Calma.infoSoft
        case .plum: return Calma.plumSoft
        case .bad: return Calma.badSoft
        case .neutro: return Calma.fill
        }
    }
    var texto: Color {
        switch self {
        case .acc: return Calma.accInk
        case .warn: return Calma.warn
        case .info: return Calma.info
        case .plum: return Calma.plum
        case .bad: return Calma.bad
        case .neutro: return Calma.t2
        }
    }
}

struct Pastilla: View {
    let texto: String
    var tono: Tono = .neutro
    var body: some View {
        Text(texto)
            .font(.caption2.weight(.bold))
            .textCase(.uppercase)
            .padding(.horizontal, 8)
            .padding(.vertical, 3)
            .foregroundStyle(tono.texto)
            .background(tono.fondo, in: Capsule())
    }
}

struct EstiloBotonPrincipal: ButtonStyle {
    var tono: Color = Calma.acc
    @Environment(\.isEnabled) private var habilitado
    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .font(.body.weight(.semibold))
            .foregroundStyle(Color.white)
            .frame(maxWidth: .infinity, minHeight: 48)
            .background(tono.opacity(habilitado ? (configuration.isPressed ? 0.8 : 1) : 0.4),
                        in: RoundedRectangle(cornerRadius: Calma.rSm, style: .continuous))
    }
}

struct EstiloBotonSuave: ButtonStyle {
    var tono: Tono = .acc
    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .font(.subheadline.weight(.semibold))
            .foregroundStyle(tono.texto)
            .padding(.horizontal, 14)
            .frame(minHeight: 44)
            .background(tono.fondo.opacity(configuration.isPressed ? 0.7 : 1),
                        in: RoundedRectangle(cornerRadius: Calma.rSm, style: .continuous))
    }
}

struct TituloSeccion: View {
    let texto: String
    var accion: (titulo: String, ejecutar: () -> Void)?
    var body: some View {
        HStack {
            Text(texto)
                .font(.footnote.weight(.bold))
                .textCase(.uppercase)
                .tracking(1)
                .foregroundStyle(Calma.ink)
                .accessibilityAddTraits(.isHeader)
            Spacer()
            if let accion {
                Button(accion.titulo, action: accion.ejecutar)
                    .font(.footnote.weight(.semibold))
                    .foregroundStyle(Calma.red)
                    .frame(minHeight: 44)
            }
        }
    }
}

struct EstadoVacio: View {
    let icono: String
    let titulo: String
    var detalle: String = ""
    var body: some View {
        VStack(spacing: 10) {
            Image(systemName: icono).font(.largeTitle).foregroundStyle(Calma.t3)
            Text(titulo).font(.headline).foregroundStyle(Calma.ink)
            if !detalle.isEmpty {
                Text(detalle).font(.subheadline).foregroundStyle(Calma.t2).multilineTextAlignment(.center)
            }
        }
        .frame(maxWidth: .infinity)
        .padding(32)
        .accessibilityElement(children: .combine)
    }
}

struct BannerError: View {
    let mensaje: String
    var reintentar: (() -> Void)?
    var body: some View {
        HStack(alignment: .top, spacing: 10) {
            Image(systemName: "exclamationmark.triangle.fill").foregroundStyle(Calma.bad)
            Text(mensaje).font(.subheadline).foregroundStyle(Calma.ink).frame(maxWidth: .infinity, alignment: .leading)
            if let reintentar {
                Button("Reintentar", action: reintentar).font(.subheadline.weight(.semibold)).foregroundStyle(Calma.bad)
            }
        }
        .padding(14)
        .background(Calma.badSoft, in: RoundedRectangle(cornerRadius: Calma.rSm, style: .continuous))
        .accessibilityElement(children: .combine)
    }
}

/// Fondo de pantalla del tema.
struct FondoCalma: ViewModifier {
    var color: Color = Calma.bg
    func body(content: Content) -> some View {
        content.background(color.ignoresSafeArea())
    }
}

extension View {
    func fondoCalma(_ color: Color = Calma.bg) -> some View { modifier(FondoCalma(color: color)) }
}

/// Markdown en línea (negritas, cursiva, código, enlaces) conservando saltos de línea.
func markdown(_ texto: String) -> AttributedString {
    let opciones = AttributedString.MarkdownParsingOptions(interpretedSyntax: .inlineOnlyPreservingWhitespace)
    return (try? AttributedString(markdown: texto, options: opciones)) ?? AttributedString(texto)
}
