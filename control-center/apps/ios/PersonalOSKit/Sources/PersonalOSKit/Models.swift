import Foundation

// Modelos de la API de Personal OS. Todo lo que el servidor puede omitir es opcional: la app nunca debe romperse
// porque falte un campo.

// MARK: - Servidor y sesión

public struct ServerInfo: Codable, Equatable, Sendable {
    public let producto: String
    public let version: String
    public let api: Int
}

public struct PairingResult: Codable, Equatable, Sendable {
    public let token: String
    public let username: String
    public let role: String
    public let deviceId: Int
    public let expiresAt: String?
    public let mustChangePassword: Bool
    public let api: Int?

    enum CodingKeys: String, CodingKey {
        case token, username, role, api
        case deviceId = "device_id"
        case expiresAt = "expires_at"
        case mustChangePassword = "must_change_password"
    }
}

public struct PuenteResult: Codable, Equatable, Sendable {
    public let url: String
    public let caducaEn: Int?

    enum CodingKeys: String, CodingKey {
        case url
        case caducaEn = "caduca_en"
    }
}

public struct Dispositivo: Codable, Equatable, Identifiable, Sendable {
    public let id: Int
    public let tipo: String?
    public let nombre: String?
    public let plataforma: String?
    public let creada: String?
    public let ultimoUso: String?
    public let caduca: String?
    public let actual: Bool?

    enum CodingKeys: String, CodingKey {
        case id, tipo, nombre, plataforma, creada, caduca, actual
        case ultimoUso = "ultimo_uso"
    }
}

public struct OkResponse: Codable, Equatable, Sendable {
    public let ok: Bool?
}

// MARK: - Avisos y decisiones

public struct Notificacion: Codable, Equatable, Identifiable, Sendable {
    public let id: Int
    public let ts: String?
    public let level: String?
    public let title: String
    public let body: String?
    public let url: String?
    public let source: String?
    public var read: Bool?
    public let pushed: Int?

    public var leida: Bool { read ?? false }
}

public struct ContadorAvisos: Codable, Equatable, Sendable {
    public let unread: Int
    public let porDecidir: Int
    public let acciones: Int?
    public let solicitudes: Int?

    enum CodingKeys: String, CodingKey {
        case unread, acciones, solicitudes
        case porDecidir = "por_decidir"
    }
}

/// Una acción de un agente que espera (o esperó) la decisión del usuario.
public struct Accion: Codable, Equatable, Identifiable, Sendable {
    public let id: String
    public let capability: String
    public let level: Int?
    public var status: String
    public let actor: String?
    public let actorType: String?
    public let reason: String?
    public let summary: String?
    public let payload: JSONValue?
    public let hash: String?
    public let tainted: Bool?
    public let result: JSONValue?
    public let error: String?
    public let createdAt: String?
    public let expiresAt: String?
    public let reversible: Bool?

    enum CodingKeys: String, CodingKey {
        case id, capability, level, status, actor, reason, summary, payload, hash, tainted, result, error, reversible
        case actorType = "actor_type"
        case createdAt = "created_at"
        case expiresAt = "expires_at"
    }

    public var pendiente: Bool { status == "pending" }
}

// MARK: - Conversaciones

public struct Conversacion: Codable, Equatable, Identifiable, Sendable {
    public let id: String
    public let asistente: String?
    public let titulo: String?
    public let estado: String?
    public let creada: String?
    public let actividad: String?
    public let mensajes: Int?
}

public struct MensajeChat: Codable, Equatable, Identifiable, Sendable {
    public let id: Int
    public let rol: String
    public let texto: String
    public let runId: String?
    public let ts: String?
    public let canal: String?

    enum CodingKeys: String, CodingKey {
        case id, rol, texto, ts, canal
        case runId = "run_id"
    }
}

public struct RespuestaChat: Codable, Equatable, Identifiable, Sendable {
    public let id: String
    public let estado: String
    public let inicio: String?
    public let fin: String?
    public let creada: String?
    public let error: String?

    public var enCurso: Bool { estado == "queued" || estado == "running" }
}

public struct ConversacionDetalle: Codable, Equatable, Sendable {
    public let conversacion: Conversacion
    public let mensajes: [MensajeChat]
    public let respuestas: [RespuestaChat]

    /// Hay un turno sin terminar.
    public var ocupada: Bool { respuestas.contains { $0.enCurso } }
}

public struct EnvioResult: Codable, Equatable, Sendable {
    public let runId: String?
    public let status: String?

    enum CodingKeys: String, CodingKey {
        case runId = "run_id"
        case status
    }
}

public struct Encargo: Codable, Equatable, Identifiable, Sendable {
    public let id: String
    public let asistente: String
    public let tarea: String?
    public var estado: String
    public let resultado: String?
    public let runId: String?
    public let sesionId: String?
    public let creada: String?
    public let terminada: String?

    enum CodingKeys: String, CodingKey {
        case id, asistente, tarea, estado, resultado, creada, terminada
        case runId = "run_id"
        case sesionId = "sesion_id"
    }

    /// en_cola | trabajando | hecha | fallida | interrumpida
    public var enCurso: Bool { estado == "en_cola" || estado == "trabajando" }
}

public struct EncargoMensaje: Codable, Equatable, Identifiable, Sendable {
    public let id: Int
    public let rol: String
    public let texto: String
    public let ts: String?
}

public struct EncargoDetalle: Codable, Equatable, Sendable {
    public let encargo: Encargo
    public let mensajes: [EncargoMensaje]
}

public struct Subagente: Codable, Equatable, Identifiable, Sendable {
    public let clave: String
    public let nombre: String
    public let descripcion: String?

    public var id: String { clave }
}

public struct SubagentesResponse: Codable, Equatable, Sendable {
    public let chatUnico: Bool?
    public let subagentes: [Subagente]

    enum CodingKeys: String, CodingKey {
        case chatUnico = "chat_unico"
        case subagentes
    }
}

// MARK: - Instancia y áreas

public struct Modulo: Codable, Equatable, Identifiable, Sendable {
    public let id: String
    public let nombre: String
    public let descripcion: String?
    public let nucleo: Bool?
    public let activo: Bool
    public let web: [String]?

    /// La pantalla principal del módulo en el panel web.
    public var rutaPrincipal: String? { web?.first }
}

public struct Instancia: Codable, Equatable, Sendable {
    public let nombre: String?
    public let asistente: String?
    public let idioma: String?
    public let areas: [String: String]?
    public let modulos: [Modulo]
    public let chatUnico: Bool?

    enum CodingKeys: String, CodingKey {
        case nombre, asistente, idioma, areas, modulos
        case chatUnico = "chat_unico"
    }
}

// MARK: - Portada (/home)

public struct ItemAgenda: Codable, Equatable, Identifiable, Sendable {
    public let hora: String?
    public let fin: String?
    public let titulo: String
    public let tipo: String?

    public var id: String { "\(hora ?? "-")|\(titulo)|\(tipo ?? "")" }
}

public struct Insight: Codable, Equatable, Identifiable, Sendable {
    public let tipo: String?
    public let titulo: String
    public let texto: String?
    public let fuente: String?
    public let url: String?

    public var id: String { "\(titulo)|\(texto ?? "")" }
}

public struct HomeResponse: Codable, Equatable, Sendable {
    public struct Gym: Codable, Equatable, Sendable {
        public let sesiones: Int?
        public let planificadas: Int?
    }
    public struct Estudios: Codable, Equatable, Sendable {
        public let entregasSemana: Int?
        public let proxima: JSONValue?
        enum CodingKeys: String, CodingKey {
            case entregasSemana = "entregas_semana"
            case proxima
        }
    }
    public struct Carrera: Codable, Equatable, Sendable {
        public let ofertasNuevas: Int?
        public let candidaturas: Int?
        enum CodingKeys: String, CodingKey {
            case ofertasNuevas = "ofertas_nuevas"
            case candidaturas
        }
    }
    public struct Tareas: Codable, Equatable, Sendable {
        public let pendientes: Int?
        public let atrasadas: Int?
    }
    public struct Preocupa: Codable, Equatable, Sendable {
        public let alertas: Int?
        public let avisos: Int?
    }
    public struct Finanzas: Codable, Equatable, Sendable {
        public let ahorro: JSONValue?
        public let gastos: JSONValue?
        public let ingresos: JSONValue?
    }

    public let saludo: String?
    public let nombre: String?
    public let fecha: String?
    public let foco: [String]?
    public let agenda: [ItemAgenda]?
    public let agendaError: String?
    public let gym: Gym?
    public let estudios: Estudios?
    public let carrera: Carrera?
    public let tareas: Tareas?
    public let preocupa: Preocupa?
    public let finanzas: Finanzas?
    public let insights: [Insight]?

    enum CodingKeys: String, CodingKey {
        case saludo, nombre, fecha, foco, agenda, gym, estudios, carrera, tareas, preocupa, finanzas, insights
        case agendaError = "agenda_error"
    }
}

// MARK: - Resumen (/resumen, para widgets)

public struct ResumenResponse: Codable, Equatable, Sendable {
    public struct Agenda: Codable, Equatable, Sendable {
        public let proximos: [ItemAgenda]?
        public let quedan: Int?
        public let error: String?
    }
    public struct Tareas: Codable, Equatable, Sendable {
        public let pendientes: Int?
        public let atrasadas: Int?
        public let foco: [String]?
    }
    public struct Avisos: Codable, Equatable, Sendable {
        public let sinLeer: Int?
        public let porDecidir: Int?
        enum CodingKeys: String, CodingKey {
            case sinLeer = "sin_leer"
            case porDecidir = "por_decidir"
        }
    }

    public let generado: String?
    public let saludo: String?
    public let nombre: String?
    public let fecha: String?
    public let agenda: Agenda?
    public let tareas: Tareas?
    public let estudios: JSONValue?
    public let avisos: Avisos?
}

// MARK: - Agenda y tareas

public struct EventoCalendario: Codable, Equatable, Identifiable, Sendable {
    public let id: String
    public let calendario: String?
    public let titulo: String
    public let lugar: String?
    public let dia: String
    public let hasta: String?
    public let inicio: String?
    public let fin: String?
    public let deJarvis: Bool?

    enum CodingKeys: String, CodingKey {
        case id, calendario, titulo, lugar, dia, hasta, inicio, fin
        case deJarvis = "de_jarvis"
    }

    public var todoElDia: Bool { inicio == nil }
}

public struct AgendaResponse: Codable, Equatable, Sendable {
    public struct Calendario: Codable, Equatable, Sendable {
        public let eventos: [EventoCalendario]?
        public let error: String?
    }
    public let hoy: String?
    public let calendario: Calendario?
}

public struct Tarea: Codable, Equatable, Identifiable, Sendable {
    /// El id de la base (el servidor nuevo lo manda; sirve para editar y borrar).
    public let serverId: Int?
    public let texto: String
    public let fecha: String?
    public let area: String?
    public var hecho: Bool?
    public let hechoEl: String?
    public let atrasada: Bool?

    public var id: String { serverId.map { "t\($0)" } ?? "\(texto)|\(fecha ?? "")|\(area ?? "")" }

    enum CodingKeys: String, CodingKey {
        case serverId = "id"
        case texto, fecha, area, hecho, atrasada
        case hechoEl = "hecho_el"
    }
}

public struct TareasResponse: Codable, Equatable, Sendable {
    public let pendientes: [Tarea]
    public let hechas: [Tarea]?
    public let areas: [String: String]?
}
