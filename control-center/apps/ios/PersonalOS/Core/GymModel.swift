import Foundation
import Observation
import PersonalOSKit

// MARK: - El entreno que estás haciendo (se guarda en el equipo hasta que lo terminas)

struct SerieEnCurso: Identifiable, Codable, Equatable {
    var id = UUID()
    /// Kilos como se escriben («82,5»). Vacío = peso corporal.
    var peso = ""
    var reps = ""
    var hecha = false
    /// «62,5 kg × 6», lo que pide el entrenador para esta serie.
    var objetivo: String?
}

struct EjercicioEnCurso: Identifiable, Codable, Equatable {
    var id = UUID()
    var nombre: String
    var descansoS = 90
    var series: [SerieEnCurso] = []
    /// «3 × 6–10 · último 60×9, 55×9».
    var resumen: String?
    var opcional = false
}

struct EntrenoEnCurso: Codable, Equatable {
    var fecha: String
    var sesion: String?
    var ejercicios: [EjercicioEnCurso]
    var inicio: Date

    var seriesHechas: Int { ejercicios.reduce(0) { $0 + $1.series.filter(\.hecha).count } }
    var seriesTotales: Int { ejercicios.reduce(0) { $0 + $1.series.count } }
}

/// La pantalla de Entrenamiento: el resumen y la sesión que toca, el historial y el entreno en curso con su descanso.
/// Registrar pide cuenta de administrador (lo comprueba la pantalla y, si no, el servidor).
@Observable
@MainActor
final class GymModel {
    var resumen: GymResumen?
    var entrenos: [GymEntrenoResumen] = []
    var error: String?
    var cargando = false
    var cargado = false

    var enCurso: EntrenoEnCurso?
    var guardando = false
    var errorGuardar: String?
    /// Un aviso suave dentro del entreno («pon las repeticiones»).
    var aviso: String?

    /// El descanso es local: una hora de fin, así sigue bien aunque la app pase a segundo plano.
    var descansoFin: Date?
    var descansoTotal = 0

    @ObservationIgnored weak var app: AppModel?
    private static let claveBorrador = "gymEntrenoEnCurso"
    private static let claveDescansoAuto = "gymDescansoAuto"

    init() {
        if let d = UserDefaults.standard.data(forKey: Self.claveBorrador),
           let e = try? JSONDecoder().decode(EntrenoEnCurso.self, from: d) {
            enCurso = e
        }
    }

    // MARK: Datos del servidor

    func cargar() async {
        guard let app, let c = app.client else { return }
        cargando = true
        defer { cargando = false }
        do {
            async let r = c.gymResumen()
            async let e = c.gymEntrenos()
            resumen = try await r
            entrenos = try await e
            error = nil
            cargado = true
        } catch {
            if let m = app.mensaje(error) { self.error = m }
        }
    }

    /// Cuántas sesiones lleva la semana y cuántas hay previstas.
    var semanaHechas: Int { resumen?.semana?.sesiones ?? 0 }
    var semanaPrevistas: Int { resumen?.semana?.previstas ?? 0 }

    // MARK: Empezar, continuar, descartar

    var descansoAutomatico: Bool {
        get { UserDefaults.standard.object(forKey: Self.claveDescansoAuto) as? Bool ?? true }
        set { UserDefaults.standard.set(newValue, forKey: Self.claveDescansoAuto) }
    }

    /// Prepara el entreno con los ejercicios de la sesión (o vacío, para apuntar uno libre).
    func empezar(desde sesion: GymSesionPlan?) {
        let lista = (sesion?.lista ?? []).map(Self.ejercicioDesdePlan)
        enCurso = EntrenoEnCurso(fecha: PODate.claveDia(Date()), sesion: sesion.map { String($0.nombre.prefix(60)) },
                                 ejercicios: lista, inicio: Date())
        errorGuardar = nil
        aviso = nil
        persistir()
    }

    func descartar() {
        enCurso = nil
        errorGuardar = nil
        aviso = nil
        pararDescanso()
        UserDefaults.standard.removeObject(forKey: Self.claveBorrador)
    }

    nonisolated static func ejercicioDesdePlan(_ e: GymEjercicioPlan) -> EjercicioEnCurso {
        let objs = e.seriesObjetivo
        let n = e.numSeries > 0 ? e.numSeries : (objs.isEmpty ? 3 : objs.count)
        var series: [SerieEnCurso] = []
        for i in 0..<n {
            let o = i < objs.count ? objs[i] : objs.last
            var s = SerieEnCurso()
            if let p = o?.peso, p > 0 { s.peso = Formato.numero(p, decimales: 2) }
            if let r = o?.repsNumero ?? primerEntero(o?.repsTexto ?? "") { s.reps = String(r) }
            if let o { s.objetivo = textoObjetivo(o) }
            series.append(s)
        }
        var partes: [String] = []
        if !e.seriesTexto.isEmpty { partes.append(e.seriesTexto) }
        if let u = e.ultimo?.series, !u.isEmpty { partes.append("último " + u.joined(separator: ", ")) }
        return EjercicioEnCurso(nombre: e.nombre, descansoS: e.descansoSegundos > 0 ? e.descansoSegundos : 90, series: series,
                                resumen: partes.isEmpty ? nil : partes.joined(separator: " · "), opcional: e.opcional ?? false)
    }

    nonisolated static func textoObjetivo(_ o: GymSerieObjetivo) -> String {
        let reps = o.repsTexto.isEmpty ? "?" : o.repsTexto
        if let p = o.peso, p > 0 { return "\(Formato.numero(p, decimales: 2)) kg × \(reps)" }
        return "PC × \(reps)"
    }

    /// El primer número de un texto como «6–10» (el 6).
    nonisolated static func primerEntero(_ s: String) -> Int? {
        let digitos = s.drop(while: { !$0.isNumber }).prefix(while: { $0.isNumber })
        return Int(digitos)
    }

    // MARK: Cambios dentro del entreno

    private func mutar(_ ej: UUID, _ cambio: (inout EjercicioEnCurso) -> Void) {
        guard var e = enCurso, let i = e.ejercicios.firstIndex(where: { $0.id == ej }) else { return }
        cambio(&e.ejercicios[i])
        enCurso = e
        persistir()
    }

    private func mutarSerie(_ ej: UUID, _ serie: UUID, _ cambio: (inout SerieEnCurso) -> Void) {
        mutar(ej) { e in
            guard let j = e.series.firstIndex(where: { $0.id == serie }) else { return }
            cambio(&e.series[j])
        }
    }

    func serie(_ ej: UUID, _ serie: UUID) -> SerieEnCurso? {
        enCurso?.ejercicios.first(where: { $0.id == ej })?.series.first(where: { $0.id == serie })
    }

    func ponerPeso(_ ej: UUID, _ serie: UUID, _ valor: String) { mutarSerie(ej, serie) { $0.peso = valor } }
    func ponerReps(_ ej: UUID, _ serie: UUID, _ valor: String) { mutarSerie(ej, serie) { $0.reps = valor } }

    /// Marca la serie como hecha (y arranca el descanso) o la deja otra vez pendiente.
    func alternarSerie(_ ej: UUID, _ serie: UUID) {
        guard let s = self.serie(ej, serie) else { return }
        if s.hecha {
            mutarSerie(ej, serie) { $0.hecha = false }
            return
        }
        let reps = Int(s.reps.trimmingCharacters(in: .whitespaces)) ?? 0
        guard reps > 0 else {
            aviso = "Escribe las repeticiones antes de marcar la serie."
            return
        }
        if !s.peso.isEmpty && Formato.leerNumero(s.peso) == nil {
            aviso = "El peso no es un número."
            return
        }
        aviso = nil
        mutarSerie(ej, serie) { $0.hecha = true }
        Plataforma.vibrar(.suave)
        if descansoAutomatico, let e = enCurso?.ejercicios.first(where: { $0.id == ej }) {
            iniciarDescanso(e.descansoS, ejercicio: e.nombre)
        }
    }

    func anadirSerie(_ ej: UUID) {
        mutar(ej) { e in
            var nueva = e.series.last ?? SerieEnCurso()
            nueva.id = UUID()
            nueva.hecha = false
            e.series.append(nueva)
        }
    }

    func quitarSerie(_ ej: UUID, _ serie: UUID) {
        mutar(ej) { $0.series.removeAll { $0.id == serie } }
    }

    func anadirEjercicio(nombre: String) {
        let limpio = nombre.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !limpio.isEmpty, var e = enCurso else { return }
        e.ejercicios.append(EjercicioEnCurso(nombre: limpio, descansoS: 90, series: [SerieEnCurso(), SerieEnCurso(), SerieEnCurso()]))
        enCurso = e
        persistir()
    }

    func quitarEjercicio(_ ej: UUID) {
        guard var e = enCurso else { return }
        e.ejercicios.removeAll { $0.id == ej }
        enCurso = e
        persistir()
    }

    // MARK: Guardar

    /// Lo hecho, en el texto que entiende el servidor. Vacío si no hay ninguna serie marcada.
    func textoRegistro() -> String {
        guard let e = enCurso else { return "" }
        let hechos: [GymTextoRegistro.Ejercicio] = e.ejercicios.map { ej in
            let series: [(peso: Double?, reps: Int)] = ej.series.filter(\.hecha).map { s in
                (peso: Formato.leerNumero(s.peso), reps: Int(s.reps.trimmingCharacters(in: .whitespaces)) ?? 0)
            }
            return GymTextoRegistro.Ejercicio(nombre: ej.nombre, series: series)
        }
        return GymTextoRegistro.componer(hechos)
    }

    @discardableResult
    func guardar() async -> Bool {
        guard let app, let c = app.client, let e = enCurso else { return false }
        let texto = textoRegistro()
        guard !texto.isEmpty else {
            errorGuardar = "Marca al menos una serie como hecha."
            return false
        }
        guardando = true
        defer { guardando = false }
        do {
            _ = try await c.gymRegistrar(texto: texto, fecha: e.fecha, sesion: e.sesion)
            descartar()
            Plataforma.vibrar(.exito)
            await cargar()
            return true
        } catch {
            if let m = app.mensaje(error) { errorGuardar = m }
            return false
        }
    }

    private func persistir() {
        if let e = enCurso, let d = try? JSONEncoder().encode(e) {
            UserDefaults.standard.set(d, forKey: Self.claveBorrador)
        }
    }

    // MARK: Descanso

    func iniciarDescanso(_ segundos: Int, ejercicio: String?) {
        let s = max(5, segundos)
        descansoTotal = s
        descansoFin = Date().addingTimeInterval(TimeInterval(s))
        Notifier.shared.avisarDescanso(en: s, ejercicio: ejercicio)
    }

    func ajustarDescanso(_ delta: Int) {
        guard let fin = descansoFin else { return }
        let nuevo = fin.addingTimeInterval(TimeInterval(delta))
        descansoTotal = max(5, descansoTotal + delta)
        descansoFin = nuevo
        let restante = Int(nuevo.timeIntervalSinceNow)
        if restante > 0 { Notifier.shared.avisarDescanso(en: restante, ejercicio: nil) } else { Notifier.shared.cancelarDescanso() }
    }

    func pararDescanso() {
        descansoFin = nil
        Notifier.shared.cancelarDescanso()
    }

    /// Al cerrar la sesión: lo del servidor se olvida, pero el entreno a medias se conserva (es tuyo y está en el equipo;
    /// si la sesión caduca a mitad de un entreno, no se pierde).
    func limpiar() {
        resumen = nil
        entrenos = []
        error = nil
        cargado = false
    }
}
