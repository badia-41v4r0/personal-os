import Foundation

private struct TareaEditarBody: Encodable {
    let texto: String
    let area: String
    let fecha: String?
}

private struct GymRegistroBody: Encodable {
    let texto: String
    let fecha: String
    let sesion: String?
}

/// Endpoints de las áreas con pantalla propia en la app: Tareas y Entrenamiento.
public extension APIClient {
    // MARK: Tareas (escribir pide cuenta de administrador)

    /// Cambia texto, fecha y área (por id: dos tareas pueden tener el mismo texto). Sin fecha, la quita.
    func editarTarea(id: Int, texto: String, fecha: String?, area: String) async throws {
        _ = try await data(.patch, "/api/v1/tasks/\(id)", body: TareaEditarBody(texto: texto, area: area, fecha: fecha))
    }

    func borrarTarea(id: Int) async throws {
        _ = try await data(.delete, "/api/v1/tasks/\(id)")
    }

    // MARK: Entrenamiento

    /// La semana, la última sesión, la que toca hoy y las últimas 8 semanas de volumen.
    func gymResumen() async throws -> GymResumen { try await send(.get, "/api/v1/gym/overview") }

    /// Todos los entrenos, del más reciente al más antiguo.
    func gymEntrenos() async throws -> [GymEntrenoResumen] { try await send(.get, "/api/v1/gym/workouts") }

    func gymEntreno(_ id: String) async throws -> GymEntrenoDetalle { try await send(.get, "/api/v1/gym/workouts/\(id)") }

    /// Sin guardar nada: lo que el servidor entiende del texto (solo administrador).
    func gymRevisarRegistro(texto: String, fecha: String, sesion: String?) async throws -> GymRegistroPrevia {
        try await send(.post, "/api/v1/gym/register/preview", body: GymRegistroBody(texto: texto, fecha: fecha, sesion: sesion))
    }

    /// Apunta el entreno en el registro (solo administrador). 409 si ya hay esa sesión ese día.
    func gymRegistrar(texto: String, fecha: String, sesion: String?) async throws -> GymRegistroResultado {
        try await send(.post, "/api/v1/gym/register", body: GymRegistroBody(texto: texto, fecha: fecha, sesion: sesion))
    }
}
