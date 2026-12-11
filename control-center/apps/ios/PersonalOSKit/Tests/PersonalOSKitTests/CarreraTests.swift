import XCTest
@testable import PersonalOSKit

/// Carrera: el JSON es el de `GET /api/v1/me/career` (backend/app/modules/personal.py), con datos de ejemplo.
final class CarreraTests: XCTestCase {
    private func dec<T: Decodable>(_ json: String, _ t: T.Type = T.self) throws -> T {
        try JSONDecoder().decode(T.self, from: Data(json.utf8))
    }

    func testResumen() throws {
        let r: CarreraResumen = try dec(#"""
        {"candidaturas":[
          {"id":3,"empresa":"Acme","puesto":"Analista","estado":"aplicado","enlace":"https://ejemplo.test/1","proximo_paso":"Esperar","follow_up":"2026-12-18"},
          {"id":4,"empresa":"Globex","puesto":"Desarrollador","estado":"interés","enlace":"","proximo_paso":"","follow_up":null}],
         "ofertas":[
          {"id":"abc123","titulo":"Analista de datos","empresa":"Acme","lugar":"Madrid","enlace":"https://ejemplo.test/o1","puntos":4,"visto":"2026-12-10","modalidad":"híbrido","externa":false,"fuente":"linkedin"},
          {"id":77,"titulo":"Desarrollador","empresa":null,"lugar":null,"enlace":"https://ejemplo.test/o2","puntos":"3","visto":"2026-12-09","modalidad":null,"externa":null,"fuente":"infojobs"}],
         "estados":["interés","aplicado","entrevista","oferta","descartado"],
         "estado_laboral":[]}
        """#)
        XCTAssertEqual(r.candidaturas.count, 2)
        XCTAssertEqual(r.candidaturas[0].followUp, "2026-12-18")
        XCTAssertNil(r.candidaturas[1].followUp)
        XCTAssertEqual(r.estados?.count, 5)
        let o = try XCTUnwrap(r.ofertas)
        XCTAssertEqual(o[0].puntosTexto, "4 pts")
        XCTAssertEqual(o[0].comoSolicitar, "solo en LinkedIn")
        XCTAssertEqual(o[1].id, "77")
        XCTAssertEqual(o[1].puntosTexto, "3 pts")
        XCTAssertEqual(o[1].comoSolicitar, "formulario en infojobs")
    }

    func testResumenSinOfertas() throws {
        let r: CarreraResumen = try dec(#"{"candidaturas":[]}"#)
        XCTAssertTrue(r.candidaturas.isEmpty)
        XCTAssertNil(r.ofertas)
    }
}
