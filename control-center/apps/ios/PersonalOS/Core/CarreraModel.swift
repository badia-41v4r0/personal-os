import Foundation
import Observation
import PersonalOSKit

/// La pantalla de Carrera: candidaturas y ofertas del radar. Escribir pide cuenta de administrador
/// (la pantalla desactiva los controles si no lo es y, si no, lo comprueba el servidor).
@Observable
@MainActor
final class CarreraModel {
    var candidaturas: [CarreraCandidatura] = []
    var ofertas: [CarreraOferta] = []
    var estados = ["interés", "aplicado", "entrevista", "oferta", "descartado"]
    var error: String?
    var cargando = false
    var cargado = false
    var ocupado = false
    @ObservationIgnored weak var app: AppModel?

    func cargar() async {
        guard let app, let c = app.client else { return }
        cargando = true
        defer { cargando = false }
        do {
            let r = try await c.carrera()
            candidaturas = r.candidaturas
            ofertas = r.ofertas ?? []
            if let e = r.estados, !e.isEmpty { estados = e }
            error = nil
            cargado = true
        } catch {
            if let m = app.mensaje(error) { self.error = m }
        }
    }

    /// Enlaces de las ofertas que ya se siguen, para no repetirlas.
    var enlacesSeguidos: Set<String> {
        Set(candidaturas.compactMap { $0.enlace }.filter { !$0.isEmpty })
    }

    @discardableResult
    func seguir(empresa: String, puesto: String, enlace: String = "", proximoPaso: String = "") async -> Bool {
        let e = empresa.trimmingCharacters(in: .whitespacesAndNewlines)
        let p = puesto.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !e.isEmpty, !p.isEmpty else { return false }
        return await escribir { try await $0.carreraSeguir(empresa: e, puesto: p, enlace: enlace, proximoPaso: proximoPaso) }
    }

    @discardableResult
    func cambiar(_ c: CarreraCandidatura, estado: String? = nil, proximoPaso: String? = nil, seguimiento: String? = nil) async -> Bool {
        await escribir { try await $0.carreraCambiar(id: c.id, estado: estado, proximoPaso: proximoPaso, seguimiento: seguimiento) }
    }

    @discardableResult
    func borrar(_ c: CarreraCandidatura) async -> Bool {
        await escribir { try await $0.carreraBorrar(id: c.id) }
    }

    private func escribir(_ accion: (APIClient) async throws -> Void) async -> Bool {
        guard let app, let c = app.client else { return false }
        ocupado = true
        defer { ocupado = false }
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

    func limpiar() {
        candidaturas = []
        ofertas = []
        error = nil
        cargado = false
    }
}
