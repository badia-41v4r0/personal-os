import XCTest
@testable import PersonalOSKit

/// Salud, Objetivos y Estilo de vida: JSON como los de `backend/app/modules/personal.py`, con datos de ejemplo.
final class SaludObjetivosEstiloTests: XCTestCase {
    private func dec<T: Decodable>(_ json: String, _ t: T.Type = T.self) throws -> T {
        try JSONDecoder().decode(T.self, from: Data(json.utf8))
    }

    func testSalud() throws {
        let r: SaludResumen = try dec(#"""
        {"series":{"peso":[{"dia":"2026-12-01","valor":80.5},{"dia":"2026-12-08","valor":79.9}],"sueño":[{"dia":"2026-12-09","valor":7}]},
         "ultimas":[{"id":3,"dia":"2026-12-09","metrica":"sueño","valor":7,"nota":""},{"id":2,"dia":"2026-12-08","metrica":"peso","valor":79.9,"nota":"en ayunas"}]}
        """#)
        let l = r.listaSeries
        XCTAssertEqual(l.map(\.metrica), ["sueño", "peso"])
        XCTAssertNil(l[0].variacion)
        XCTAssertEqual(l[1].variacion ?? 0, -0.6, accuracy: 0.0001)
        XCTAssertEqual(r.ultimas[1].nota, "en ayunas")
    }

    func testMetricas() {
        XCTAssertEqual(SaludMetricas.normalizar("  Peso "), "peso")
        XCTAssertEqual(SaludMetricas.normalizar("Frecuencia cardíaca"), "frecuencia cardíaca")
        XCTAssertNil(SaludMetricas.normalizar("peso2"))
        XCTAssertNil(SaludMetricas.normalizar("   "))
    }

    func testObjetivos() throws {
        let g: [ObjetivosMeta] = try dec(#"""
        [{"id":1,"titulo":"Correr 10 km","area":"fitness","horizonte":"medio","estado":"active","fecha":"2027-03-01","porque":"",
          "progreso":50,"hitos":[{"id":1,"titulo":"5 km","hecho":true},{"id":2,"titulo":"8 km","hecho":false}]},
         {"id":2,"titulo":"Leer más","area":"personal","horizonte":"corto","estado":"done","fecha":null,"porque":"","progreso":null,"hitos":[]}]
        """#)
        XCTAssertEqual(g[0].progreso, 50)
        XCTAssertTrue(g[0].activo)
        XCTAssertNil(g[1].progreso)
        XCTAssertEqual(ObjetivosTexto.estado(g[1].estado), "Conseguido")
        let h: [ObjetivosHabito] = try dec(#"[{"id":1,"nombre":"Meditar","hoy":true,"racha":3,"semana":[false,false,false,false,true,true,true]}]"#)
        XCTAssertEqual(h[0].racha, 3)
        XCTAssertEqual(h[0].semana.count, 7)
    }

    func testEstilo() throws {
        let l: [EstiloElemento] = try dec(#"""
        [{"id":1,"tipo":"viaje","titulo":"Lisboa","dia":"2027-02-10","nota":""},
         {"id":2,"tipo":"suscripcion","titulo":"Música","dia":null,"nota":""},
         {"id":3,"tipo":"viaje","titulo":"Roma","dia":null,"nota":""},
         {"id":4,"tipo":"raro","titulo":"Otra cosa","dia":null,"nota":""}]
        """#)
        let g = EstiloTipos.agrupar(l)
        XCTAssertEqual(g.map(\.tipo), ["viaje", "suscripcion", "otros"])
        XCTAssertEqual(g[0].elementos.count, 2)
    }
}
