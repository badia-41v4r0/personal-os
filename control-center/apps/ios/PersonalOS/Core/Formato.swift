import Foundation
import PersonalOSKit

/// Textos de fechas y cifras para las pantallas de Tareas y Entrenamiento (en español, sea cual sea el idioma del equipo).
enum Formato {
    private static func formateador(_ patron: String) -> DateFormatter {
        let f = DateFormatter()
        f.locale = Locale(identifier: "es_ES")
        f.dateFormat = patron
        return f
    }

    private static let corta = formateador("d MMM")
    private static let diaSemana = formateador("EEE d MMM")
    private static let largaConDia = formateador("EEEE d 'de' MMMM")

    /// «11 dic» a partir de «2026-12-11».
    static func fechaCorta(_ clave: String?) -> String {
        guard let c = clave, let d = PODate.dia(c) else { return clave ?? "" }
        return corta.string(from: d).replacingOccurrences(of: ".", with: "")
    }

    /// «vie 11 dic».
    static func fechaConDia(_ clave: String?) -> String {
        guard let c = clave, let d = PODate.dia(c) else { return clave ?? "" }
        return diaSemana.string(from: d).replacingOccurrences(of: ".", with: "")
    }

    /// «Hoy», «Mañana», «Ayer» o «Viernes 11 de diciembre».
    static func diaRelativo(_ clave: String?, ahora: Date = Date()) -> String {
        guard let c = clave, let d = PODate.dia(c) else { return clave ?? "" }
        let cal = Calendar.current
        if cal.isDate(d, inSameDayAs: ahora) { return "Hoy" }
        if let m = cal.date(byAdding: .day, value: 1, to: ahora), cal.isDate(d, inSameDayAs: m) { return "Mañana" }
        if let a = cal.date(byAdding: .day, value: -1, to: ahora), cal.isDate(d, inSameDayAs: a) { return "Ayer" }
        let t = largaConDia.string(from: d)
        return String(t.prefix(1)).uppercased() + String(t.dropFirst())
    }

    /// «82,5» / «80»: sin ceros de más y con la coma del idioma.
    static func numero(_ v: Double, decimales: Int = 1) -> String {
        let f = NumberFormatter()
        f.locale = Locale(identifier: "es_ES")
        f.numberStyle = .decimal
        f.maximumFractionDigits = decimales
        f.minimumFractionDigits = 0
        return f.string(from: NSNumber(value: v)) ?? String(v)
    }

    /// «1.830 kg».
    static func kg(_ v: Double?) -> String {
        guard let v else { return "—" }
        return "\(numero(v, decimales: 1)) kg"
    }

    /// «60 kg × 9» o «PC × 10» (peso corporal).
    static func serie(peso: Double?, reps: Double?) -> String {
        let r = reps.map { numero($0, decimales: 1) } ?? "?"
        if let p = peso, p > 0 { return "\(numero(p, decimales: 2)) kg × \(r)" }
        return "PC × \(r)"
    }

    /// «1:30» o «0:05».
    static func reloj(_ segundos: Int) -> String {
        let s = max(0, segundos)
        return String(format: "%ld:%02ld", s / 60, s % 60)
    }

    /// «62 min» o «1 h 5 min».
    static func duracion(_ minutos: Double?) -> String? {
        guard let m = minutos, m > 0 else { return nil }
        let t = Int(m.rounded())
        return t >= 60 ? "\(t / 60) h \(t % 60) min" : "\(t) min"
    }

    /// Texto → número, aceptando la coma («82,5»).
    static func leerNumero(_ s: String) -> Double? {
        Double(s.trimmingCharacters(in: .whitespaces).replacingOccurrences(of: ",", with: "."))
    }
}
