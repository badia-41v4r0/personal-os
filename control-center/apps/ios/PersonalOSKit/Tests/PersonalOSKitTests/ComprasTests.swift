import XCTest
@testable import PersonalOSKit

/// Compras: los JSON son los de `/api/v1/me/compras` (backend/app/modules/compras.py), con datos de ejemplo.
final class ComprasTests: XCTestCase {
    private func dec<T: Decodable>(_ json: String, _ t: T.Type = T.self) throws -> T {
        try JSONDecoder().decode(T.self, from: Data(json.utf8))
    }

    private let json = #"""
    {"carpetas":[
      {"id":1,"padre_id":null,"nombre":"Ropa","icono":"👕","color":"azul","posicion":0,"nivel":0,"ruta":["Ropa"],"subcarpetas":1,"cosas":1,"pendientes":2,"sin_precio":1,"comprados":0,"total_pendiente":{"EUR":59.9}},
      {"id":2,"padre_id":1,"nombre":"Gym","icono":"","color":"","posicion":0,"nivel":1,"ruta":["Ropa","Gym"],"subcarpetas":0,"cosas":1,"pendientes":1,"sin_precio":1,"comprados":0,"total_pendiente":{}},
      {"id":3,"padre_id":null,"nombre":"Casa","icono":"","color":"","posicion":1,"nivel":0,"ruta":["Casa"],"subcarpetas":0,"cosas":0,"pendientes":0,"sin_precio":0,"comprados":0,"total_pendiente":{"EUR":10}}],
     "cosas":[
      {"id":10,"carpeta_id":1,"nombre":"Camiseta","enlace":"https://tienda.example.test/a","tienda":"tienda.example.test","precio":29.95,"moneda":"EUR","cantidad":2,"total":59.9,"variante":"M","imagen":"","prioridad":"normal","estado":"pendiente","comprado_el":null,"pagado":null,"nota":"","posicion":1,"creado":"2026-12-01T10:00:00","actualizado":null},
      {"id":11,"carpeta_id":2,"nombre":"Mallas","enlace":"","tienda":"","precio":null,"moneda":"EUR","cantidad":1,"total":null,"variante":"","imagen":"ab12.jpg","prioridad":"alta","estado":"pendiente","comprado_el":null,"pagado":null,"nota":"","posicion":0,"creado":null,"actualizado":null},
      {"id":12,"carpeta_id":1,"nombre":"Gorra","enlace":"","tienda":"","precio":15,"moneda":"EUR","cantidad":1,"total":15,"variante":"","imagen":"","prioridad":"baja","estado":"comprado","comprado_el":"2026-12-05","pagado":14.5,"nota":"","posicion":2,"creado":null,"actualizado":null}]}
    """#

    func testDecodificaYOrdena() throws {
        let d: ComprasDatos = try dec(json)
        XCTAssertEqual(d.carpetas.count, 3)
        XCTAssertEqual(d.carpetas[1].padreId, 1)
        XCTAssertEqual(d.cosas[0].total ?? 0, 59.9, accuracy: 0.001)
        let pend = ComprasLista.ordenar(d.cosas, estado: "pendiente", por: .prioridad)
        XCTAssertEqual(pend.map(\.id), [11, 10])
        XCTAssertEqual(ComprasLista.ordenar(d.cosas, estado: "pendiente", por: .baratas).map(\.id), [10, 11])
        XCTAssertEqual(ComprasLista.ordenar(d.cosas, estado: "pendiente", por: .caras).map(\.id), [10, 11])
        XCTAssertEqual(ComprasLista.ordenar(d.cosas, estado: "comprado", por: .recientes).map(\.id), [12])
    }

    func testArbol() throws {
        let d: ComprasDatos = try dec(json)
        XCTAssertEqual(ComprasLista.idsDentro(d.carpetas, de: 1), [1, 2])
        XCTAssertEqual(ComprasLista.destinos(d.carpetas, excluir: 1).map(\.id), [3])
        XCTAssertEqual(ComprasLista.totalGlobal(d.carpetas)["EUR"] ?? 0, 69.9, accuracy: 0.001)
    }

    func testCuerpoDeLaCosa() throws {
        let c = APIClient(baseURL: URL(string: "https://panel.example.test")!, token: "tok")
        var f = ComprasCosaForm(carpetaId: 1, nombre: "Camiseta", precio: nil)
        var r = try c.makeRequest(.patch, "/api/v1/me/compras/cosas/10", query: [], body: f)
        var cuerpo = try JSONSerialization.jsonObject(with: r.httpBody ?? Data()) as? [String: Any]
        XCTAssertEqual(cuerpo?["carpeta_id"] as? Int, 1)
        XCTAssertTrue(cuerpo?["precio"] is NSNull)
        XCTAssertNil(cuerpo?["estado"])
        XCTAssertNil(cuerpo?["pagado"])
        f.estado = "comprado"
        f.pagado = 12.5
        f.compradoEl = "2026-12-10"
        r = try c.makeRequest(.patch, "/api/v1/me/compras/cosas/10", query: [], body: f)
        cuerpo = try JSONSerialization.jsonObject(with: r.httpBody ?? Data()) as? [String: Any]
        XCTAssertEqual(cuerpo?["estado"] as? String, "comprado")
        XCTAssertEqual(cuerpo?["pagado"] as? Double, 12.5)
        XCTAssertEqual(cuerpo?["comprado_el"] as? String, "2026-12-10")
    }
}
