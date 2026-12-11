import Foundation
import Observation
import PersonalOSKit

/// Salud: las medidas con su evolución y el registro de una nueva. Registrar pide cuenta de administrador.
@Observable
@MainActor
final class SaludModel {
    var series: [SaludSerie] = []
    var ultimas: [SaludRegistro] = []
    var error: String?
    var cargando = false
    var cargado = false
    @ObservationIgnored weak var app: AppModel?

    func cargar() async {
        guard let app, let c = app.client else { return }
        cargando = true
        defer { cargando = false }
        do {
            let r = try await c.saludResumen()
            series = r.listaSeries
            ultimas = r.ultimas
            error = nil
            cargado = true
        } catch {
            if let m = app.mensaje(error) { self.error = m }
        }
    }

    @discardableResult
    func registrar(metrica: String, valor: Double, dia: Date, nota: String) async -> Bool {
        guard let app, let c = app.client else { return false }
        do {
            try await c.saludRegistrar(metrica: metrica, valor: valor, dia: PODate.claveDia(dia), nota: nota)
            error = nil
            await cargar()
            return true
        } catch {
            if let m = app.mensaje(error) { self.error = m }
            return false
        }
    }
}
