import Foundation
import Observation
import PersonalOSKit

@Observable
@MainActor
final class InicioModel {
    var home: HomeResponse?
    var error: String?
    var cargando = false
    var ultimaCarga: Date?
    @ObservationIgnored weak var app: AppModel?

    func cargar() async {
        guard let app, let c = app.client else { return }
        cargando = true
        defer { cargando = false }
        do {
            home = try await c.home()
            ultimaCarga = Date()
            error = nil
        } catch {
            if let m = app.mensaje(error) { self.error = m }
        }
    }

    func limpiar() {
        home = nil
        error = nil
        ultimaCarga = nil
    }
}
