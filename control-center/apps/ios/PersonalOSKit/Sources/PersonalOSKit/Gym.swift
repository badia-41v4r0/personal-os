import Foundation

// Modelos del gym (`/api/v1/gym/…`). Todo es opcional salvo lo imprescindible: la app no debe romperse porque
// el entrenador añada o quite un campo.

// MARK: - Sesión planificada o recomendada

public struct GymSerieObjetivo: Codable, Equatable, Sendable {
    public let peso: Double?
    /// Un número (8) o un rango en texto («6–10»).
    public let reps: JSONValue?
    public let rir: JSONValue?

    public var repsTexto: String { reps?.stringValue ?? "" }
    public var repsNumero: Int? { reps?.intValue }
}

public struct GymObjetivo: Codable, Equatable, Sendable {
    public let accion: String?
    public let motivo: String?
    public let precaucion: String?
    public let top: GymSerieObjetivo?
    public let backoffs: [GymSerieObjetivo]?
    public let seriesObjetivo: [GymSerieObjetivo]?

    enum CodingKeys: String, CodingKey {
        case accion, motivo, precaucion, top, backoffs
        case seriesObjetivo = "series_objetivo"
    }
}

public struct GymUltimo: Codable, Equatable, Sendable {
    public let fecha: String?
    public let series: [String]?
}

public struct GymEjercicioPlan: Codable, Equatable, Sendable {
    public let ejercicioId: String?
    public let nombre: String
    public let series: Double?
    public let rango: [Double?]?
    public let descansoS: Double?
    public let opcional: Bool?
    public let objetivo: GymObjetivo?
    public let ultimo: GymUltimo?
    public let instrucciones: String?

    enum CodingKeys: String, CodingKey {
        case nombre, series, rango, opcional, objetivo, ultimo, instrucciones
        case ejercicioId = "id"
        case descansoS = "descanso_s"
    }

    public var numSeries: Int { Int(series ?? 0) }
    public var descansoSegundos: Int { Int(descansoS ?? 0) }

    /// «3 × 6–10» (series y rango de repeticiones), o solo las series si no hay rango.
    public var seriesTexto: String {
        guard numSeries > 0 else { return "" }
        guard let r = rango, r.count == 2, let minimo = r[0], let maximo = r[1] else { return "\(numSeries) series" }
        let a = Int(minimo), b = Int(maximo)
        return a == b ? "\(numSeries) × \(a)" : "\(numSeries) × \(a)–\(b)"
    }

    /// Las series que se intentan, una por serie: lo que dice el entrenador o, si no, el top set repetido.
    public var seriesObjetivo: [GymSerieObjetivo] {
        if let s = objetivo?.seriesObjetivo, !s.isEmpty { return s }
        var out: [GymSerieObjetivo] = []
        if let t = objetivo?.top { out.append(t) }
        out.append(contentsOf: objetivo?.backoffs ?? [])
        return out
    }
}

/// Una sesión que toca: la recomendada por el entrenador (`siguiente`) o la que aceptaste (`planificada`).
public struct GymSesionPlan: Codable, Equatable, Sendable {
    public let id: String?
    public let fecha: String?
    public let nombre: String
    public let estado: String?
    public let ejercicios: [GymEjercicioPlan]?
    public let justificacion: String?
    public let objetivo: String?
    public let duracionEstimadaMin: Double?
    public let workoutId: String?

    enum CodingKeys: String, CodingKey {
        case id, fecha, nombre, estado, ejercicios, justificacion, objetivo
        case duracionEstimadaMin = "duracion_estimada_min"
        case workoutId = "workout_id"
    }

    public var lista: [GymEjercicioPlan] { ejercicios ?? [] }
    /// Ya hay un entreno asociado a esta sesión (se hizo).
    public var hecha: Bool { workoutId != nil || estado == "hecha" }
}

// MARK: - Resumen (/gym/overview)

public struct GymUltimoEntreno: Codable, Equatable, Sendable {
    public let id: String?
    public let fecha: String?
    public let nombre: String?
    public let series: Int?
    public let volumen: Double?
    public let duracionMin: Double?

    enum CodingKeys: String, CodingKey {
        case id, fecha, nombre, series, volumen
        case duracionMin = "duracion_min"
    }
}

public struct GymPeriodo: Codable, Equatable, Sendable {
    public let sesiones: Int?
    public let previstas: Int?
    public let series: Int?
    public let volumen: Double?
    public let desde: String?
}

public struct GymSemanaVolumen: Codable, Equatable, Sendable {
    public let semana: String
    public let sesiones: Int?
    public let series: Int?
    public let volumen: Double?
}

public struct GymConsistencia: Codable, Equatable, Sendable {
    public let porcentaje: Double?
    public let mediaSemanal: Double?

    enum CodingKeys: String, CodingKey {
        case porcentaje
        case mediaSemanal = "media_semanal"
    }
}

public struct GymRutinaActiva: Codable, Equatable, Sendable {
    public let id: String?
    public let nombre: String?
    public let version: Int?
}

public struct GymResumen: Codable, Equatable, Sendable {
    public let hoy: String?
    public let ultima: GymUltimoEntreno?
    public let semana: GymPeriodo?
    public let mes: GymPeriodo?
    public let semanas: [GymSemanaVolumen]?
    public let consistencia: GymConsistencia?
    public let rutina: GymRutinaActiva?
    public let siguiente: GymSesionPlan?
    public let planificada: GymSesionPlan?
    public let decisionesPendientes: Int?

    enum CodingKeys: String, CodingKey {
        case hoy, ultima, semana, mes, semanas, consistencia, rutina, siguiente, planificada
        case decisionesPendientes = "decisiones_pendientes"
    }

    /// La sesión de la que hablar: la planificada si la hay y, si no, la que recomienda el entrenador.
    public var sesionDeHoy: GymSesionPlan? { planificada ?? siguiente }
}

// MARK: - Historial

/// Una fila de `/gym/workouts` (aquí `ejercicios` es solo la cantidad).
public struct GymEntrenoResumen: Codable, Equatable, Identifiable, Sendable {
    public let id: String
    public let fecha: String
    public let nombre: String
    public let series: Int?
    public let volumen: Double?
    public let ejercicios: Int?
    public let duracionMin: Double?

    enum CodingKeys: String, CodingKey {
        case id, fecha, nombre, series, volumen, ejercicios
        case duracionMin = "duracion_min"
    }
}

public struct GymSerieRegistrada: Codable, Equatable, Sendable {
    public let peso: Double?
    public let reps: Double?
    public let calentamiento: Bool?
    public let fallo: Bool?
    public let drop: Bool?
    public let rpe: Double?
    public let e1rm: Double?
    public let rol: String?
}

public struct GymEjercicioRegistrado: Codable, Equatable, Sendable {
    public let id: String?
    public let nombre: String
    public let series: [GymSerieRegistrada]?
    public let volumen: Double?
    public let efectivas: Int?
}

public struct GymRecord: Codable, Equatable, Sendable {
    public let nombre: String?
    public let tipo: String?
    public let detalle: String?
}

public struct GymComparacionResumen: Codable, Equatable, Sendable {
    public let estado: String?
    public let cumplimiento: Double?
}

/// `/gym/workouts/{id}`: un entreno con todas sus series.
public struct GymEntrenoDetalle: Codable, Equatable, Sendable {
    public let id: String
    public let fecha: String
    public let nombre: String
    public let series: Int?
    public let volumen: Double?
    public let duracionMin: Double?
    public let ejercicios: [GymEjercicioRegistrado]?
    public let records: [GymRecord]?
    public let comparacion: GymComparacionResumen?

    enum CodingKeys: String, CodingKey {
        case id, fecha, nombre, series, volumen, ejercicios, records, comparacion
        case duracionMin = "duracion_min"
    }
}

// MARK: - Registrar un entreno

public struct GymRegistroEjercicio: Codable, Equatable, Sendable {
    public let nombre: String
    public let series: [String]
}

public struct GymRegistroPrevia: Codable, Equatable, Sendable {
    public let sesion: String
    public let ejercicios: [GymRegistroEjercicio]
    public let avisos: [String]
}

public struct GymRegistroResultado: Codable, Equatable, Sendable {
    public let ok: Bool?
    public let sesion: String?
    public let ejercicios: Int?
}

/// Convierte un entreno hecho en el texto que entiende `/gym/register` (el formato de compartir de Hevy).
public enum GymTextoRegistro {
    public struct Ejercicio: Equatable, Sendable {
        public var nombre: String
        /// `peso` nil o 0 = peso corporal.
        public var series: [(peso: Double?, reps: Int)]

        public init(nombre: String, series: [(peso: Double?, reps: Int)]) {
            self.nombre = nombre
            self.series = series
        }

        public static func == (a: Ejercicio, b: Ejercicio) -> Bool {
            a.nombre == b.nombre && a.series.count == b.series.count
                && zip(a.series, b.series).allSatisfy { $0.peso == $1.peso && $0.reps == $1.reps }
        }
    }

    /// Un nombre que el lector del servidor no confunda con una serie ni con una línea «Nombre: series».
    static func limpiarNombre(_ s: String) -> String {
        let sinRaros = s.replacingOccurrences(of: ":", with: " ").replacingOccurrences(of: "#", with: " ")
            .replacingOccurrences(of: "\n", with: " ")
        return sinRaros.split(separator: " ", omittingEmptySubsequences: true).joined(separator: " ")
    }

    /// «82.5» o «80» (sin ceros de más, con punto decimal sea cual sea el idioma del dispositivo).
    static func numero(_ d: Double) -> String {
        d == d.rounded() ? String(Int(d)) : String(format: "%g", d)
    }

    /// Un bloque por ejercicio, separados por una línea en blanco. Los ejercicios sin series se omiten.
    public static func componer(_ ejercicios: [Ejercicio]) -> String {
        var bloques: [String] = []
        for e in ejercicios {
            let nombre = limpiarNombre(e.nombre)
            let validas = e.series.filter { $0.reps > 0 }
            guard !nombre.isEmpty, !validas.isEmpty else { continue }
            var lineas = [nombre]
            for (i, s) in validas.enumerated() {
                if let p = s.peso, p > 0 {
                    lineas.append("Set \(i + 1): \(numero(p)) kg x \(s.reps)")
                } else {
                    lineas.append("Set \(i + 1): \(s.reps)")
                }
            }
            bloques.append(lineas.joined(separator: "\n"))
        }
        return bloques.joined(separator: "\n\n")
    }
}
