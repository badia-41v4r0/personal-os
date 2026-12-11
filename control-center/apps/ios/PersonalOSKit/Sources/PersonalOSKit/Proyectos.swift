import Foundation

// Proyectos: `/api/v1/projects` (backend/app/projects.py). Solo lectura: los encargos se piden desde el chat.

public struct ProyectoCommit: Codable, Equatable, Identifiable, Sendable {
    public let hash: String
    public let author: String?
    public let date: String?
    public let subject: String
    public var id: String { hash }
}

/// Lo que hay de la repo en el servidor (`repos/`). Si no está clonada, solo `clonada` es false.
public struct ProyectoLocal: Codable, Equatable, Sendable {
    public let clonada: Bool
    public let ramaActual: String?
    public let principal: String?
    public let staging: Bool?
    public let stagingPorDelante: Int?
    public let stagingPorDetras: Int?
    public let ultimoCommit: ProyectoCommit?

    enum CodingKeys: String, CodingKey {
        case clonada, principal, staging
        case ramaActual = "rama_actual"
        case stagingPorDelante = "staging_por_delante"
        case stagingPorDetras = "staging_por_detras"
        case ultimoCommit = "ultimo_commit"
    }
}

public struct ProyectoEnlace: Codable, Equatable, Identifiable, Sendable {
    public let titulo: String
    public let url: String
    public let numero: Int
    public let etiquetas: [String]?
    public var id: Int { numero }
}

public struct ProyectoGitHub: Codable, Equatable, Sendable {
    public let prs: [ProyectoEnlace]
    public let issues: [ProyectoEnlace]
    public let prStaging: String?
    public let error: String?

    enum CodingKeys: String, CodingKey {
        case prs, issues, error
        case prStaging = "pr_staging"
    }
}

public struct ProyectoResumen: Codable, Equatable, Identifiable, Sendable {
    public let nombre: String
    public let area: String?
    public let modelo: String?
    public let minutos: Double?
    public let subagentes: Bool?
    public let local: ProyectoLocal
    public let github: ProyectoGitHub
    public let encargos: Int
    public let encargosPendientes: Int
    public var id: String { nombre }

    enum CodingKeys: String, CodingKey {
        case nombre, area, modelo, minutos, subagentes, local, github, encargos
        case encargosPendientes = "encargos_pendientes"
    }
}

/// Un encargo al programador (nota de `Jarvis/Encargos/…` en la vault).
public struct ProyectoEncargo: Codable, Equatable, Identifiable, Sendable {
    public let id: String
    public let estado: String
    public let path: String
    public let meta: [String: JSONValue]?
    public let titulo: String
    public let resultado: String?
    public let mtime: Double?

    public var tipo: String? { meta?["tipo"]?.stringValue }

    public var etiquetaDeEstado: String {
        switch estado {
        case "cola": return "en cola"
        case "en-curso": return "en curso"
        case "hechos": return "hecho"
        default: return estado
        }
    }
}

public struct ProyectoDetalle: Codable, Equatable, Sendable {
    public let nombre: String
    public let owner: String?
    public let config: [String: JSONValue]?
    public let local: ProyectoLocal
    public let commits: [String: [ProyectoCommit]]
    public let github: ProyectoGitHub
    public let encargos: [ProyectoEncargo]

    public var area: String? { config?["area"]?.stringValue }
    public var modelo: String? { config?["modelo"]?.stringValue }
    public var minutos: String? { config?["minutos"]?.stringValue }
    public var conSubagentes: Bool { config?["subagentes"]?.boolValue ?? false }

    /// Las ramas con commits: la principal primero, después staging y el resto.
    public var ramas: [String] {
        let claves = Array(commits.keys)
        return claves.sorted { a, b in
            if a == local.principal { return true }
            if b == local.principal { return false }
            return a < b
        }
    }
}

public extension APIClient {
    /// Las repos del programador. `refrescar` salta la caché de 10 minutos de GitHub.
    func proyectosLista(refrescar: Bool = false) async throws -> [ProyectoResumen] {
        try await send(.get, "/api/v1/projects", query: refrescar ? [URLQueryItem(name: "refresh", value: "true")] : [])
    }

    func proyectoDetalle(_ nombre: String) async throws -> ProyectoDetalle {
        let ruta = nombre.addingPercentEncoding(withAllowedCharacters: .urlPathAllowed) ?? nombre
        return try await send(.get, "/api/v1/projects/\(ruta)")
    }
}
