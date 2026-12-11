import Foundation

// Conocimiento: la vault (`/api/v1/memory/…`, backend/app/vault.py) y «Qué sé de ti» (`/api/v1/core/facts`, core/memory.py).

/// Un archivo o carpeta de la vault.
public struct ConocimientoEntrada: Codable, Equatable, Identifiable, Sendable {
    public let name: String
    public let path: String
    public let dir: Bool
    public let size: Double?
    public let mtime: Double?
    public var id: String { path }

    /// El nombre sin «.md», como lo enseña el panel.
    public var titulo: String { dir ? name : (name.hasSuffix(".md") ? String(name.dropLast(3)) : name) }
}

public struct ConocimientoArbol: Codable, Equatable, Sendable {
    public let path: String?
    public let items: [ConocimientoEntrada]
}

/// Una nota abierta. `sha` sirve para guardar sin pisar cambios de otro sitio.
public struct ConocimientoArchivo: Codable, Equatable, Sendable {
    public let path: String
    public let content: String
    public let sha: String
    public let mtime: Double?
    public let editable: Bool
    public let note: String?

    public init(path: String, content: String, sha: String, mtime: Double?, editable: Bool, note: String?) {
        self.path = path
        self.content = content
        self.sha = sha
        self.mtime = mtime
        self.editable = editable
        self.note = note
    }
}

/// Un resultado de búsqueda.
public struct ConocimientoHallazgo: Codable, Equatable, Identifiable, Sendable {
    public let path: String
    public let name: String
    public let snippet: String?
    public var id: String { path }
}

/// Una nota reciente o una que enlaza a otra.
public struct ConocimientoRef: Codable, Equatable, Identifiable, Sendable {
    public let path: String
    public let name: String
    public let mtime: Double?
    public var id: String { path }
}

public struct ConocimientoGuardado: Codable, Equatable, Sendable {
    public let path: String
    public let sha: String
    public let mtime: Double?
}

struct ConocimientoRutaResuelta: Codable, Equatable, Sendable {
    let path: String
}

private struct ConocimientoGuardarBody: Encodable {
    let path: String
    let content: String
    let base_sha: String
}

/// Un hecho que el asistente da por cierto (o propone, si `verification` es «inferred»).
public struct HechoSobreTi: Codable, Equatable, Identifiable, Sendable {
    public let id: Int
    public let subject: String
    public let predicate: String
    public let value: JSONValue?
    public let verification: String
    public let confidence: Double?

    /// El valor como texto: `value.v` si existe y, si no, el JSON entero.
    public var valorTexto: String {
        guard let v = value else { return "" }
        if let s = v["v"]?.stringValue { return s }
        if case .object = v, let d = try? JSONEncoder().encode(v), let s = String(data: d, encoding: .utf8) { return s }
        return v.stringValue ?? ""
    }

    public var etiquetaDeOrigen: String {
        switch verification {
        case "inferred": return "Propuesto por un agente"
        case "reported": return "Reportado"
        case "imported": return "Importado"
        case "confirmed": return "Confirmado"
        default: return verification
        }
    }
}

/// Separa el bloque `---` del principio de una nota (si lo hay) del texto.
public enum ConocimientoTexto {
    public static func separarCabecera(_ contenido: String) -> (meta: [(String, String)], cuerpo: String) {
        let lineas = contenido.components(separatedBy: "\n")
        guard lineas.first?.trimmingCharacters(in: .whitespaces) == "---" else { return ([], contenido) }
        guard let fin = lineas.dropFirst().firstIndex(where: { $0.trimmingCharacters(in: .whitespaces) == "---" }) else {
            return ([], contenido)
        }
        var meta: [(String, String)] = []
        for l in lineas[1..<fin] {
            guard let dos = l.firstIndex(of: ":") else { continue }
            let k = l[l.startIndex..<dos].trimmingCharacters(in: .whitespaces)
            let v = l[l.index(after: dos)...].trimmingCharacters(in: .whitespaces)
            if !k.isEmpty { meta.append((k, v)) }
        }
        let cuerpo = lineas[(fin + 1)...].joined(separator: "\n").trimmingCharacters(in: .whitespacesAndNewlines)
        return (meta, cuerpo)
    }

    /// Destinos de los `[[enlaces]]` de una nota (sin alias ni «#sección»; las imágenes `![[…]]` no cuentan), sin repetir.
    public static func enlaces(_ texto: String) -> [String] {
        guard let re = try? NSRegularExpression(pattern: #"(?<!!)\[\[([^\]\|\n]+)(?:\|[^\]\n]*)?\]\]"#) else { return [] }
        let ns = texto as NSString
        var vistos = Set<String>()
        var salida: [String] = []
        for m in re.matches(in: texto, range: NSRange(location: 0, length: ns.length)) where m.numberOfRanges > 1 {
            var t = ns.substring(with: m.range(at: 1))
            if let almohadilla = t.firstIndex(of: "#") { t = String(t[t.startIndex..<almohadilla]) }
            t = t.trimmingCharacters(in: .whitespaces)
            if !t.isEmpty, vistos.insert(t).inserted { salida.append(t) }
        }
        return salida
    }

    /// Cambia `[[destino|texto]]` por «texto» y `![[imagen]]` por «[imagen]» para poder pintar Markdown sencillo.
    public static func sinWikilinks(_ texto: String) -> String {
        var t = texto
        let reglas: [(String, String)] = [
            (#"!\[\[([^\]\n]+)\]\]"#, "[imagen: $1]"),
            (#"\[\[[^\]\|\n]+\|([^\]\n]*)\]\]"#, "$1"),
            (#"\[\[([^\]\n]+)\]\]"#, "$1"),
        ]
        for (patron, plantilla) in reglas {
            if let re = try? NSRegularExpression(pattern: patron) {
                t = re.stringByReplacingMatches(in: t, range: NSRange(location: 0, length: (t as NSString).length), withTemplate: plantilla)
            }
        }
        return t
    }
}

public extension APIClient {
    // MARK: La vault (leer: cualquier cuenta; guardar: administrador)

    /// Carpeta de la vault (`""` = la raíz): primero las carpetas, por nombre.
    func conocimientoArbol(_ path: String = "") async throws -> ConocimientoArbol {
        try await send(.get, "/api/v1/memory/tree", query: [URLQueryItem(name: "path", value: path)])
    }

    func conocimientoArchivo(_ path: String) async throws -> ConocimientoArchivo {
        try await send(.get, "/api/v1/memory/file", query: [URLQueryItem(name: "path", value: path)])
    }

    /// Guarda una nota. 409 si cambió desde que se abrió (el servidor explica por qué), 403 si no es editable.
    func conocimientoGuardar(path: String, contenido: String, baseSha: String) async throws -> ConocimientoGuardado {
        try await send(.put, "/api/v1/memory/file", body: ConocimientoGuardarBody(path: path, content: contenido, base_sha: baseSha))
    }

    /// Busca en los nombres y el texto de las notas (mínimo 2 caracteres).
    func conocimientoBuscar(_ texto: String) async throws -> [ConocimientoHallazgo] {
        try await send(.get, "/api/v1/memory/search", query: [URLQueryItem(name: "q", value: texto)])
    }

    func conocimientoRecientes(limite: Int = 12) async throws -> [ConocimientoRef] {
        try await send(.get, "/api/v1/memory/recent", query: [URLQueryItem(name: "limit", value: String(limite))])
    }

    /// Las notas que enlazan a esta.
    func conocimientoEnlazan(_ path: String) async throws -> [ConocimientoRef] {
        try await send(.get, "/api/v1/memory/backlinks", query: [URLQueryItem(name: "path", value: path)])
    }

    /// La ruta de la nota a la que apunta un `[[enlace]]` (404 si no existe).
    func conocimientoResolver(nombre: String, desde: String) async throws -> String {
        let r: ConocimientoRutaResuelta = try await send(.get, "/api/v1/memory/resolve",
                                                          query: [URLQueryItem(name: "name", value: nombre),
                                                                  URLQueryItem(name: "from_path", value: desde)])
        return r.path
    }

    // MARK: Qué sé de ti

    func hechosSobreTi() async throws -> [HechoSobreTi] { try await send(.get, "/api/v1/core/facts") }

    /// Confirma un hecho propuesto (solo administrador).
    func hechoConfirmar(id: Int) async throws {
        _ = try await data(.post, "/api/v1/core/facts/\(id)/verify")
    }

    /// Descarta un hecho (solo administrador): deja de valer, pero queda en el historial.
    func hechoDescartar(id: Int) async throws {
        _ = try await data(.post, "/api/v1/core/facts/\(id)/reject")
    }
}
