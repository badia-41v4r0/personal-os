import Foundation
#if canImport(FoundationNetworking)
import FoundationNetworking
#endif

public enum HTTPMethod: String, Sendable {
    case get = "GET", post = "POST", put = "PUT", patch = "PATCH", delete = "DELETE"
}

public enum APIError: Error, Equatable, LocalizedError {
    /// 401: credenciales o código incorrectos, o sesión caducada/revocada.
    case noAutorizado(String)
    case http(status: Int, mensaje: String)
    case red(String)
    case respuestaInvalida(String)
    case urlInvalida

    public var errorDescription: String? {
        switch self {
        case .noAutorizado(let m): return m
        case .http(_, let m): return m
        case .red(let m): return "No se pudo conectar con el servidor: \(m)"
        case .respuestaInvalida(let m): return "Respuesta inesperada del servidor (\(m))."
        case .urlInvalida: return "La dirección del servidor no es válida."
        }
    }

    public var esNoAutorizado: Bool {
        if case .noAutorizado = self { return true }
        return false
    }
}

struct AnyEncodable: Encodable {
    let valor: any Encodable
    func encode(to encoder: Encoder) throws { try valor.encode(to: encoder) }
}

/// Cliente de la API REST. Cada petición lleva `Authorization: Bearer <token>` (sin cookies ni CSRF).
public struct APIClient: Sendable {
    public let baseURL: URL
    public let token: String?
    private let session: URLSession

    public init(baseURL: URL, token: String? = nil, session: URLSession = .shared) {
        self.baseURL = baseURL
        self.token = token
        self.session = session
    }

    // MARK: - Construcción de peticiones

    public static func buildURL(base: URL, path: String, query: [URLQueryItem] = []) -> URL? {
        guard var c = URLComponents(url: base, resolvingAgainstBaseURL: false) else { return nil }
        var basePath = c.path
        while basePath.hasSuffix("/") { basePath.removeLast() }
        c.path = basePath + (path.hasPrefix("/") ? path : "/" + path)
        c.queryItems = query.isEmpty ? nil : query
        return c.url
    }

    func makeRequest(_ method: HTTPMethod, _ path: String, query: [URLQueryItem], body: (any Encodable)?) throws -> URLRequest {
        guard let url = Self.buildURL(base: baseURL, path: path, query: query) else { throw APIError.urlInvalida }
        var r = URLRequest(url: url)
        r.httpMethod = method.rawValue
        r.timeoutInterval = 30
        r.setValue("application/json", forHTTPHeaderField: "Accept")
        if let token { r.setValue("Bearer \(token)", forHTTPHeaderField: "Authorization") }
        if let body {
            r.setValue("application/json", forHTTPHeaderField: "Content-Type")
            r.httpBody = try JSONEncoder().encode(AnyEncodable(valor: body))
        }
        return r
    }

    // MARK: - Envío

    public func data(_ method: HTTPMethod, _ path: String, query: [URLQueryItem] = [], body: (any Encodable)? = nil) async throws -> Data {
        let req = try makeRequest(method, path, query: query, body: body)
        let datos: Data
        let resp: URLResponse
        do {
            (datos, resp) = try await session.data(for: req)
        } catch let e as URLError where e.code == .cancelled {
            throw CancellationError()
        } catch {
            throw APIError.red((error as NSError).localizedDescription)
        }
        guard let http = resp as? HTTPURLResponse else { throw APIError.respuestaInvalida("sin respuesta HTTP") }
        guard (200..<300).contains(http.statusCode) else {
            let msg = Self.mensajeDeError(datos, status: http.statusCode)
            if http.statusCode == 401 { throw APIError.noAutorizado(msg) }
            throw APIError.http(status: http.statusCode, mensaje: msg)
        }
        return datos
    }

    public func send<T: Decodable>(_ method: HTTPMethod, _ path: String, query: [URLQueryItem] = [],
                                   body: (any Encodable)? = nil, as tipo: T.Type = T.self) async throws -> T {
        let datos = try await data(method, path, query: query, body: body)
        do {
            return try JSONDecoder().decode(T.self, from: datos)
        } catch {
            throw APIError.respuestaInvalida("\(path): \(error.localizedDescription)")
        }
    }

    /// El `detail` de FastAPI: un texto, o una lista de errores de validación.
    static func mensajeDeError(_ datos: Data, status: Int) -> String {
        if let v = try? JSONDecoder().decode(JSONValue.self, from: datos), let detalle = v["detail"] {
            if let s = detalle.stringValue, !s.isEmpty { return s }
            if let lista = detalle.arrayValue {
                let msgs = lista.compactMap { $0["msg"]?.stringValue }
                if !msgs.isEmpty { return msgs.joined(separator: " ") }
            }
        }
        switch status {
        case 401: return "Sesión no válida."
        case 403: return "Tu cuenta no tiene permiso para hacer esto."
        case 404: return "No se ha encontrado."
        case 409: return "Ahora mismo no se puede: inténtalo de nuevo en un momento."
        case 422: return "Datos no válidos."
        case 500...599: return "El servidor ha tenido un problema (\(status))."
        default: return "Error \(status)."
        }
    }
}
