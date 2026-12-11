import Foundation
import Observation
import PersonalOSKit

/// Un día de la agenda con sus eventos.
struct DiaAgenda: Identifiable {
    let clave: String
    let eventos: [EventoCalendario]
    var id: String { clave }
}

@Observable
@MainActor
final class AgendaModel {
    var eventos: [EventoCalendario] = []
    var errorCalendario: String?
    var pendientes: [Tarea] = []
    var hechas: [Tarea] = []
    var error: String?
    var cargando = false
    @ObservationIgnored weak var app: AppModel?

    func cargar(refrescar: Bool = false) async {
        guard let app, let c = app.client else { return }
        cargando = true
        defer { cargando = false }
        // Las dos peticiones son independientes: si falla el calendario (Google caducado) las tareas se ven igual.
        do {
            let t = try await c.tareas()
            pendientes = t.pendientes
            hechas = t.hechas ?? []
            error = nil
        } catch {
            if let m = app.mensaje(error) { self.error = m }
        }
        do {
            let a = try await c.agenda(dias: 7, refrescar: refrescar)
            eventos = a.calendario?.eventos ?? []
            errorCalendario = a.calendario?.error
        } catch {
            if let m = app.mensaje(error) { errorCalendario = m }
        }
    }

    /// Los eventos de los próximos 7 días agrupados por día (un evento de varios días aparece en el primero).
    var dias: [DiaAgenda] {
        Dictionary(grouping: eventos, by: { $0.dia })
            .map { DiaAgenda(clave: $0.key, eventos: $0.value.sorted { ($0.inicio ?? "") < ($1.inicio ?? "") }) }
            .sorted { $0.clave < $1.clave }
    }

    func alternar(_ t: Tarea) async {
        guard let app, let c = app.client else { return }
        let hacer = !(t.hecho ?? false)
        do {
            try await c.marcarTarea(texto: t.texto, hecho: hacer)
            await cargar()
        } catch {
            if let m = app.mensaje(error) { self.error = m }
        }
    }

    func crear(texto: String, fecha: Date?) async -> Bool {
        guard let app, let c = app.client else { return false }
        let limpio = texto.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !limpio.isEmpty else { return false }
        do {
            try await c.nuevaTarea(texto: limpio, fecha: fecha.map(PODate.claveDia))
            await cargar()
            return true
        } catch {
            if let m = app.mensaje(error) { self.error = m }
            return false
        }
    }

    func limpiar() {
        eventos = []
        pendientes = []
        hechas = []
        error = nil
        errorCalendario = nil
    }
}
