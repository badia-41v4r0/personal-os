import XCTest
@testable import PersonalOSKit

/// Finanzas: los JSON son los de `/api/v1/finance/…` (backend/app/modules/finance.py), con datos de ejemplo.
final class FinanzasTests: XCTestCase {
    private func dec<T: Decodable>(_ json: String, _ t: T.Type = T.self) throws -> T {
        try JSONDecoder().decode(T.self, from: Data(json.utf8))
    }

    func testResumen() throws {
        let r: FinanzasResumen = try dec(#"""
        {"resumen":{"mes":"2026-12","ingresos":"1800.00","gastos":"642.35","ahorro":"1157.65","por_categoria":{"expense:comida":"210.10"}},
         "patrimonio":{"activos":"5200.00","pasivos":"0.00","patrimonio":"5200.00"},
         "presupuesto":[{"cuenta":"expense:comida","presupuesto":"300.00","gastado":"210.10","excedido":false}],
         "conciliadas":[{"name":"asset:banco","balance":"1234.50"}],
         "conciliacion":[{"id":1,"cuenta":"asset:banco","fecha":"2026-12-01","banco":"100.00","ledger":"90.00","diferencia":"-10.00","cuadra":false}],
         "por_revisar":3,"hay_datos":true}
        """#)
        XCTAssertEqual(r.resumen.gastos.valor, 642.35, accuracy: 0.001)
        XCTAssertEqual(r.resumen.porCategoria?["expense:comida"]?.valor ?? 0, 210.10, accuracy: 0.001)
        XCTAssertEqual(r.presupuesto.first?.excedido, false)
        XCTAssertEqual(r.conciliadas.first?.balance.valor ?? 0, 1234.5, accuracy: 0.001)
        XCTAssertEqual(r.conciliacion.first?.cuadra, false)
        XCTAssertEqual(r.porRevisar, 3)
        XCTAssertTrue(r.hayDatos)
    }

    func testImporteComoNumero() throws {
        let m: FinanzasLinea = try dec(#"{"cuenta":"asset:banco","importe":-12.5,"moneda":"EUR"}"#)
        XCTAssertEqual(m.importe.valor, -12.5, accuracy: 0.001)
    }

    func testAsientos() throws {
        let l: [FinanzasAsiento] = try dec(#"""
        [{"id":5,"fecha":"2026-12-09","descripcion":"Supermercado","estado":"posted","revierte":null,
          "lineas":[{"cuenta":"expense:comida","importe":"23.40","moneda":"EUR"},{"cuenta":"asset:banco","importe":"-23.40","moneda":"EUR"}]},
         {"id":6,"fecha":"2026-12-10","descripcion":"Pago raro","estado":"pending","revierte":null,
          "lineas":[{"cuenta":"expense:sin-categorizar","importe":"9.00","moneda":"EUR"},{"cuenta":"asset:banco","importe":"-9.00","moneda":"EUR"}]}]
        """#)
        XCTAssertEqual(l[0].lineaDeBanco?.cuenta, "asset:banco")
        XCTAssertEqual(l[0].lineaDeBanco?.importe.valor ?? 0, -23.4, accuracy: 0.001)
        XCTAssertTrue(l[0].confirmado)
        XCTAssertTrue(l[1].pendiente)
    }

    func testAnualYPlanYAhorro() throws {
        let a: FinanzasAnual = try dec(#"""
        {"año":"2026","meses":[{"mes":"2026-11","bizum_enviado":"10.00","bizum_recibido":"25.00","gastos":"500.00","ingresos":"1800.00"}],
         "categorias":{"comida":"210.00","ocio":"90.00"},"mayores_comercios":[],"restaurantes_y_ocio":{},"nota":"x"}
        """#)
        XCTAssertEqual(a.meses.first?.bizumNeto ?? 0, 15, accuracy: 0.001)
        XCTAssertEqual(a.categoriasOrdenadas.map(\.nombre), ["comida", "ocio"])
        let p: [FinanzasPlanFila] = try dec(#"[{"cuenta":"expense:comida","media":"200.00","presupuesto":null,"gastado":null},{"cuenta":"expense:ocio","media":"50.00","presupuesto":"60.00","gastado":"10.00"}]"#)
        XCTAssertNil(p[0].presupuesto)
        XCTAssertEqual(p[1].presupuesto?.valor ?? 0, 60, accuracy: 0.001)
        let s: FinanzasAhorro = try dec(#"{"cuentas":[{"cuenta":"asset:fondo","saldo":"100.00","valorada":null,"dudosa":true}],"patrimonio":null}"#)
        XCTAssertTrue(s.cuentas[0].dudosa)
        XCTAssertNil(s.patrimonio)
        let an: FinanzasAnalisis = try dec(#"{"texto":null,"fecha":null}"#)
        XCTAssertNil(an.texto)
    }

    func testNombresYDestinos() throws {
        XCTAssertEqual(FinanzasNombre.corto("expense:comida-fuera"), "Comida fuera")
        XCTAssertEqual(FinanzasNombre.corto("asset:revolut"), "Revolut")
        let cs: [FinanzasCuenta] = try dec(#"""
        [{"id":1,"name":"expense:comida","kind":"expense","balance":"1.00","currency":"EUR"},
         {"id":2,"name":"expense:sin-categorizar","kind":"expense","balance":"1.00","currency":"EUR"},
         {"id":3,"name":"asset:banco","kind":"asset","balance":"1.00","currency":"EUR"}]
        """#)
        XCTAssertEqual(cs.filter(FinanzasNombre.esDestino).map(\.id), [1])
    }

    func testPeticiones() throws {
        let c = APIClient(baseURL: URL(string: "https://panel.example.test")!, token: "tok")
        let r = try c.makeRequest(.get, "/api/v1/finance/entries", query: [URLQueryItem(name: "limit", value: "50")], body: nil)
        XCTAssertEqual(r.url?.absoluteString, "https://panel.example.test/api/v1/finance/entries?limit=50")
    }
}
