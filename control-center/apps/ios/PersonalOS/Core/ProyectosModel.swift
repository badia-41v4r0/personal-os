import Foundation
import Observation
import PersonalOSKit

/// La lista de repos del programador. Solo lectura.
@Observable
final class ProyectosModel {
    var repos: [ProyectoResumen] = []
    var error: String?
    var cargando = false
    var cargado = false

    /// `refrescar` salta la caché de GitHub (10 min).
    @MainActor
    func cargar(_ app: AppModel, refrescar: Bool = false) async {
        guard let c = app.client else { return }
        cargando = true
        defer { cargando = false }
        do {
            repos = try await c.proyectosLista(refrescar: refrescar)
            error = nil
            cargado = true
        } catch {
            if let m = app.mensaje(error) { self.error = m }
        }
    }
}

/// Una repo: ramas con sus commits, encargos, PR e issues.
@Observable
final class ProyectoDetalleModel {
    var detalle: ProyectoDetalle?
    var error: String?
    var cargando = false

    @MainActor
    func cargar(_ app: AppModel, _ nombre: String) async {
        guard let c = app.client else { return }
        cargando = true
        defer { cargando = false }
        do {
            detalle = try await c.proyectoDetalle(nombre)
            error = nil
        } catch {
            if let m = app.mensaje(error) { self.error = m }
        }
    }
}
