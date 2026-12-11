import Foundation
import Observation
import PersonalOSKit

/// La pantalla de Finanzas: el mes, los movimientos, el presupuesto y las cuentas de ahorro.
/// Cada parte guarda su propio error para que, si una falla, las demás se sigan viendo.
/// Escribir pide cuenta de administrador: la pantalla desactiva los controles si no lo es.
@Observable
@MainActor
final class FinanzasModel {
    var resumen: FinanzasResumen?
    var cuentas: [FinanzasCuenta] = []
    var pendientes: [FinanzasAsiento] = []
    var movimientos: [FinanzasAsiento] = []
    var anual: FinanzasAnual?
    var analisis: FinanzasAnalisis?
    var plan: [FinanzasPlanFila] = []
    var ahorro: FinanzasAhorro?
    /// Un error por parte: «resumen», «movimientos», «anual», «analisis», «plan», «ahorro».
    var errores: [String: String] = [:]
    var errorAccion: String?
    var cargando = false
    var cargado = false
    var ocupado = false
    var analisisPedido = false
    @ObservationIgnored weak var app: AppModel?

    func cargar() async {
        guard let app, let c = app.client else { return }
        cargando = true
        defer { cargando = false }
        if let r = await intentar("resumen", { try await c.finanzasResumen() }) { resumen = r }
        if let r = await intentar("cuentas", { try await c.finanzasCuentas() }) { cuentas = r }
        if let r = await intentar("movimientos", { try await c.finanzasMovimientos(limite: 50) }) { movimientos = r }
        if let r = await intentar("movimientos", { try await c.finanzasMovimientos(limite: 200, estado: "pending") }) { pendientes = r }
        if let r = await intentar("anual", { try await c.finanzasAnual() }) { anual = r }
        if let r = await intentar("analisis", { try await c.finanzasAnalisis() }) {
            if r.texto != analisis?.texto || r.fecha != analisis?.fecha { analisisPedido = false }
            analisis = r
        }
        if let r = await intentar("plan", { try await c.finanzasPlan() }) { plan = r }
        if let r = await intentar("ahorro", { try await c.finanzasAhorro() }) { ahorro = r }
        cargado = true
    }

    private func intentar<T>(_ clave: String, _ operacion: () async throws -> T) async -> T? {
        do {
            let r = try await operacion()
            errores[clave] = nil
            return r
        } catch {
            if let m = app?.mensaje(error) { errores[clave] = m }
            return nil
        }
    }

    // MARK: Lo que se ve

    /// Cuentas a las que se puede mandar un movimiento por revisar.
    var destinos: [FinanzasCuenta] { cuentas.filter(FinanzasNombre.esDestino) }

    var descuadres: [FinanzasConciliacion] { (resumen?.conciliacion ?? []).filter { !$0.cuadra } }

    /// Mes en curso como «AAAA-MM».
    var mesActual: String { String(PODate.claveDia(Date()).prefix(7)) }

    // MARK: Cambios

    /// Ejecuta un cambio y, si sale bien, vuelve a leer todo.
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

    func categorizar(_ a: FinanzasAsiento, en cuenta: String, recordar: Bool) async {
        await accion { try await $0.finanzasCategorizar(id: a.id, cuenta: cuenta, recordar: recordar) }
    }

    func revertir(_ a: FinanzasAsiento) async {
        await accion { try await $0.finanzasRevertir(id: a.id) }
    }

    /// Guarda los límites cambiados. `importe` 0 o vacío no se manda: el servidor solo acepta límites mayores que 0.
    @discardableResult
    func fijarPresupuestos(_ cambios: [(cuenta: String, importe: Double)]) async -> Bool {
        let mes = mesActual
        return await accion { c in
            for x in cambios where x.importe > 0 {
                try await c.finanzasFijarPresupuesto(cuenta: x.cuenta, mes: mes, importe: x.importe)
            }
        }
    }

    @discardableResult
    func valorar(_ cuenta: String, valor: Double) async -> Bool {
        await accion { try await $0.finanzasValorar(cuenta: cuenta, valor: valor) }
    }

    /// Crea una cuenta de ahorro (`tipo` «asset») o una categoría («expense»/«income»).
    @discardableResult
    func crearCuenta(nombre: String, tipo: String) async -> Bool {
        let limpio = nombre.trimmingCharacters(in: .whitespacesAndNewlines).lowercased()
        guard !limpio.isEmpty else { return false }
        let prefijo = tipo + ":"
        let completo = limpio.hasPrefix(prefijo) ? limpio : prefijo + limpio
        return await accion { try await $0.finanzasCrearCuenta(nombre: completo, tipo: tipo) }
    }

    func pedirAnalisis() async {
        guard let app, let c = app.client else { return }
        analisisPedido = true
        do {
            try await c.finanzasPedirAnalisis()
            errorAccion = nil
        } catch {
            analisisPedido = false
            if let m = app.mensaje(error) { errorAccion = m }
        }
    }
}
