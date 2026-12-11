import Foundation

// Compras: los JSON son los de `/api/v1/me/compras` (backend/app/modules/compras.py).

public struct ComprasCarpeta: Decodable, Equatable, Identifiable, Sendable {
    public let id: Int
    public let padreId: Int?
    public let nombre: String
    public let icono: String
    public let color: String
    public let nivel: Int
    public let ruta: [String]
    public let subcarpetas: Int
    public let cosas: Int
    public let pendientes: Int
    public let sinPrecio: Int
    public let comprados: Int
    /// Lo pendiente con sus subcarpetas, por moneda.
    public let totalPendiente: [String: Double]

    enum CodingKeys: String, CodingKey {
        case id, nombre, icono, color, nivel, ruta, subcarpetas, cosas, pendientes, comprados
        case padreId = "padre_id"
        case sinPrecio = "sin_precio"
        case totalPendiente = "total_pendiente"
    }
}

public struct ComprasCosa: Decodable, Equatable, Identifiable, Sendable {
    public let id: Int
    public let carpetaId: Int
    public let nombre: String
    public let enlace: String
    public let tienda: String
    public let precio: Double?
    public let moneda: String
    public let cantidad: Int
    public let total: Double?
    public let variante: String
    public let imagen: String
    /// «alta», «normal» o «baja».
    public let prioridad: String
    /// «pendiente», «comprado» o «descartado».
    public let estado: String
    public let compradoEl: String?
    public let pagado: Double?
    public let nota: String
    public let posicion: Int

    enum CodingKeys: String, CodingKey {
        case id, nombre, enlace, tienda, precio, moneda, cantidad, total, variante, imagen, prioridad, estado, pagado, nota
        case carpetaId = "carpeta_id"
        case compradoEl = "comprado_el"
        case posicion
    }
}

/// `GET /me/compras`: todas las carpetas (en orden de árbol) y todas las cosas.
public struct ComprasDatos: Decodable, Equatable, Sendable {
    public let carpetas: [ComprasCarpeta]
    public let cosas: [ComprasCosa]
}

/// Lo que publica la tienda de un enlace (`POST /me/compras/enlace`).
public struct ComprasEnlace: Decodable, Equatable, Sendable {
    public let enlace: String
    public let nombre: String
    public let precio: Double?
    public let moneda: String
    public let tienda: String
    public let imagen: String
}

public enum ComprasOrden: String, CaseIterable, Identifiable, Sendable {
    case prioridad, baratas, caras, recientes
    public var id: String { rawValue }

    public var titulo: String {
        switch self {
        case .prioridad: return "Prioridad"
        case .baratas: return "Más baratas"
        case .caras: return "Más caras"
        case .recientes: return "Recientes"
        }
    }
}

public enum ComprasLista {
    static func pesoPrioridad(_ p: String) -> Int {
        switch p {
        case "alta": return 0
        case "baja": return 2
        default: return 1
        }
    }

    /// Las cosas de un estado, ordenadas como el panel.
    public static func ordenar(_ cosas: [ComprasCosa], estado: String, por orden: ComprasOrden) -> [ComprasCosa] {
        let l = cosas.filter { $0.estado == estado }
        switch orden {
        case .baratas:
            return l.sorted { ($0.total ?? Double.infinity) < ($1.total ?? Double.infinity) }
        case .caras:
            return l.sorted { ($0.total ?? -Double.infinity) > ($1.total ?? -Double.infinity) }
        case .recientes:
            return l.sorted { a, b in
                if estado == "comprado", (a.compradoEl ?? "") != (b.compradoEl ?? "") { return (a.compradoEl ?? "") > (b.compradoEl ?? "") }
                return a.id > b.id
            }
        case .prioridad:
            return l.sorted { a, b in
                let pa = pesoPrioridad(a.prioridad), pb = pesoPrioridad(b.prioridad)
                if pa != pb { return pa < pb }
                if a.posicion != b.posicion { return a.posicion < b.posicion }
                return a.id < b.id
            }
        }
    }

    /// Las carpetas que cuelgan de `id` (él incluido).
    public static func idsDentro(_ carpetas: [ComprasCarpeta], de id: Int) -> Set<Int> {
        var ids: Set<Int> = [id]
        var crecio = true
        while crecio {
            crecio = false
            for c in carpetas {
                if let p = c.padreId, ids.contains(p), !ids.contains(c.id) {
                    ids.insert(c.id)
                    crecio = true
                }
            }
        }
        return ids
    }

    /// Las carpetas en orden de árbol, sin `excluir` ni lo que cuelga de ella (para elegir destino).
    public static func destinos(_ carpetas: [ComprasCarpeta], excluir: Int? = nil) -> [ComprasCarpeta] {
        guard let excluir else { return carpetas }
        let fuera = idsDentro(carpetas, de: excluir)
        return carpetas.filter { !fuera.contains($0.id) }
    }

    /// Total pendiente de todas las carpetas de primer nivel, por moneda.
    public static func totalGlobal(_ carpetas: [ComprasCarpeta]) -> [String: Double] {
        var t: [String: Double] = [:]
        for c in carpetas where c.padreId == nil {
            for (m, v) in c.totalPendiente { t[m, default: 0] += v }
        }
        return t
    }
}

/// Los datos de una cosa al crearla o editarla. El precio, lo pagado y la fecha se mandan siempre (nil = borrarlo).
public struct ComprasCosaForm: Encodable, Equatable, Sendable {
    public var carpetaId: Int
    public var nombre: String
    public var enlace: String
    public var tienda: String
    public var precio: Double?
    public var moneda: String
    public var cantidad: Int
    public var variante: String
    public var prioridad: String
    public var nota: String
    public var imagen: String
    /// nil = no cambia (al crear, siempre «pendiente»).
    public var estado: String?
    public var pagado: Double?
    public var compradoEl: String?

    public init(carpetaId: Int, nombre: String, enlace: String = "", tienda: String = "", precio: Double? = nil, moneda: String = "EUR",
                cantidad: Int = 1, variante: String = "", prioridad: String = "normal", nota: String = "", imagen: String = "",
                estado: String? = nil, pagado: Double? = nil, compradoEl: String? = nil) {
        self.carpetaId = carpetaId
        self.nombre = nombre
        self.enlace = enlace
        self.tienda = tienda
        self.precio = precio
        self.moneda = moneda
        self.cantidad = cantidad
        self.variante = variante
        self.prioridad = prioridad
        self.nota = nota
        self.imagen = imagen
        self.estado = estado
        self.pagado = pagado
        self.compradoEl = compradoEl
    }

    enum CodingKeys: String, CodingKey {
        case nombre, enlace, tienda, precio, moneda, cantidad, variante, prioridad, nota, imagen, estado, pagado
        case carpetaId = "carpeta_id"
        case compradoEl = "comprado_el"
    }

    public func encode(to encoder: Encoder) throws {
        var c = encoder.container(keyedBy: CodingKeys.self)
        try c.encode(carpetaId, forKey: .carpetaId)
        try c.encode(nombre, forKey: .nombre)
        try c.encode(enlace, forKey: .enlace)
        try c.encode(tienda, forKey: .tienda)
        if let precio { try c.encode(precio, forKey: .precio) } else { try c.encodeNil(forKey: .precio) }
        try c.encode(moneda, forKey: .moneda)
        try c.encode(cantidad, forKey: .cantidad)
        try c.encode(variante, forKey: .variante)
        try c.encode(prioridad, forKey: .prioridad)
        try c.encode(nota, forKey: .nota)
        try c.encode(imagen, forKey: .imagen)
        if let estado { try c.encode(estado, forKey: .estado) }
        if estado == "comprado" {
            if let pagado { try c.encode(pagado, forKey: .pagado) } else { try c.encodeNil(forKey: .pagado) }
            if let compradoEl { try c.encode(compradoEl, forKey: .compradoEl) }
        }
    }
}

private struct ComprasEnlaceBody: Encodable {
    let enlace: String
}

private struct ComprasEstadoBody: Encodable {
    let estado: String
}

private struct ComprasCarpetaBody: Encodable {
    let nombre: String
    let padreId: Int?
    let icono: String
    let color: String

    enum CodingKeys: String, CodingKey {
        case nombre, icono, color
        case padreId = "padre_id"
    }

    func encode(to encoder: Encoder) throws {
        var c = encoder.container(keyedBy: CodingKeys.self)
        try c.encode(nombre, forKey: .nombre)
        if let padreId { try c.encode(padreId, forKey: .padreId) } else { try c.encodeNil(forKey: .padreId) }
        try c.encode(icono, forKey: .icono)
        try c.encode(color, forKey: .color)
    }
}

public extension APIClient {
    func comprasDatos() async throws -> ComprasDatos { try await send(.get, "/api/v1/me/compras") }

    /// Lee del enlace el nombre, precio e imagen que publica la tienda (solo administrador).
    func comprasLeerEnlace(_ url: String) async throws -> ComprasEnlace {
        try await send(.post, "/api/v1/me/compras/enlace", body: ComprasEnlaceBody(enlace: url))
    }

    func comprasNuevaCarpeta(nombre: String, padreId: Int?, icono: String, color: String) async throws {
        _ = try await data(.post, "/api/v1/me/compras/carpetas", body: ComprasCarpetaBody(nombre: nombre, padreId: padreId, icono: icono, color: color))
    }

    func comprasEditarCarpeta(id: Int, nombre: String, padreId: Int?, icono: String, color: String) async throws {
        _ = try await data(.patch, "/api/v1/me/compras/carpetas/\(id)", body: ComprasCarpetaBody(nombre: nombre, padreId: padreId, icono: icono, color: color))
    }

    /// Si tiene algo dentro hay que decir `moverA` (otra carpeta) o `borrarTodo`.
    func comprasBorrarCarpeta(id: Int, moverA: Int? = nil, borrarTodo: Bool = false) async throws {
        var q: [URLQueryItem] = []
        if let moverA { q.append(URLQueryItem(name: "mover_a", value: String(moverA))) }
        if borrarTodo { q.append(URLQueryItem(name: "borrar_todo", value: "true")) }
        _ = try await data(.delete, "/api/v1/me/compras/carpetas/\(id)", query: q)
    }

    func comprasNuevaCosa(_ f: ComprasCosaForm) async throws {
        _ = try await data(.post, "/api/v1/me/compras/cosas", body: f)
    }

    func comprasEditarCosa(id: Int, _ f: ComprasCosaForm) async throws {
        _ = try await data(.patch, "/api/v1/me/compras/cosas/\(id)", body: f)
    }

    func comprasCambiarEstado(id: Int, estado: String) async throws {
        _ = try await data(.patch, "/api/v1/me/compras/cosas/\(id)", body: ComprasEstadoBody(estado: estado))
    }

    func comprasBorrarCosa(id: Int) async throws {
        _ = try await data(.delete, "/api/v1/me/compras/cosas/\(id)")
    }

    /// Los bytes de la foto de una cosa (hace falta el token, por eso no sirve una dirección sin más).
    func comprasImagen(_ nombre: String) async throws -> Data {
        try await data(.get, "/api/v1/me/compras/imagen/\(nombre)")
    }
}
