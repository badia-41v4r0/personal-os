import Foundation
import Observation
import PersonalOSKit

@Observable
@MainActor
final class BandejaModel {
    var avisos: [Notificacion] = []
    var acciones: [Accion] = []
    var error: String?
    var cargando = false
    /// Ids de acciones que se están decidiendo ahora mismo (para no pulsar dos veces).
    var decidiendo: Set<String> = []
    @ObservationIgnored weak var app: AppModel?

    func cargar() async {
        guard let app, let c = app.client else { return }
        cargando = true
        defer { cargando = false }
        do {
            async let a = c.notificaciones(limit: 100)
            async let d = c.acciones(estado: "pending")
            avisos = try await a
            acciones = try await d
            error = nil
            await app.refrescarContadores()
        } catch {
            if let m = app.mensaje(error) { self.error = m }
        }
    }

    func decidir(_ accion: Accion, aprobar: Bool) async {
        guard let app, let c = app.client, !decidiendo.contains(accion.id) else { return }
        decidiendo.insert(accion.id)
        defer { decidiendo.remove(accion.id) }
        do {
            try await c.decidir(accion: accion, aprobar: aprobar)
            acciones.removeAll { $0.id == accion.id }
            error = nil
            await app.refrescarContadores()
        } catch {
            if let m = app.mensaje(error) { self.error = m }
            await cargar()  // puede que ya estuviera decidida o caducada
        }
    }

    func marcarLeida(id: Int) async {
        guard let app, let c = app.client else { return }
        if let i = avisos.firstIndex(where: { $0.id == id }) { avisos[i].read = true }
        do {
            try await c.marcarLeida(id)
            await app.refrescarContadores()
        } catch {
            if let m = app.mensaje(error) { self.error = m }
        }
    }

    func marcarTodas() async {
        guard let app, let c = app.client else { return }
        for i in avisos.indices { avisos[i].read = true }
        do {
            try await c.marcarTodasLeidas()
            await app.refrescarContadores()
        } catch {
            if let m = app.mensaje(error) { self.error = m }
        }
    }

    func limpiar() {
        avisos = []
        acciones = []
        error = nil
    }
}
