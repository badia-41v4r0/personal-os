import Foundation

/// Fechas del servidor: ISO 8601 en UTC con «Z» (a veces con microsegundos) o solo el día («2026-12-10»).
public enum PODate {
    private static func iso(_ fractional: Bool) -> ISO8601DateFormatter {
        let f = ISO8601DateFormatter()
        f.formatOptions = fractional ? [.withInternetDateTime, .withFractionalSeconds] : [.withInternetDateTime]
        return f
    }

    /// Recorta los decimales de los segundos a 3 cifras (lo que acepta el formateador) o los quita.
    static func normalizar(_ s: String) -> String {
        guard let punto = s.firstIndex(of: ".") else { return s }
        var fin = s.index(after: punto)
        while fin < s.endIndex, s[fin].isNumber { fin = s.index(after: fin) }
        let decimales = s[s.index(after: punto)..<fin]
        let resto = s[fin...]
        return String(s[..<punto]) + "." + String(decimales.prefix(3)).padding(toLength: 3, withPad: "0", startingAt: 0) + resto
    }

    public static func parse(_ s: String?) -> Date? {
        guard var s = s, !s.isEmpty else { return nil }
        if s.count == 10 { return dia(s) }
        // Sin zona: el servidor siempre manda UTC.
        let tieneZona = s.hasSuffix("Z") || s.contains("+") || (s.dropFirst(10).contains("-"))
        if !tieneZona { s += "Z" }
        s = normalizar(s)
        return iso(true).date(from: s) ?? iso(false).date(from: s)
    }

    /// «AAAA-MM-DD» en la zona horaria del dispositivo, a las 12:00 para no caer en otro día por cambios de hora.
    public static func dia(_ s: String) -> Date? {
        let partes = s.split(separator: "-").compactMap { Int($0) }
        guard partes.count == 3 else { return nil }
        var c = DateComponents()
        c.year = partes[0]; c.month = partes[1]; c.day = partes[2]; c.hour = 12
        return Calendar.current.date(from: c)
    }

    public static func claveDia(_ d: Date) -> String {
        let c = Calendar.current.dateComponents([.year, .month, .day], from: d)
        return String(format: "%04d-%02d-%02d", c.year ?? 0, c.month ?? 0, c.day ?? 0)
    }

    /// «hace 5 min», «hace 2 h», «ayer»…
    public static func hace(_ d: Date, ahora: Date = Date()) -> String {
        let s = Int(ahora.timeIntervalSince(d))
        if s < 60 { return "ahora" }
        if s < 3600 { return "hace \(s / 60) min" }
        if s < 86_400 { return "hace \(s / 3600) h" }
        if s < 172_800 { return "ayer" }
        return "hace \(s / 86_400) días"
    }
}
