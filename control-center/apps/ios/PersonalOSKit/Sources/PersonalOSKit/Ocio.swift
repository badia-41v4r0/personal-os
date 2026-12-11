import Foundation

// Ocio: los JSON son los de `/api/v1/me/ocio` (backend/app/modules/ocio.py).

public struct OcioItem: Decodable, Equatable, Identifiable, Sendable {
    public let id: Int
    /// «pelicula» o «serie».
    public let tipo: String
    public let tmdbId: Int?
    public let titulo: String
    public let tituloOriginal: String
    public let anio: Int?
    public let sinopsis: String
    public let generos: [String]
    public let duracion: Int?
    public let temporadas: Int?
    public let capitulos: Int?
    public let capitulosPorTemporada: [Int]
    public let emision: String
    public let poster: String
    public let notaTmdb: Double?
    public let plataformas: [String]
    /// «pendiente», «viendo», «vista» o «abandonada».
    public let estado: String
    public let valoracion: Int?
    public let temporada: Int?
    public let capitulo: Int?
    public let empezada: String?
    public let terminada: String?
    public let nota: String

    public var esSerie: Bool { tipo == "serie" }

    /// «T2 · E5» en una serie empezada.
    public var progreso: String? {
        guard esSerie, let t = temporada, t > 0 else { return nil }
        return "T\(t) · E\(capitulo ?? 0)"
    }

    /// El siguiente capítulo: si se acaba la temporada (y se sabe cuántos tiene), pasa a la siguiente.
    public var siguiente: (temporada: Int, capitulo: Int) {
        let t = temporada ?? 1
        let c = (capitulo ?? 0) + 1
        if t >= 1, t - 1 < capitulosPorTemporada.count {
            let total = capitulosPorTemporada[t - 1]
            if total > 0, c > total, t < capitulosPorTemporada.count { return (t + 1, 1) }
        }
        return (t, c)
    }

    enum CodingKeys: String, CodingKey {
        case id, tipo, titulo, anio, sinopsis, generos, duracion, temporadas, capitulos, emision, poster, plataformas
        case estado, valoracion, temporada, capitulo, empezada, terminada, nota
        case tmdbId = "tmdb_id"
        case tituloOriginal = "titulo_original"
        case capitulosPorTemporada = "capitulos_por_temporada"
        case notaTmdb = "nota_tmdb"
    }
}

/// `GET /me/ocio`: la lista y si hay clave de TMDB para buscar.
public struct OcioLista: Decodable, Equatable, Sendable {
    public let tmdb: Bool
    public let items: [OcioItem]
}

public struct OcioResultado: Decodable, Equatable, Identifiable, Sendable {
    public let tmdbId: Int
    public let tipo: String
    public let titulo: String
    public let tituloOriginal: String
    public let anio: Int?
    public let poster: String
    public let sinopsis: String
    public var id: String { "\(tipo)-\(tmdbId)" }

    enum CodingKeys: String, CodingKey {
        case tipo, titulo, anio, poster, sinopsis
        case tmdbId = "tmdb_id"
        case tituloOriginal = "titulo_original"
    }
}

public enum OcioEstado: String, CaseIterable, Identifiable, Sendable {
    case viendo, pendiente, vista, abandonada
    public var id: String { rawValue }

    public var titulo: String {
        switch self {
        case .viendo: return "Viendo"
        case .pendiente: return "Quiero verla"
        case .vista: return "Vista"
        case .abandonada: return "Abandonada"
        }
    }

    /// Para ordenar: lo que se está viendo primero.
    public var peso: Int {
        switch self {
        case .viendo: return 0
        case .pendiente: return 1
        case .vista: return 2
        case .abandonada: return 3
        }
    }
}

public enum OcioFiltros {
    /// Filtra por estado y tipo («pelicula»/«serie»; nil = todos) y ordena: viendo, quiero verla, vistas, abandonadas.
    public static func visibles(_ items: [OcioItem], estado: OcioEstado?, tipo: String?) -> [OcioItem] {
        let l = items.filter { i in
            (estado == nil || i.estado == estado?.rawValue) && (tipo == nil || i.tipo == tipo)
        }
        func peso(_ i: OcioItem) -> Int { OcioEstado(rawValue: i.estado)?.peso ?? 9 }
        // Orden estable: por peso y, a igualdad, el más reciente (id mayor) primero.
        return l.sorted { a, b in
            let pa = peso(a), pb = peso(b)
            return pa == pb ? a.id > b.id : pa < pb
        }
    }
}

private struct OcioAnadirBody: Encodable {
    let tipo: String
    let tmdbId: Int?
    let titulo: String
    let estado: String

    enum CodingKeys: String, CodingKey {
        case tipo, titulo, estado
        case tmdbId = "tmdb_id"
    }
}

/// Cambios de una ficha. Nota y valoración se mandan siempre (valoración nil = quitarla).
public struct OcioCambios: Encodable, Equatable, Sendable {
    public var estado: String?
    public var valoracion: Int?
    public var nota: String?
    public var temporada: Int?
    public var capitulo: Int?

    public init(estado: String? = nil, valoracion: Int? = nil, nota: String? = nil, temporada: Int? = nil, capitulo: Int? = nil) {
        self.estado = estado
        self.valoracion = valoracion
        self.nota = nota
        self.temporada = temporada
        self.capitulo = capitulo
    }

    enum CodingKeys: String, CodingKey { case estado, valoracion, nota, temporada, capitulo }

    public func encode(to encoder: Encoder) throws {
        var c = encoder.container(keyedBy: CodingKeys.self)
        if let estado { try c.encode(estado, forKey: .estado) }
        if let nota { try c.encode(nota, forKey: .nota) }
        if let temporada { try c.encode(temporada, forKey: .temporada) }
        if let capitulo { try c.encode(capitulo, forKey: .capitulo) }
        if let valoracion { try c.encode(valoracion, forKey: .valoracion) } else if nota != nil { try c.encodeNil(forKey: .valoracion) }
    }
}

public extension APIClient {
    func ocioLista() async throws -> OcioLista { try await send(.get, "/api/v1/me/ocio") }

    /// Busca en TMDB (hace falta que el servidor tenga la clave). `tipo` nil = pelis y series.
    func ocioBuscar(_ texto: String, tipo: String?) async throws -> [OcioResultado] {
        var q = [URLQueryItem(name: "q", value: texto)]
        if let tipo { q.append(URLQueryItem(name: "tipo", value: tipo)) }
        return try await send(.get, "/api/v1/me/ocio/buscar", query: q)
    }

    /// Añade una peli o serie: con `tmdbId` (de la búsqueda) o, sin TMDB, solo con el título (solo administrador).
    func ocioAnadir(tipo: String, tmdbId: Int?, titulo: String, estado: String) async throws {
        _ = try await data(.post, "/api/v1/me/ocio", body: OcioAnadirBody(tipo: tipo, tmdbId: tmdbId, titulo: titulo, estado: estado))
    }

    func ocioCambiar(id: Int, _ cambios: OcioCambios) async throws {
        _ = try await data(.patch, "/api/v1/me/ocio/\(id)", body: cambios)
    }

    /// Vuelve a pedir a TMDB la información de la ficha.
    func ocioActualizar(id: Int) async throws {
        _ = try await data(.post, "/api/v1/me/ocio/\(id)/actualizar")
    }

    func ocioQuitar(id: Int) async throws {
        _ = try await data(.delete, "/api/v1/me/ocio/\(id)")
    }

    /// La carátula (`size`: «w92» o «w342»). Hace falta el token, por eso se pide así.
    func ocioImagen(tamano: String, nombre: String) async throws -> Data {
        try await data(.get, "/api/v1/me/ocio/imagen/\(tamano)/\(nombre)")
    }
}
