import Foundation

// Carrera (`/api/v1/me/career…`, backend/app/modules/personal.py). Todo lo que no es imprescindible es opcional:
// la app no debe romperse porque el servidor añada o quite un campo.

public struct CarreraCandidatura: Codable, Equatable, Identifiable, Sendable {
    public let id: Int
    public let empresa: String
    public let puesto: String
    public let estado: String
    public let enlace: String?
    public let proximoPaso: String?
    public let followUp: String?

    enum CodingKeys: String, CodingKey {
        case id, empresa, puesto, estado, enlace
        case proximoPaso = "proximo_paso"
        case followUp = "follow_up"
    }
}

public struct CarreraOferta: Codable, Equatable, Identifiable, Sendable {
    public let id: String
    public let titulo: String
    public let empresa: String?
    public let lugar: String?
    public let enlace: String?
    public let puntos: JSONValue?
    public let visto: String?
    public let modalidad: String?
    public let externa: Bool?
    public let fuente: String?

    enum CodingKeys: String, CodingKey {
        case id, titulo, empresa, lugar, enlace, puntos, visto, modalidad, externa, fuente
    }

    public init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: CodingKeys.self)
        if let s = try? c.decode(String.self, forKey: .id) {
            id = s
        } else if let n = try? c.decode(Int.self, forKey: .id) {
            id = String(n)
        } else {
            id = (try? c.decode(String.self, forKey: .enlace)) ?? UUID().uuidString
        }
        titulo = (try? c.decode(String.self, forKey: .titulo)) ?? ""
        empresa = try? c.decode(String.self, forKey: .empresa)
        lugar = try? c.decode(String.self, forKey: .lugar)
        enlace = try? c.decode(String.self, forKey: .enlace)
        puntos = try? c.decode(JSONValue.self, forKey: .puntos)
        visto = try? c.decode(String.self, forKey: .visto)
        modalidad = try? c.decode(String.self, forKey: .modalidad)
        externa = try? c.decode(Bool.self, forKey: .externa)
        fuente = try? c.decode(String.self, forKey: .fuente)
    }

    /// «5 pts» (los puntos llegan como número o como texto).
    public var puntosTexto: String? {
        guard let p = puntos else { return nil }
        if let n = p.intValue { return "\(n) pts" }
        if let s = p.stringValue, !s.isEmpty { return "\(s) pts" }
        return nil
    }

    /// Cómo se solicita (igual que en el panel): tablero con formulario, solo LinkedIn o web de la empresa.
    public var comoSolicitar: String? {
        let f = fuente ?? "linkedin"
        if f != "linkedin" { return "formulario en \(f)" }
        if externa == false { return "solo en LinkedIn" }
        return externa == true ? "web de la empresa" : nil
    }
}

public struct CarreraResumen: Codable, Equatable, Sendable {
    public let candidaturas: [CarreraCandidatura]
    public let ofertas: [CarreraOferta]?
    public let estados: [String]?
}

private struct CarreraNuevaBody: Encodable {
    let empresa: String
    let puesto: String
    let enlace: String
    let proximo_paso: String
}

private struct CarreraCambioBody: Encodable {
    let estado: String?
    let proximo_paso: String?
    let follow_up: String?
}

public extension APIClient {
    func carrera() async throws -> CarreraResumen { try await send(.get, "/api/v1/me/career") }

    /// Sigue una candidatura nueva (solo administrador).
    func carreraSeguir(empresa: String, puesto: String, enlace: String = "", proximoPaso: String = "") async throws {
        _ = try await data(.post, "/api/v1/me/career/applications",
                           body: CarreraNuevaBody(empresa: empresa, puesto: puesto, enlace: enlace, proximo_paso: proximoPaso))
    }

    /// Cambia el estado, el próximo paso o la fecha de seguimiento («AAAA-MM-DD»). Lo que va a nil no se toca.
    func carreraCambiar(id: Int, estado: String? = nil, proximoPaso: String? = nil, seguimiento: String? = nil) async throws {
        _ = try await data(.patch, "/api/v1/me/career/applications/\(id)",
                           body: CarreraCambioBody(estado: estado, proximo_paso: proximoPaso, follow_up: seguimiento))
    }

    /// 409 si tiene una solicitud del agente en marcha.
    func carreraBorrar(id: Int) async throws {
        _ = try await data(.delete, "/api/v1/me/career/applications/\(id)")
    }
}
