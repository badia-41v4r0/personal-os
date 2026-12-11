import Foundation
import Observation
import PersonalOSKit

/// La pantalla de Compras: carpetas, cosas por comprar y los cambios (crear, editar, marcar como comprada, borrar).
/// Escribir pide cuenta de administrador: la pantalla desactiva los controles si no lo es.
@Observable
@MainActor
final class ComprasModel {
    var carpetas: [ComprasCarpeta] = []
    var cosas: [ComprasCosa] = []
    var error: String?
    var errorAccion: String?
    var cargando = false
    var cargado = false
    var ocupado = false
    @ObservationIgnored weak var app: AppModel?

    func cargar() async {
        guard let app, let c = app.client else { return }
        cargando = true
        defer { cargando = false }
        do {
            let d = try await c.comprasDatos()
            carpetas = d.carpetas
            cosas = d.cosas
            error = nil
            cargado = true
        } catch {
            if let m = app.mensaje(error) { self.error = m }
        }
    }

    var totalGlobal: [String: Double] { ComprasLista.totalGlobal(carpetas) }

    func carpeta(_ id: Int?) -> ComprasCarpeta? {
        guard let id else { return nil }
        return carpetas.first { $0.id == id }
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
    func guardarCarpeta(id: Int?, nombre: String, padreId: Int?, icono: String, color: String) async -> Bool {
        let limpio = nombre.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !limpio.isEmpty else { return false }
        return await accion { c in
            if let id {
                try await c.comprasEditarCarpeta(id: id, nombre: limpio, padreId: padreId, icono: icono, color: color)
            } else {
                try await c.comprasNuevaCarpeta(nombre: limpio, padreId: padreId, icono: icono, color: color)
            }
        }
    }

    @discardableResult
    func borrarCarpeta(_ id: Int, moverA: Int?, borrarTodo: Bool) async -> Bool {
        await accion { try await $0.comprasBorrarCarpeta(id: id, moverA: moverA, borrarTodo: borrarTodo) }
    }

    @discardableResult
    func guardarCosa(id: Int?, _ form: ComprasCosaForm) async -> Bool {
        await accion { c in
            if let id { try await c.comprasEditarCosa(id: id, form) } else { try await c.comprasNuevaCosa(form) }
        }
    }

    @discardableResult
    func cambiarEstado(_ cosa: ComprasCosa, a estado: String) async -> Bool {
        await accion { try await $0.comprasCambiarEstado(id: cosa.id, estado: estado) }
    }

    @discardableResult
    func borrarCosa(_ cosa: ComprasCosa) async -> Bool {
        await accion { try await $0.comprasBorrarCosa(id: cosa.id) }
    }

    /// Lo que publica la tienda de un enlace, para rellenar el formulario. nil si falla (el error queda en `errorAccion`).
    func leerEnlace(_ url: String) async -> ComprasEnlace? {
        guard let app, let c = app.client else { return nil }
        do {
            let r = try await c.comprasLeerEnlace(url)
            errorAccion = nil
            return r
        } catch {
            if let m = app.mensaje(error) { errorAccion = m }
            return nil
        }
    }

    func limpiar() {
        carpetas = []
        cosas = []
        error = nil
        errorAccion = nil
        cargado = false
    }
}

enum ComprasFormato {
    /// «29,95 €», «1.200 €» o «50 USD» según la moneda; sin decimales si es redondo.
    static func dinero(_ n: Double, moneda: String = "EUR") -> String {
        let f = NumberFormatter()
        f.locale = Locale(identifier: "es_ES")
        f.numberStyle = .currency
        f.currencyCode = moneda.uppercased()
        f.maximumFractionDigits = n.truncatingRemainder(dividingBy: 1) == 0 ? 0 : 2
        f.minimumFractionDigits = f.maximumFractionDigits
        return f.string(from: NSNumber(value: n)) ?? "\(n) \(moneda)"
    }

    /// «120 € + 40 USD» o vacío si no hay nada.
    static func totales(_ t: [String: Double]) -> String {
        t.keys.sorted().map { dinero(t[$0] ?? 0, moneda: $0) }.joined(separator: " + ")
    }
}
