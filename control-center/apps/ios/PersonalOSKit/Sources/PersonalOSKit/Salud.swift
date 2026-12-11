import Foundation

// Salud (`/api/v1/me/health`): medidas con fecha (peso, sueño…). Lo escribe el administrador.

public struct SaludPunto: Codable, Equatable, Sendable {
    public let dia: String
    public let valor: Double
}

public struct SaludRegistro: Codable, Equatable, Identifiable, Sendable {
    public let id: Int
    public let dia: String
    public let metrica: String
    public let valor: Double
    public let nota: String?
}

/// Una medida con su evolución, lista para pintar.
public struct SaludSerie: Equatable, Identifiable, Sendable {
    public let metrica: String
    /// De la más antigua a la más reciente.
    public let puntos: [SaludPunto]
    public var id: String { metrica }
    public var ultimo: SaludPunto? { puntos.last }
    public var anterior: SaludPunto? { puntos.count >= 2 ? puntos[puntos.count - 2] : nil }
    /// Cambio respecto a la medida anterior (nil si solo hay una).
    public var variacion: Double? {
        guard let u = ultimo, let a = anterior else { return nil }
        return u.valor - a.valor
    }
}

public struct SaludResumen: Codable, Equatable, Sendable {
    public let series: [String: [SaludPunto]]
    public let ultimas: [SaludRegistro]

    /// Las medidas, la más recientemente apuntada primero y después por nombre.
    public var listaSeries: [SaludSerie] {
        let todas = series.map { SaludSerie(metrica: $0.key, puntos: $0.value) }.filter { !$0.puntos.isEmpty }
        return todas.sorted { a, b in
            let da = a.ultimo?.dia ?? "", db = b.ultimo?.dia ?? ""
            if da != db { return da > db }
            return a.metrica.localizedCaseInsensitiveCompare(b.metrica) == .orderedAscending
        }
    }
}

public enum SaludMetricas {
    private static let permitidos = Set("abcdefghijklmnopqrstuvwxyzáéíóúñ_ ")

    /// El servidor solo admite letras minúsculas, espacios y «_» (máx. 32). Devuelve nil si no vale.
    public static func normalizar(_ s: String) -> String? {
        let t = s.trimmingCharacters(in: .whitespacesAndNewlines).lowercased()
        guard !t.isEmpty, t.count <= 32, t.allSatisfy({ permitidos.contains($0) }) else { return nil }
        return t
    }
}

private struct SaludRegistroBody: Encodable {
    let metrica: String
    let valor: Double
    let dia: String?
    let nota: String
}

public extension APIClient {
    func saludResumen() async throws -> SaludResumen { try await send(.get, "/api/v1/me/health") }

    func saludRegistrar(metrica: String, valor: Double, dia: String?, nota: String = "") async throws {
        _ = try await data(.post, "/api/v1/me/health", body: SaludRegistroBody(metrica: metrica, valor: valor, dia: dia, nota: nota))
    }
}
