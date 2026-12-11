import Foundation
import Observation
import PersonalOSKit

/// La pantalla de Educación: hoy (cómo vas, plan, entregas), asignaturas, plan por semanas y repaso.
/// Marcar y escribir piden cuenta de administrador (la pantalla desactiva los controles y, si no, lo comprueba el servidor).
@Observable
@MainActor
final class EducacionModel {
    var resumen: EduResumen?
    var hoy: EduHoy?
    /// Las entregas de los próximos 45 días, con su estado fino.
    var entregas: [EduEntrega] = []
    var cronometro: EduTemporizador?
    var cambiosCanvas: [EduCambioCanvas] = []
    var repaso: EduRepasoStats?

    var error: String?
    var cargando = false
    var cargado = false
    var ocupado = false
    /// Un mensaje de lo último que se hizo («Plan recalculado…»).
    var aviso: String?

    // Plan por semanas
    var semanaDesde = EducacionModel.lunes(de: Date())
    var semana: [EduDia] = []
    var errorSemana: String?
    var cargandoSemana = false

    // Sesión de repaso
    var cola: [EduTarjeta]?
    var indice = 0
    var repasadas = 0
    var errorRepaso: String?

    @ObservationIgnored weak var app: AppModel?

    // MARK: Carga

    nonisolated private static func resultado<T: Sendable>(_ f: @Sendable () async throws -> T) async -> Result<T, Error> {
        do { return .success(try await f()) } catch { return .failure(error) }
    }

    func cargar() async {
        guard let app, let c = app.client else { return }
        cargando = true
        defer { cargando = false }
        async let r = EducacionModel.resultado { try await c.eduResumen() }
        async let h = EducacionModel.resultado { try await c.eduHoy() }
        async let p = EducacionModel.resultado { try await c.eduPlan(dias: 45) }
        async let t = EducacionModel.resultado { try await c.eduTemporizador() }
        async let s = EducacionModel.resultado { try await c.eduRepasoStats() }
        let (rr, hr, pr, tr, sr) = await (r, h, p, t, s)
        var primero: String?
        func anota(_ e: Error) { if primero == nil, let m = app.mensaje(e) { primero = m } }
        switch rr {
        case .success(let v): resumen = v
        case .failure(let e): anota(e)
        }
        switch hr {
        case .success(let v): hoy = v
        case .failure(let e): anota(e)
        }
        switch pr {
        case .success(let v): entregas = v.dias.flatMap { $0.entregas ?? [] }
        case .failure(let e): anota(e)
        }
        switch tr {
        case .success(let v): cronometro = v.activo ? v : nil
        case .failure(let e): anota(e)
        }
        switch sr {
        case .success(let v): repaso = v
        case .failure(let e): anota(e)
        }
        error = primero
        if primero == nil || resumen != nil { cargado = true }
        if (resumen?.canvasNuevos ?? 0) > 0 { await cargarCanvas() } else { cambiosCanvas = [] }
    }

    private func cargarCanvas() async {
        guard let app, let c = app.client else { return }
        do {
            cambiosCanvas = try await c.eduCambiosCanvas().filter { !($0.visto ?? false) }
        } catch {
            _ = app.mensaje(error)
        }
    }

    // MARK: Lo que se ve

    var asignaturas: [EduAsignatura] { resumen?.asignaturas ?? [] }

    /// Entregas sin hacer en los próximos 14 días (el panel hace lo mismo; el resto se ve en el Plan).
    var entregasProximas: [EduEntrega] {
        entregas.filter { !($0.hecha ?? false) && ($0.dias ?? 0) <= 14 }
    }

    var entregasAtrasadas: [EduEntregaCheck] {
        (hoy?.entregas ?? []).filter { ($0.atrasada ?? false) && !($0.hecho ?? false) }
    }

    // MARK: Marcar y cambiar

    /// Bloque, entrega u objetivo por su clave.
    func marcar(clave: String, hecho: Bool) async {
        await escribir { try await $0.eduMarcar(clave: clave, hecho: hecho) }
    }

    func marcarTarea(texto: String) async {
        await escribir { try await $0.marcarTarea(texto: texto, hecho: true) }
    }

    func cambiarEstado(_ e: EduEntrega, estado: String) async {
        await escribir { try await $0.eduEstadoEntrega(clave: e.clave, estado: estado) }
    }

    func iniciarCronometro(etiqueta: String) async {
        await escribir { try await $0.eduIniciarTemporizador(etiqueta: etiqueta) }
    }

    func pararCronometro() async {
        await escribir { try await $0.eduPararTemporizador() }
    }

    func canvasVistos() async {
        await escribir { try await $0.eduCanvasVistos() }
    }

    func reprogramar() async {
        guard let app, let c = app.client else { return }
        ocupado = true
        defer { ocupado = false }
        do {
            let r = try await c.eduReprogramar()
            let avisos = r.avisos ?? []
            aviso = avisos.isEmpty ? "Plan recalculado desde hoy con lo que has marcado."
                : "Plan recalculado con avisos: " + avisos.prefix(2).joined(separator: " · ")
            error = nil
            await cargar()
            await cargarSemana()
        } catch {
            if let m = app.mensaje(error) { self.error = m }
        }
    }

    private func escribir(_ accion: (APIClient) async throws -> Void) async {
        guard let app, let c = app.client else { return }
        ocupado = true
        defer { ocupado = false }
        do {
            try await accion(c)
            error = nil
            aviso = nil
            await cargar()
            if !semana.isEmpty { await cargarSemana() }
        } catch {
            if let m = app.mensaje(error) { self.error = m }
        }
    }

    // MARK: Plan por semanas

    nonisolated static func lunes(de fecha: Date) -> Date {
        let cal = Calendar.current
        let dia = cal.component(.weekday, from: fecha)  // 1 = domingo … 7 = sábado
        let atras = (dia + 5) % 7
        let d = cal.date(byAdding: .day, value: -atras, to: fecha) ?? fecha
        return cal.startOfDay(for: d)
    }

    func moverSemana(_ semanas: Int) async {
        semanaDesde = Calendar.current.date(byAdding: .day, value: 7 * semanas, to: semanaDesde) ?? semanaDesde
        await cargarSemana()
    }

    func irASemanaActual() async {
        semanaDesde = Self.lunes(de: Date())
        await cargarSemana()
    }

    func cargarSemana() async {
        guard let app, let c = app.client else { return }
        cargandoSemana = true
        defer { cargandoSemana = false }
        do {
            let p = try await c.eduPlan(desde: PODate.claveDia(semanaDesde), dias: 7)
            semana = p.dias
            errorSemana = nil
        } catch {
            if let m = app.mensaje(error) { errorSemana = m }
        }
    }

    // MARK: Repaso

    func empezarRepaso() async {
        guard let app, let c = app.client else { return }
        ocupado = true
        defer { ocupado = false }
        do {
            let t = try await c.eduTarjetasPendientes(limite: 20)
            cola = t
            indice = 0
            repasadas = 0
            errorRepaso = nil
        } catch {
            if let m = app.mensaje(error) { errorRepaso = m }
        }
    }

    var tarjetaActual: EduTarjeta? {
        guard let cola, indice < cola.count else { return nil }
        return cola[indice]
    }

    /// 0 otra vez, 3 difícil, 4 bien, 5 fácil.
    func responder(nota: Int) async {
        guard let app, let c = app.client, let t = tarjetaActual else { return }
        ocupado = true
        defer { ocupado = false }
        do {
            try await c.eduRepasar(tarjeta: t.id, nota: nota)
            indice += 1
            repasadas += 1
            errorRepaso = nil
        } catch {
            if let m = app.mensaje(error) { errorRepaso = m }
        }
    }

    func terminarRepaso() async {
        cola = nil
        indice = 0
        errorRepaso = nil
        guard let app, let c = app.client else { return }
        do { repaso = try await c.eduRepasoStats() } catch { _ = app.mensaje(error) }
    }

    func limpiar() {
        resumen = nil
        hoy = nil
        entregas = []
        cronometro = nil
        cambiosCanvas = []
        repaso = nil
        error = nil
        cargado = false
        aviso = nil
        semana = []
        cola = nil
    }
}
