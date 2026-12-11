import Foundation

public enum ServerAddressError: Error, Equatable, LocalizedError {
    case vacia
    case invalida

    public var errorDescription: String? {
        switch self {
        case .vacia: return "Escribe la dirección de tu servidor."
        case .invalida: return "Esa dirección no parece válida. Ejemplo: https://jarvis.tu-red.ts.net"
        }
    }
}

public enum ServerAddress {
    /// Deja la dirección en `esquema://host[:puerto]` (sin barra final ni ruta). Sin esquema, se usa https.
    public static func normalize(_ entrada: String) throws -> URL {
        var s = entrada.trimmingCharacters(in: .whitespacesAndNewlines)
        if s.isEmpty { throw ServerAddressError.vacia }
        if !s.contains("://") { s = "https://" + s }
        guard let c = URLComponents(string: s), let host = c.host, !host.isEmpty,
              let esquema = c.scheme?.lowercased(), esquema == "http" || esquema == "https" else {
            throw ServerAddressError.invalida
        }
        var out = URLComponents()
        out.scheme = esquema
        out.host = host
        out.port = c.port
        guard let url = out.url else { throw ServerAddressError.invalida }
        return url
    }

    /// La URL del WebSocket de eventos (`wss://…/api/v1/ws?after=N`).
    public static func webSocketURL(base: URL, after: Int) -> URL? {
        guard var c = URLComponents(url: base, resolvingAgainstBaseURL: false) else { return nil }
        c.scheme = (c.scheme == "http") ? "ws" : "wss"
        c.path = "/api/v1/ws"
        c.queryItems = [URLQueryItem(name: "after", value: String(max(after, 0)))]
        return c.url
    }

    /// Une el servidor con una ruta que devuelve el servidor (p. ej. la del puente).
    public static func resolve(base: URL, path: String) -> URL? {
        var s = base.absoluteString
        while s.hasSuffix("/") { s.removeLast() }
        return URL(string: s + (path.hasPrefix("/") ? path : "/" + path))
    }
}
