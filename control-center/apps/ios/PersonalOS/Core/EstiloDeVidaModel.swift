import Foundation
import Observation
import PersonalOSKit

/// Estilo de vida: viajes, actividades, compras, garantías, suscripciones e intereses. Escribir pide cuenta de administrador.
@Observable
@MainActor
final class EstiloDeVidaModel {
    var elementos: [EstiloElemento] = []
    var error: String?
    var cargando = false
    var cargado = false
    @ObservationIgnored weak var app: AppModel?

    var grupos: [EstiloGrupo] { EstiloTipos.agrupar(elementos) }

    func cargar() async {
        guard let app, let c = app.client else { return }
        cargando = true
        defer { cargando = false }
        do {
            elementos = try await c.estiloLista()
            error = nil
            cargado = true
        } catch {
            if let m = app.mensaje(error) { self.error = m }
        }
    }

    @discardableResult
    func crear(tipo: String, titulo: String, dia: Date?) async -> Bool {
        guard let app, let c = app.client else { return false }
        let t = titulo.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !t.isEmpty else { return false }
        do {
            try await c.estiloCrear(tipo: tipo, titulo: t, dia: dia.map(PODate.claveDia))
            error = nil
            await cargar()
            return true
        } catch {
            if let m = app.mensaje(error) { self.error = m }
            return false
        }
    }

    func borrar(_ e: EstiloElemento) async {
        guard let app, let c = app.client else { return }
        do {
            try await c.estiloBorrar(id: e.id)
            elementos.removeAll { $0.id == e.id }
            error = nil
        } catch {
            if let m = app.mensaje(error) { self.error = m }
            await cargar()
        }
    }
}
