import Foundation
import Observation
import PersonalOSKit

/// La pantalla de Ocio: pelis y series (lo que ves, lo que quieres ver y lo que te ha gustado).
/// Escribir pide cuenta de administrador: la pantalla desactiva los controles si no lo es.
@Observable
@MainActor
final class OcioModel {
    var items: [OcioItem] = []
    /// Si el servidor tiene la clave de TMDB (sin ella se añade a mano, sin carátula ni información).
    var tmdb = false
    var error: String?
    var errorAccion: String?
    var errorBusqueda: String?
    var resultados: [OcioResultado] = []
    var buscando = false
    var cargando = false
    var cargado = false
    var ocupado = false
    @ObservationIgnored weak var app: AppModel?

    func cargar() async {
        guard let app, let c = app.client else { return }
        cargando = true
        defer { cargando = false }
        do {
            let l = try await c.ocioLista()
            items = l.items
            tmdb = l.tmdb
            error = nil
            cargado = true
        } catch {
            if let m = app.mensaje(error) { self.error = m }
        }
    }

    func buscar(_ texto: String, tipo: String?) async {
        guard let app, let c = app.client else { return }
        let t = texto.trimmingCharacters(in: .whitespacesAndNewlines)
        guard tmdb, t.count >= 2 else {
            resultados = []
            errorBusqueda = nil
            return
        }
        buscando = true
        defer { buscando = false }
        do {
            let r = try await c.ocioBuscar(t, tipo: tipo)
            if Task.isCancelled { return }
            resultados = r
            errorBusqueda = nil
        } catch {
            if let m = app.mensaje(error) { errorBusqueda = m }
        }
    }

    // MARK: Cambios

    @discardableResult
    private func accion(_ operacion: (APIClient) async throws -> Void) async -> Bool {
        guard let app, let c = app.client else { return false }
        ocupado = true
        defer { ocupado = false }
        do {
            try await operacion(c)
            errorAccion = nil
        } catch {
            if let m = app.mensaje(error) { errorAccion = m }
            return false
        }
        await cargar()
        return true
    }

    @discardableResult
    func anadir(tipo: String, tmdbId: Int?, titulo: String, estado: String) async -> Bool {
        await accion { try await $0.ocioAnadir(tipo: tipo, tmdbId: tmdbId, titulo: titulo, estado: estado) }
    }

    @discardableResult
    func cambiar(_ i: OcioItem, _ cambios: OcioCambios) async -> Bool {
        await accion { try await $0.ocioCambiar(id: i.id, cambios) }
    }

    /// Un capítulo más (y pasa de temporada si se acaba la actual).
    func siguienteCapitulo(_ i: OcioItem) async {
        let s = i.siguiente
        await cambiar(i, OcioCambios(temporada: s.temporada, capitulo: s.capitulo))
    }

    @discardableResult
    func actualizarInfo(_ i: OcioItem) async -> Bool {
        await accion { try await $0.ocioActualizar(id: i.id) }
    }

    @discardableResult
    func quitar(_ i: OcioItem) async -> Bool {
        await accion { try await $0.ocioQuitar(id: i.id) }
    }

    func limpiar() {
        items = []
        resultados = []
        error = nil
        errorAccion = nil
        errorBusqueda = nil
        cargado = false
    }
}
