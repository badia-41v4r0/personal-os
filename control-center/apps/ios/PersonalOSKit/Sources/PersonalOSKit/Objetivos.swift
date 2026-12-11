import Foundation

// Objetivos y hábitos (`/api/v1/me/goals`, `/me/milestones`, `/me/habits`). Escribir pide cuenta de administrador.

public struct ObjetivosHito: Codable, Equatable, Identifiable, Sendable {
    public let id: Int
    public let titulo: String
    public let hecho: Bool
}

public struct ObjetivosMeta: Codable, Equatable, Identifiable, Sendable {
    public let id: Int
    public let titulo: String
    public let area: String
    public let horizonte: String
    /// `active`, `done` o `abandoned`.
    public let estado: String
    public let fecha: String?
    public let porque: String?
    /// 0–100; nil si aún no tiene hitos.
    public let progreso: Int?
    public let hitos: [ObjetivosHito]

    public var activo: Bool { estado == "active" }
}

public struct ObjetivosHabito: Codable, Equatable, Identifiable, Sendable {
    public let id: Int
    public let nombre: String
    public let hoy: Bool
    public let racha: Int
    /// Los últimos 7 días, el último es hoy.
    public let semana: [Bool]
}

public enum ObjetivosTexto {
    public static func estado(_ e: String) -> String {
        switch e {
        case "done": return "Conseguido"
        case "abandoned": return "Abandonado"
        default: return "En marcha"
        }
    }

    public static func horizonte(_ h: String) -> String {
        switch h {
        case "corto": return "corto plazo"
        case "largo": return "largo plazo"
        default: return "medio plazo"
        }
    }
}

private struct ObjetivosNuevoBody: Encodable {
    let titulo: String
    let area: String
    let horizonte: String
    let fecha: String?
}

private struct ObjetivosTituloBody: Encodable { let titulo: String }
private struct ObjetivosEstadoBody: Encodable { let estado: String }
private struct ObjetivosNombreBody: Encodable { let nombre: String }
private struct ObjetivosDiaBody: Encodable { let dia: String? }

public extension APIClient {
    func objetivosLista() async throws -> [ObjetivosMeta] { try await send(.get, "/api/v1/me/goals") }

    func objetivosHabitos() async throws -> [ObjetivosHabito] { try await send(.get, "/api/v1/me/habits") }

    func objetivosCrear(titulo: String, area: String, horizonte: String, fecha: String?) async throws {
        _ = try await data(.post, "/api/v1/me/goals", body: ObjetivosNuevoBody(titulo: titulo, area: area, horizonte: horizonte, fecha: fecha))
    }

    func objetivosNuevoHito(objetivo: Int, titulo: String) async throws {
        _ = try await data(.post, "/api/v1/me/goals/\(objetivo)/milestones", body: ObjetivosTituloBody(titulo: titulo))
    }

    func objetivosAlternarHito(id: Int) async throws {
        _ = try await data(.post, "/api/v1/me/milestones/\(id)/toggle")
    }

    /// `estado`: `active`, `done` o `abandoned`.
    func objetivosCambiarEstado(id: Int, estado: String) async throws {
        _ = try await data(.post, "/api/v1/me/goals/\(id)/status", body: ObjetivosEstadoBody(estado: estado))
    }

    func objetivosCrearHabito(nombre: String) async throws {
        _ = try await data(.post, "/api/v1/me/habits", body: ObjetivosNombreBody(nombre: nombre))
    }

    func objetivosAlternarHabito(id: Int, dia: String? = nil) async throws {
        _ = try await data(.post, "/api/v1/me/habits/\(id)/toggle", body: ObjetivosDiaBody(dia: dia))
    }
}
