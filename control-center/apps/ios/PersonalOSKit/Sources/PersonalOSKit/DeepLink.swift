import Foundation

/// A dónde lleva un enlace (`personalos://abrir?ruta=/bandeja/&aviso=123`) o la ruta de un aviso.
public enum DeepLinkTarget: Equatable, Sendable {
    case inicio
    case bandeja(aviso: Int?)
    case agenda
    case jarvis(conversacion: String?)
    case area(ruta: String)
}

public enum DeepLink {
    public static let scheme = "personalos"

    /// Interpreta `personalos://abrir?ruta=…&aviso=…`. Devuelve nil si no es un enlace de la app.
    public static func parse(_ url: URL) -> DeepLinkTarget? {
        guard url.scheme?.lowercased() == scheme,
              let c = URLComponents(url: url, resolvingAgainstBaseURL: false) else { return nil }
        let destino = (c.host ?? "").lowercased()
        guard destino == "abrir" || destino.isEmpty else { return nil }
        let ruta = c.queryItems?.first(where: { $0.name == "ruta" })?.value ?? "/"
        let aviso = c.queryItems?.first(where: { $0.name == "aviso" })?.value.flatMap { Int($0) }
        return target(ruta: ruta, aviso: aviso)
    }

    /// La pantalla nativa que corresponde a una ruta del panel; lo que no tiene pantalla nativa va al panel web.
    public static func target(ruta: String, aviso: Int? = nil) -> DeepLinkTarget {
        var limpia = ruta.trimmingCharacters(in: .whitespaces)
        if let i = limpia.firstIndex(where: { $0 == "?" || $0 == "#" }) { limpia = String(limpia[..<i]) }
        if !limpia.hasPrefix("/") || limpia.hasPrefix("//") { limpia = "/" }
        let partes = limpia.split(separator: "/").map(String.init)
        guard let primera = partes.first else { return .inicio }
        switch primera {
        case "bandeja":
            return .bandeja(aviso: aviso)
        case "agenda", "tareas":
            return .agenda
        case "conversaciones":
            return .jarvis(conversacion: partes.count > 1 ? partes[1] : nil)
        default:
            return .area(ruta: limpia)
        }
    }

    /// El enlace que representa una ruta (para guardarlo en el aviso local y recuperarlo al tocarlo).
    public static func url(ruta: String, aviso: Int? = nil) -> URL? {
        var c = URLComponents()
        c.scheme = scheme
        c.host = "abrir"
        var q = [URLQueryItem(name: "ruta", value: ruta)]
        if let aviso { q.append(URLQueryItem(name: "aviso", value: String(aviso))) }
        c.queryItems = q
        return c.url
    }
}
