import Foundation
import Observation
import PersonalOSKit

/// Objetivos (con hitos) y hábitos del día. Escribir pide cuenta de administrador.
@Observable
@MainActor
final class ObjetivosModel {
    var objetivos: [ObjetivosMeta] = []
    var habitos: [ObjetivosHabito] = []
    var error: String?
    var cargando = false
    var cargado = false
    @ObservationIgnored weak var app: AppModel?

    var activos: [ObjetivosMeta] { objetivos.filter { $0.activo } }
    var cerrados: [ObjetivosMeta] { objetivos.filter { !$0.activo } }

    func cargar() async {
        guard let app, let c = app.client else { return }
        cargando = true
        defer { cargando = false }
        var fallo: String?
        do {
            objetivos = try await c.objetivosLista()
        } catch {
            if let m = app.mensaje(error) { fallo = m }
        }
        do {
            habitos = try await c.objetivosHabitos()
        } catch {
            if let m = app.mensaje(error) { fallo = fallo ?? m }
        }
        self.error = fallo
        if fallo == nil { cargado = true }
    }

    /// Ejecuta un cambio y recarga; devuelve si ha ido bien.
    private func cambiar(_ accion: (APIClient) async throws -> Void) async -> Bool {
        guard let app, let c = app.client else { return false }
        do {
            try await accion(c)
            error = nil
            await cargar()
            return true
        } catch {
            if let m = app.mensaje(error) { self.error = m }
            return false
        }
    }

    @discardableResult
    func crear(titulo: String, area: String, horizonte: String, fecha: Date?) async -> Bool {
        let t = titulo.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !t.isEmpty else { return false }
        return await cambiar { try await $0.objetivosCrear(titulo: t, area: area, horizonte: horizonte, fecha: fecha.map(PODate.claveDia)) }
    }

    @discardableResult
    func nuevoHito(_ objetivo: ObjetivosMeta, titulo: String) async -> Bool {
        let t = titulo.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !t.isEmpty else { return false }
        return await cambiar { try await $0.objetivosNuevoHito(objetivo: objetivo.id, titulo: t) }
    }

    func alternarHito(_ h: ObjetivosHito) async {
        _ = await cambiar { try await $0.objetivosAlternarHito(id: h.id) }
    }

    func cambiarEstado(_ o: ObjetivosMeta, a estado: String) async {
        _ = await cambiar { try await $0.objetivosCambiarEstado(id: o.id, estado: estado) }
    }

    @discardableResult
    func crearHabito(_ nombre: String) async -> Bool {
        let n = nombre.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !n.isEmpty else { return false }
        return await cambiar { try await $0.objetivosCrearHabito(nombre: n) }
    }

    func alternarHabito(_ h: ObjetivosHabito) async {
        _ = await cambiar { try await $0.objetivosAlternarHabito(id: h.id) }
    }
}
