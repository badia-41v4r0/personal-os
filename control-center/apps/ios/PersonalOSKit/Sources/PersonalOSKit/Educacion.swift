import Foundation

// Educación (`/api/v1/education/…`, `/api/v1/me/education…`; backend/app/modules/education.py y personal.py).
// Casi todo es opcional: la app no debe romperse porque el servidor añada o quite un campo.

public struct EduSiguiente: Codable, Equatable, Sendable {
    public let texto: String
    public let fecha: String?
    public let hora: String?
    public let dias: Int?
}

public struct EduAsignatura: Codable, Equatable, Identifiable, Sendable {
    public let codigo: String
    public let nombre: String
    public let creditos: Double?
    public let notaActual: String?
    public let estado: String?
    public let formula: String?
    public let minimos: String?
    /// «verde», «ambar» o «rojo».
    public let semaforo: String?
    public let siguiente: EduSiguiente?
    public let pendientes: Int?
    public let atrasadas: Int?
    public let bloquesHechos: Int?
    public let bloquesPasados: Int?
    public let bloquesFuturos: Int?
    public let tarjetasHoy: Int?

    public var id: String { codigo }

    enum CodingKeys: String, CodingKey {
        case codigo, nombre, creditos, estado, formula, minimos, semaforo, siguiente, pendientes, atrasadas
        case notaActual = "nota_actual"
        case bloquesHechos = "bloques_hechos"
        case bloquesPasados = "bloques_pasados"
        case bloquesFuturos = "bloques_futuros"
        case tarjetasHoy = "tarjetas_hoy"
    }
}

public struct EduProgreso: Codable, Equatable, Sendable {
    public let avisos: Int?
    public let ejemplosAvisos: [String]?
    public let planificadosHastaHoy: Int?
    public let hechos: Int?
    public let restantes: Int?
    public let capacidad: Int?
    public let margen: Int?
    public let fin: String?
    /// «ok», «justo» o «no_cabe».
    public let estado: String?

    enum CodingKeys: String, CodingKey {
        case avisos, hechos, restantes, capacidad, margen, fin, estado
        case ejemplosAvisos = "ejemplos_avisos"
        case planificadosHastaHoy = "planificados_hasta_hoy"
    }
}

public struct EduSemana: Codable, Equatable, Identifiable, Sendable {
    public let semana: String
    public let planificadasH: Double?
    public let capacidadH: Double?
    public let realesH: Double?
    public let actual: Bool?

    public var id: String { semana }

    enum CodingKeys: String, CodingKey {
        case semana, actual
        case planificadasH = "planificadas_h"
        case capacidadH = "capacidad_h"
        case realesH = "reales_h"
    }
}

public struct EduTiempo: Codable, Equatable, Sendable {
    public let sesiones: Int?
    public let horas: Double?
    public let mediaMin: Double?
    public let planMin: Int?

    enum CodingKeys: String, CodingKey {
        case sesiones, horas
        case mediaMin = "media_min"
        case planMin = "plan_min"
    }
}

/// `GET /education/overview`.
public struct EduResumen: Codable, Equatable, Sendable {
    public let hoy: String?
    public let asignaturas: [EduAsignatura]?
    public let progreso: EduProgreso?
    public let carga: [EduSemana]?
    public let tiempo: EduTiempo?
    public let canvasNuevos: Int?

    enum CodingKeys: String, CodingKey {
        case hoy, asignaturas, progreso, carga, tiempo
        case canvasNuevos = "canvas_nuevos"
    }
}

// MARK: - Lo marcable de hoy (`GET /me/education`)

/// Un bloque de hoy o un objetivo de la semana.
public struct EduItem: Codable, Equatable, Identifiable, Sendable {
    public let clave: String
    public let texto: String
    public let hecho: Bool?
    public var id: String { clave }
}

public struct EduEntregaCheck: Codable, Equatable, Identifiable, Sendable {
    public let clave: String
    public let texto: String
    public let fecha: String?
    public let hora: String?
    public let hecho: Bool?
    public let atrasada: Bool?
    public var id: String { clave }
}

public struct EduTareaUni: Codable, Equatable, Identifiable, Sendable {
    public let texto: String
    public let fecha: String?
    public let atrasada: Bool?
    public var id: String { texto + "|" + (fecha ?? "") }
}

public struct EduHoy: Codable, Equatable, Sendable {
    public let entregas: [EduEntregaCheck]?
    public let bloquesHoy: [EduItem]?
    public let objetivosSemana: [EduItem]?
    public let tareas: [EduTareaUni]?

    enum CodingKeys: String, CodingKey {
        case entregas, tareas
        case bloquesHoy = "bloques_hoy"
        case objetivosSemana = "objetivos_semana"
    }
}

// MARK: - Plan (`GET /education/plan`)

public struct EduBloque: Codable, Equatable, Identifiable, Sendable {
    public let clave: String
    public let hora: String?
    public let texto: String
    public let asig: String?
    public let hecho: Bool?
    public var id: String { clave }
}

public struct EduEntrega: Codable, Equatable, Identifiable, Sendable {
    public let clave: String
    public let texto: String
    public let hora: String?
    public let asig: String?
    public let hecha: Bool?
    /// «sin_empezar», «en_curso», «revisando» o «entregada».
    public let estado: String?
    public let dias: Int?
    public var id: String { clave }

    /// La fecha («AAAA-MM-DD») va dentro de la clave: «entrega|2026-12-15|texto».
    public var fecha: String? {
        let partes = clave.split(separator: "|", maxSplits: 2, omittingEmptySubsequences: false)
        return partes.count >= 2 ? String(partes[1]) : nil
    }
}

public struct EduDia: Codable, Equatable, Identifiable, Sendable {
    public let dia: String
    public let bloques: [EduBloque]?
    public let entregas: [EduEntrega]?
    public var id: String { dia }
}

public struct EduPlan: Codable, Equatable, Sendable {
    public let desde: String?
    public let dias: [EduDia]
}

// MARK: - Cronómetro, Canvas y repaso

public struct EduTemporizador: Codable, Equatable, Sendable {
    public let activo: Bool
    public let label: String?
    public let asignatura: String?
    /// UTC sin zona («2026-12-11T09:30:00»).
    public let desde: String?
    public let segundos: Int?
}

public struct EduCambioCanvas: Codable, Equatable, Identifiable, Sendable {
    public let id: Int
    /// «nuevo», «movido» o «retirado».
    public let tipo: String
    public let titulo: String
    public let antes: String?
    public let ahora: String?
    public let visto: Bool?
}

public struct EduTarjeta: Codable, Equatable, Identifiable, Sendable {
    public let id: Int
    public let asignatura: String
    public let tipo: String?
    public let frente: String
    public let dorso: String
    public let fuente: String?
}

public struct EduRetencion: Codable, Equatable, Identifiable, Sendable {
    public let asig: String
    public let acierto: Int?
    public let revisiones: Int?
    public var id: String { asig }
}

public struct EduRepasoStats: Codable, Equatable, Sendable {
    public let total: Int?
    public let hoy: Int?
    public let nuevas: Int?
    public let rachaDias: Int?
    public let retencion: [EduRetencion]?

    enum CodingKeys: String, CodingKey {
        case total, hoy, nuevas, retencion
        case rachaDias = "racha_dias"
    }
}

public struct EduReprogramado: Codable, Equatable, Sendable {
    public let avisos: [String]?
}

// MARK: - Peticiones

private struct EduMarcarBody: Encodable {
    let clave: String
    let hecho: Bool
}

private struct EduEstadoBody: Encodable {
    let clave: String
    let estado: String
}

private struct EduTimerBody: Encodable {
    let label: String
}

private struct EduNotaBody: Encodable {
    let nota: Int
}

public extension APIClient {
    func eduResumen() async throws -> EduResumen { try await send(.get, "/api/v1/education/overview") }

    func eduHoy() async throws -> EduHoy { try await send(.get, "/api/v1/me/education") }

    func eduPlan(desde: String? = nil, dias: Int = 7) async throws -> EduPlan {
        var q = [URLQueryItem(name: "dias", value: String(dias))]
        if let desde { q.append(URLQueryItem(name: "desde", value: desde)) }
        return try await send(.get, "/api/v1/education/plan", query: q)
    }

    func eduTemporizador() async throws -> EduTemporizador { try await send(.get, "/api/v1/education/timer") }

    func eduIniciarTemporizador(etiqueta: String) async throws {
        _ = try await data(.post, "/api/v1/education/timer/start", body: EduTimerBody(label: etiqueta))
    }

    /// 409 si no hay ninguno en marcha.
    func eduPararTemporizador() async throws {
        _ = try await data(.post, "/api/v1/education/timer/stop")
    }

    func eduCambiosCanvas() async throws -> [EduCambioCanvas] { try await send(.get, "/api/v1/education/canvas") }

    func eduCanvasVistos() async throws {
        _ = try await data(.post, "/api/v1/education/canvas/seen")
    }

    /// Marca o desmarca un bloque, una entrega o un objetivo por su clave (solo administrador).
    func eduMarcar(clave: String, hecho: Bool) async throws {
        _ = try await data(.post, "/api/v1/me/education/check", body: EduMarcarBody(clave: clave, hecho: hecho))
    }

    func eduEstadoEntrega(clave: String, estado: String) async throws {
        _ = try await data(.post, "/api/v1/education/entrega-estado", body: EduEstadoBody(clave: clave, estado: estado))
    }

    /// Recalcula el plan desde hoy (reescribe el «Plan diario» de las notas semanales).
    func eduReprogramar() async throws -> EduReprogramado {
        try await send(.post, "/api/v1/education/reschedule")
    }

    func eduRepasoStats() async throws -> EduRepasoStats { try await send(.get, "/api/v1/education/cards/stats") }

    func eduTarjetasPendientes(limite: Int = 20) async throws -> [EduTarjeta] {
        try await send(.get, "/api/v1/education/cards/due", query: [URLQueryItem(name: "limit", value: String(limite))])
    }

    /// Nota del repaso: 0 otra vez, 3 difícil, 4 bien, 5 fácil.
    func eduRepasar(tarjeta id: Int, nota: Int) async throws {
        _ = try await data(.post, "/api/v1/education/cards/\(id)/review", body: EduNotaBody(nota: nota))
    }
}
