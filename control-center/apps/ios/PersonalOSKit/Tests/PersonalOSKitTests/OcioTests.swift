import XCTest
@testable import PersonalOSKit

/// Ocio: los JSON son los de `/api/v1/me/ocio` (backend/app/modules/ocio.py), con datos de ejemplo.
final class OcioTests: XCTestCase {
    private func dec<T: Decodable>(_ json: String, _ t: T.Type = T.self) throws -> T {
        try JSONDecoder().decode(T.self, from: Data(json.utf8))
    }

    private let json = #"""
    {"tmdb":true,"items":[
     {"id":1,"tipo":"serie","tmdb_id":100,"titulo":"Serie de prueba","titulo_original":"Test Show","anio":2020,"sinopsis":"Algo pasa.","generos":["Drama"],
      "duracion":45,"temporadas":2,"capitulos":16,"capitulos_por_temporada":[8,8],"emision":"Returning Series","poster":"p1.jpg","nota_tmdb":8.1,
      "plataformas":["Plataforma"],"estado":"viendo","valoracion":null,"temporada":1,"capitulo":8,"empezada":"2026-12-01","terminada":null,"nota":"","actualizado":null},
     {"id":2,"tipo":"pelicula","tmdb_id":200,"titulo":"Peli de prueba","titulo_original":"Test Movie","anio":2019,"sinopsis":"","generos":[],
      "duracion":110,"temporadas":null,"capitulos":null,"capitulos_por_temporada":[],"emision":"","poster":"","nota_tmdb":null,
      "plataformas":[],"estado":"vista","valoracion":9,"temporada":null,"capitulo":null,"empezada":null,"terminada":"2026-12-03","nota":"Buena","actualizado":null},
     {"id":3,"tipo":"pelicula","tmdb_id":null,"titulo":"A mano","titulo_original":"","anio":null,"sinopsis":"","generos":[],
      "duracion":null,"temporadas":null,"capitulos":null,"capitulos_por_temporada":[],"emision":"","poster":"","nota_tmdb":null,
      "plataformas":[],"estado":"pendiente","valoracion":null,"temporada":null,"capitulo":null,"empezada":null,"terminada":null,"nota":"","actualizado":null}]}
    """#

    func testListaYSiguienteCapitulo() throws {
        let l: OcioLista = try dec(json)
        XCTAssertTrue(l.tmdb)
        XCTAssertEqual(l.items.count, 3)
        XCTAssertEqual(l.items[0].progreso, "T1 · E8")
        // Se acaba la temporada 1: pasa a la 2.
        XCTAssertEqual(l.items[0].siguiente.temporada, 2)
        XCTAssertEqual(l.items[0].siguiente.capitulo, 1)
        XCTAssertNil(l.items[1].progreso)
    }

    func testFiltros() throws {
        let l: OcioLista = try dec(json)
        XCTAssertEqual(OcioFiltros.visibles(l.items, estado: nil, tipo: nil).map(\.id), [1, 3, 2])
        XCTAssertEqual(OcioFiltros.visibles(l.items, estado: nil, tipo: "pelicula").map(\.id), [3, 2])
        XCTAssertEqual(OcioFiltros.visibles(l.items, estado: .vista, tipo: nil).map(\.id), [2])
    }

    func testBusquedaYCambios() throws {
        let r: [OcioResultado] = try dec(#"[{"tmdb_id":5,"tipo":"serie","titulo":"X","titulo_original":"X","anio":2021,"poster":"","sinopsis":"s"}]"#)
        XCTAssertEqual(r[0].id, "serie-5")
        let c = APIClient(baseURL: URL(string: "https://panel.example.test")!, token: "tok")
        let q = try c.makeRequest(.patch, "/api/v1/me/ocio/1", query: [], body: OcioCambios(valoracion: nil, nota: "ok"))
        let cuerpo = try JSONSerialization.jsonObject(with: q.httpBody ?? Data()) as? [String: Any]
        XCTAssertTrue(cuerpo?["valoracion"] is NSNull)
        XCTAssertEqual(cuerpo?["nota"] as? String, "ok")
        let n = try c.makeRequest(.patch, "/api/v1/me/ocio/1", query: [], body: OcioCambios(temporada: 2, capitulo: 1))
        let c2 = try JSONSerialization.jsonObject(with: n.httpBody ?? Data()) as? [String: Any]
        XCTAssertNil(c2?["valoracion"])
        XCTAssertEqual(c2?["capitulo"] as? Int, 1)
    }
}
