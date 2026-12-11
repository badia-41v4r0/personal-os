import Foundation
import Observation
import PersonalOSKit

/// La portada de Conocimiento: la raíz de la vault, las notas recientes y la búsqueda.
@Observable
final class ConocimientoModel {
    var raiz: [ConocimientoEntrada] = []
    var recientes: [ConocimientoRef] = []
    /// nil = no se está mostrando una búsqueda.
    var hallazgos: [ConocimientoHallazgo]?
    var error: String?
    var errorDeBusqueda: String?
    var cargando = false
    var cargado = false
    var buscando = false

    @MainActor
    func cargar(_ app: AppModel) async {
        guard let c = app.client else { return }
        cargando = true
        defer { cargando = false }
        do {
            raiz = try await c.conocimientoArbol().items
            recientes = try await c.conocimientoRecientes()
            error = nil
            cargado = true
        } catch {
            if let m = app.mensaje(error) { self.error = m }
        }
    }

    @MainActor
    func buscar(_ app: AppModel, _ texto: String) async {
        guard let c = app.client else { return }
        let q = texto.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !q.isEmpty else { hallazgos = nil; errorDeBusqueda = nil; return }
        buscando = true
        defer { buscando = false }
        do {
            hallazgos = try await c.conocimientoBuscar(q)
            errorDeBusqueda = nil
        } catch {
            hallazgos = []
            if let m = app.mensaje(error) { errorDeBusqueda = m }
        }
    }

    func limpiarBusqueda() {
        hallazgos = nil
        errorDeBusqueda = nil
    }
}

/// Una nota abierta: su texto, quién enlaza a ella y la edición (guardar pide cuenta de administrador).
@Observable
final class ConocimientoNotaModel {
    var archivo: ConocimientoArchivo?
    var enlazan: [ConocimientoRef] = []
    var error: String?
    var errorDeEnlaces: String?
    var conflicto: String?
    var avisoDeEnlace: String?
    var editando = false
    var borrador = ""
    var guardando = false
    var cargando = false

    @MainActor
    func cargar(_ app: AppModel, _ ruta: String) async {
        guard let c = app.client else { return }
        cargando = true
        defer { cargando = false }
        conflicto = nil
        avisoDeEnlace = nil
        do {
            let a = try await c.conocimientoArchivo(ruta)
            archivo = a
            borrador = a.content
            editando = false
            error = nil
        } catch {
            archivo = nil
            if let m = app.mensaje(error) { self.error = m }
            return
        }
        do {
            enlazan = try await c.conocimientoEnlazan(ruta)
            errorDeEnlaces = nil
        } catch {
            enlazan = []
            if let m = app.mensaje(error) { errorDeEnlaces = m }
        }
    }

    var hayCambios: Bool { editando && archivo != nil && borrador != archivo?.content }

    @MainActor
    func guardar(_ app: AppModel) async {
        guard let c = app.client, let a = archivo else { return }
        guardando = true
        defer { guardando = false }
        conflicto = nil
        do {
            let r = try await c.conocimientoGuardar(path: a.path, contenido: borrador, baseSha: a.sha)
            archivo = ConocimientoArchivo(path: a.path, content: borrador, sha: r.sha, mtime: r.mtime, editable: a.editable, note: a.note)
            editando = false
        } catch {
            if let m = app.mensaje(error) { conflicto = m }
        }
    }

    func cancelarEdicion() {
        editando = false
        borrador = archivo?.content ?? ""
        conflicto = nil
    }

    /// La ruta de la nota a la que apunta un `[[enlace]]`, o nil (y un aviso) si no existe.
    @MainActor
    func resolver(_ app: AppModel, nombre: String, desde: String) async -> String? {
        guard let c = app.client else { return nil }
        do {
            let r = try await c.conocimientoResolver(nombre: nombre, desde: desde)
            avisoDeEnlace = nil
            return r
        } catch {
            if let m = app.mensaje(error) { avisoDeEnlace = "No existe la nota «\(nombre)» (\(m))" }
            return nil
        }
    }
}

/// «Qué sé de ti»: los hechos vigentes. Confirmar y descartar piden cuenta de administrador.
@Observable
final class ConocimientoHechosModel {
    var hechos: [HechoSobreTi] = []
    var error: String?
    var cargando = false
    var cargado = false

    @MainActor
    func cargar(_ app: AppModel) async {
        guard let c = app.client else { return }
        cargando = true
        defer { cargando = false }
        do {
            hechos = try await c.hechosSobreTi()
            error = nil
            cargado = true
        } catch {
            if let m = app.mensaje(error) { self.error = m }
        }
    }

    var porConfirmar: [HechoSobreTi] { hechos.filter { $0.verification == "inferred" } }
    var resto: [HechoSobreTi] { hechos.filter { $0.verification != "inferred" } }

    @MainActor
    func confirmar(_ app: AppModel, _ h: HechoSobreTi) async {
        guard let c = app.client else { return }
        do {
            try await c.hechoConfirmar(id: h.id)
            error = nil
        } catch {
            if let m = app.mensaje(error) { self.error = m }
        }
        await cargar(app)
    }

    @MainActor
    func descartar(_ app: AppModel, _ h: HechoSobreTi) async {
        guard let c = app.client else { return }
        do {
            try await c.hechoDescartar(id: h.id)
            error = nil
        } catch {
            if let m = app.mensaje(error) { self.error = m }
        }
        await cargar(app)
    }
}
