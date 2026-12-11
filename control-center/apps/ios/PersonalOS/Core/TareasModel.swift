import Foundation
import Observation
import PersonalOSKit

/// La pantalla de Tareas: lista agrupada, filtro por área y los cambios (crear, editar, marcar, borrar).
/// Escribir pide cuenta de administrador: la pantalla desactiva los controles si no lo es.
@Observable
@MainActor
final class TareasModel {
    var pendientes: [Tarea] = []
    var hechas: [Tarea] = []
    var areas: [String: String] = [:]
    var error: String?
    var cargando = false
    var cargado = false
    /// nil = todas las áreas.
    var filtroArea: String?
    @ObservationIgnored weak var app: AppModel?

    func cargar() async {
        guard let app, let c = app.client else { return }
        cargando = true
        defer { cargando = false }
        do {
            let t = try await c.tareas()
            pendientes = t.pendientes
            hechas = t.hechas ?? []
            areas = t.areas ?? [:]
            if let f = filtroArea, areas[f] == nil, !pendientes.contains(where: { $0.area == f }) { filtroArea = nil }
            error = nil
            cargado = true
        } catch {
            if let m = app.mensaje(error) { self.error = m }
        }
    }

    // MARK: Lo que se ve

    /// Las claves de área en orden estable: «personal» primero y el resto por nombre.
    var clavesDeArea: [String] {
        var claves = Set(areas.keys)
        for t in pendientes { if let a = t.area, !a.isEmpty { claves.insert(a) } }
        return claves.sorted { a, b in
            if a == "personal" { return true }
            if b == "personal" { return false }
            return nombreArea(a).localizedCaseInsensitiveCompare(nombreArea(b)) == .orderedAscending
        }
    }

    func nombreArea(_ clave: String?) -> String {
        guard let clave, !clave.isEmpty else { return "" }
        return areas[clave] ?? clave
    }

    var grupos: [GrupoTareas] {
        AgrupadorTareas.agrupar(pendientes, hoy: PODate.claveDia(Date()), area: filtroArea)
    }

    var totalPendientes: Int { grupos.reduce(0) { $0 + $1.tareas.count } }

    var hechasVisibles: [Tarea] {
        let l = filtroArea == nil ? hechas : hechas.filter { $0.area == filtroArea }
        return Array(l.prefix(15))
    }

    // MARK: Cambios

    @discardableResult
    func crear(texto: String, fecha: Date?, area: String) async -> Bool {
        guard let app, let c = app.client else { return false }
        let limpio = texto.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !limpio.isEmpty else { return false }
        do {
            try await c.nuevaTarea(texto: limpio, fecha: fecha.map(PODate.claveDia), area: area)
            error = nil
            await cargar()
            return true
        } catch {
            if let m = app.mensaje(error) { self.error = m }
            return false
        }
    }

    @discardableResult
    func editar(_ t: Tarea, texto: String, fecha: Date?, area: String) async -> Bool {
        guard let app, let c = app.client, let id = t.serverId else { return false }
        let limpio = texto.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !limpio.isEmpty else { return false }
        do {
            try await c.editarTarea(id: id, texto: limpio, fecha: fecha.map(PODate.claveDia), area: area)
            error = nil
            await cargar()
            return true
        } catch {
            if let m = app.mensaje(error) { self.error = m }
            return false
        }
    }

    /// Marca o desmarca. Al marcar, la tarea pasa a «hechas» al instante y, si el servidor no lo acepta, se recarga.
    func alternar(_ t: Tarea) async {
        guard let app, let c = app.client else { return }
        let hacer = !(t.hecho ?? false)
        if hacer {
            pendientes.removeAll { $0.id == t.id }
            var copia = t
            copia.hecho = true
            hechas.insert(copia, at: 0)
        }
        do {
            try await c.marcarTarea(texto: t.texto, hecho: hacer)
            error = nil
        } catch {
            if let m = app.mensaje(error) { self.error = m }
        }
        await cargar()
    }

    @discardableResult
    func borrar(_ t: Tarea) async -> Bool {
        guard let app, let c = app.client, let id = t.serverId else { return false }
        do {
            try await c.borrarTarea(id: id)
            pendientes.removeAll { $0.id == t.id }
            error = nil
            await cargar()
            return true
        } catch {
            if let m = app.mensaje(error) { self.error = m }
            return false
        }
    }

    func limpiar() {
        pendientes = []
        hechas = []
        areas = [:]
        error = nil
        cargado = false
        filtroArea = nil
    }
}
