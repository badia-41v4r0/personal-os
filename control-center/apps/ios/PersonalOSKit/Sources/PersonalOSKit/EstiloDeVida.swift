import Foundation

// Estilo de vida (`/api/v1/me/lifestyle`): viajes, actividades, compras, garantías, suscripciones e intereses.

public struct EstiloElemento: Codable, Equatable, Identifiable, Sendable {
    public let id: Int
    public let tipo: String
    public let titulo: String
    public let dia: String?
    public let nota: String?
}

public struct EstiloGrupo: Equatable, Identifiable, Sendable {
    public let tipo: String
    public let titulo: String
    public let elementos: [EstiloElemento]
    public var id: String { tipo }
}

public struct EstiloTipo: Equatable, Identifiable, Sendable {
    public let clave: String
    public let titulo: String
    public var id: String { clave }
}

public enum EstiloTipos {
    /// Clave del servidor y título del grupo, en el orden del panel.
    public static let todos: [EstiloTipo] = [
        EstiloTipo(clave: "viaje", titulo: "Viajes"), EstiloTipo(clave: "actividad", titulo: "Actividades"),
        EstiloTipo(clave: "compra", titulo: "Compras"), EstiloTipo(clave: "garantia", titulo: "Garantías"),
        EstiloTipo(clave: "suscripcion", titulo: "Suscripciones"), EstiloTipo(clave: "interes", titulo: "Intereses"),
    ]

    /// Reparte por tipo en el orden del panel; los tipos desconocidos van al final como «Otros». Sin grupos vacíos.
    public static func agrupar(_ lista: [EstiloElemento]) -> [EstiloGrupo] {
        var grupos: [EstiloGrupo] = []
        for t in todos {
            let items = lista.filter { $0.tipo == t.clave }
            if !items.isEmpty { grupos.append(EstiloGrupo(tipo: t.clave, titulo: t.titulo, elementos: items)) }
        }
        let conocidos = Set(todos.map { $0.clave })
        let otros = lista.filter { !conocidos.contains($0.tipo) }
        if !otros.isEmpty { grupos.append(EstiloGrupo(tipo: "otros", titulo: "Otros", elementos: otros)) }
        return grupos
    }
}

private struct EstiloNuevoBody: Encodable {
    let tipo: String
    let titulo: String
    let dia: String?
}

public extension APIClient {
    func estiloLista() async throws -> [EstiloElemento] { try await send(.get, "/api/v1/me/lifestyle") }

    func estiloCrear(tipo: String, titulo: String, dia: String?) async throws {
        _ = try await data(.post, "/api/v1/me/lifestyle", body: EstiloNuevoBody(tipo: tipo, titulo: titulo, dia: dia))
    }

    func estiloBorrar(id: Int) async throws {
        _ = try await data(.delete, "/api/v1/me/lifestyle/\(id)")
    }
}
