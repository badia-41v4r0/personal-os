import Foundation

private struct CanjeBody: Encodable {
    let codigo: String
    let device_name: String
    let platform: String
}

private struct LoginBody: Encodable {
    let username: String
    let password: String
    let device_name: String
    let platform: String
}

private struct PuenteBody: Encodable { let ruta: String }
private struct TextoBody: Encodable { let texto: String }
private struct CrearConversacionBody: Encodable {
    let asistente: String
    let texto: String
}
private struct DecideBody: Encodable {
    let aprobar: Bool
    let hash: String
}
private struct TareaNuevaBody: Encodable {
    let texto: String
    let area: String
    let fecha: String?
}
private struct TareaHechaBody: Encodable {
    let texto: String
    let hecho: Bool
}

public extension APIClient {
    static let apiSoportada = 1

    // MARK: Emparejamiento (sin token)

    /// Comprueba que la dirección es un Personal OS y que habla una versión de API que la app entiende.
    func info() async throws -> ServerInfo {
        let i: ServerInfo = try await send(.get, "/api/v1/info")
        guard i.producto == "Personal OS" else {
            throw APIError.respuestaInvalida("esa dirección no es un Personal OS")
        }
        guard i.api == Self.apiSoportada else {
            throw APIError.respuestaInvalida("el servidor usa la API \(i.api) y esta app entiende la \(Self.apiSoportada): actualiza la app o el servidor")
        }
        return i
    }

    func canjear(codigo: String, dispositivo: String) async throws -> PairingResult {
        try await send(.post, "/api/v1/auth/app/canjear",
                       body: CanjeBody(codigo: codigo.trimmingCharacters(in: .whitespaces), device_name: dispositivo, platform: "ios"))
    }

    func login(usuario: String, contrasena: String, dispositivo: String) async throws -> PairingResult {
        try await send(.post, "/api/v1/auth/app/login",
                       body: LoginBody(username: usuario, password: contrasena, device_name: dispositivo, platform: "ios"))
    }

    func puente(ruta: String) async throws -> PuenteResult {
        try await send(.post, "/api/v1/auth/app/puente", body: PuenteBody(ruta: ruta))
    }

    func dispositivos() async throws -> [Dispositivo] {
        try await send(.get, "/api/v1/auth/dispositivos")
    }

    func cerrarSesion(dispositivo id: Int) async throws {
        _ = try await data(.delete, "/api/v1/auth/dispositivos/\(id)")
    }

    /// Último id de evento: para escuchar solo lo nuevo desde ahora.
    func cursorEventos() async throws -> Int {
        let v: JSONValue = try await send(.get, "/api/v1/events/cursor")
        return v["id"]?.intValue ?? 0
    }

    // MARK: Portada y resumen

    func home() async throws -> HomeResponse { try await send(.get, "/api/v1/home") }
    func resumen() async throws -> ResumenResponse { try await send(.get, "/api/v1/resumen") }
    func instancia() async throws -> Instancia { try await send(.get, "/api/v1/instancia") }

    // MARK: Jarvis

    func conversaciones(asistente: String = "jarvis", limit: Int = 60) async throws -> [Conversacion] {
        try await send(.get, "/api/v1/conversaciones",
                       query: [URLQueryItem(name: "asistente", value: asistente), URLQueryItem(name: "limit", value: String(limit))])
    }

    func crearConversacion(asistente: String = "jarvis", texto: String = "") async throws -> Conversacion {
        try await send(.post, "/api/v1/conversaciones", body: CrearConversacionBody(asistente: asistente, texto: texto))
    }

    func conversacion(_ id: String) async throws -> ConversacionDetalle {
        try await send(.get, "/api/v1/conversaciones/\(id)")
    }

    func enviar(conversacion id: String, texto: String) async throws -> EnvioResult {
        try await send(.post, "/api/v1/conversaciones/\(id)/mensajes", body: TextoBody(texto: texto))
    }

    func interrumpir(conversacion id: String) async throws {
        _ = try await data(.post, "/api/v1/conversaciones/\(id)/interrumpir")
    }

    func encargos(conversacion id: String) async throws -> [Encargo] {
        try await send(.get, "/api/v1/conversaciones/\(id)/encargos")
    }

    func encargo(conversacion id: String, encargo eid: String) async throws -> EncargoDetalle {
        try await send(.get, "/api/v1/conversaciones/\(id)/encargos/\(eid)")
    }

    func subagentes() async throws -> SubagentesResponse { try await send(.get, "/api/v1/subagentes") }

    // MARK: Bandeja

    func notificaciones(limit: Int = 100) async throws -> [Notificacion] {
        try await send(.get, "/api/v1/notifications", query: [URLQueryItem(name: "limit", value: String(limit))])
    }

    func contarAvisos() async throws -> ContadorAvisos { try await send(.get, "/api/v1/notifications/count") }

    func marcarLeida(_ id: Int) async throws {
        _ = try await data(.post, "/api/v1/notifications/\(id)/read")
    }

    func marcarTodasLeidas() async throws {
        _ = try await data(.post, "/api/v1/notifications/read-all")
    }

    func acciones(estado: String? = "pending", limit: Int = 100) async throws -> [Accion] {
        var q = [URLQueryItem(name: "limit", value: String(limit))]
        if let estado { q.append(URLQueryItem(name: "estado", value: estado)) }
        return try await send(.get, "/api/v1/actions", query: q)
    }

    func decidir(accion: Accion, aprobar: Bool) async throws {
        _ = try await data(.post, "/api/v1/actions/\(accion.id)/decide", body: DecideBody(aprobar: aprobar, hash: accion.hash ?? ""))
    }

    // MARK: Agenda y tareas

    func agenda(dias: Int = 7, refrescar: Bool = false) async throws -> AgendaResponse {
        var q = [URLQueryItem(name: "dias", value: String(dias))]
        if refrescar { q.append(URLQueryItem(name: "refresh", value: "true")) }
        return try await send(.get, "/api/v1/agenda", query: q)
    }

    func tareas() async throws -> TareasResponse { try await send(.get, "/api/v1/tasks") }

    func nuevaTarea(texto: String, fecha: String?, area: String = "personal") async throws {
        _ = try await data(.post, "/api/v1/tasks", body: TareaNuevaBody(texto: texto, area: area, fecha: fecha))
    }

    func marcarTarea(texto: String, hecho: Bool) async throws {
        _ = try await data(.post, "/api/v1/tasks/done", body: TareaHechaBody(texto: texto, hecho: hecho))
    }
}
