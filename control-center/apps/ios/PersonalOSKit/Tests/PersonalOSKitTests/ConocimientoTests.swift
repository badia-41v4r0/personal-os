import XCTest
@testable import PersonalOSKit

/// Conocimiento y Proyectos: los JSON son los de `/api/v1/memory/…`, `/api/v1/core/facts` y `/api/v1/projects`
/// (backend/app/vault.py, core/memory.py y projects.py), con datos de ejemplo.
final class ConocimientoTests: XCTestCase {
    private func dec<T: Decodable>(_ json: String, _ t: T.Type = T.self) throws -> T {
        try JSONDecoder().decode(T.self, from: Data(json.utf8))
    }

    func testArbol() throws {
        let a: ConocimientoArbol = try dec(#"""
        {"path":"","items":[{"name":"Jarvis","path":"Jarvis","dir":true,"size":4096,"mtime":1765400000.5},
        {"name":"Ideas.md","path":"Ideas.md","dir":false,"size":120,"mtime":1765400100.0}]}
        """#)
        XCTAssertEqual(a.items.count, 2)
        XCTAssertTrue(a.items[0].dir)
        XCTAssertEqual(a.items[1].titulo, "Ideas")
        XCTAssertEqual(a.items[0].titulo, "Jarvis")
    }

    func testArchivoYBusqueda() throws {
        let f: ConocimientoArchivo = try dec(#"""
        {"path":"Jarvis/Panel.md","content":"# Panel","sha":"abc123","mtime":1765400000.0,"editable":false,"note":"Lo genera un script."}
        """#)
        XCTAssertFalse(f.editable)
        XCTAssertEqual(f.sha, "abc123")
        let h: [ConocimientoHallazgo] = try dec(#"[{"path":"Ideas.md","name":"Ideas","snippet":"…una idea…","score":3,"mtime":1.0}]"#)
        XCTAssertEqual(h[0].id, "Ideas.md")
        let r: [ConocimientoRef] = try dec(#"[{"path":"Ideas.md","name":"Ideas","mtime":1765400100.0},{"path":"Otra.md","name":"Otra"}]"#)
        XCTAssertNil(r[1].mtime)
    }

    func testCabeceraYEnlaces() {
        let t = "---\ntitulo: Una nota\ntipo: idea\n---\n\n# Hola\nVer [[Otra nota#Parte|esta]] y [[Ideas]] y ![[foto.png]] y [[Ideas]]."
        let (meta, cuerpo) = ConocimientoTexto.separarCabecera(t)
        XCTAssertEqual(meta.count, 2)
        XCTAssertEqual(meta[0].0, "titulo")
        XCTAssertEqual(meta[0].1, "Una nota")
        XCTAssertTrue(cuerpo.hasPrefix("# Hola"))
        XCTAssertEqual(ConocimientoTexto.enlaces(cuerpo), ["Otra nota", "Ideas"])
        XCTAssertEqual(ConocimientoTexto.sinWikilinks("Ver [[A|esta]] y [[B]] y ![[f.png]]"), "Ver esta y B y [imagen: f.png]")
        let (m2, c2) = ConocimientoTexto.separarCabecera("Sin cabecera")
        XCTAssertTrue(m2.isEmpty)
        XCTAssertEqual(c2, "Sin cabecera")
    }

    func testHechos() throws {
        let hechos: [HechoSobreTi] = try dec(#"""
        [{"id":1,"subject":"usuario","predicate":"ciudad","value":{"v":"Valencia"},"valid_from":"2026-12-01T10:00:00Z","valid_to":null,"verification":"inferred","confidence":0.6},
         {"id":2,"subject":"usuario","predicate":"horario","value":{"desde":8,"hasta":15},"valid_from":"2026-12-01T10:00:00Z","valid_to":null,"verification":"confirmed","confidence":null}]
        """#)
        XCTAssertEqual(hechos[0].valorTexto, "Valencia")
        XCTAssertEqual(hechos[0].etiquetaDeOrigen, "Propuesto por un agente")
        XCTAssertTrue(hechos[1].valorTexto.contains("hasta"))
        XCTAssertNil(hechos[1].confidence)
    }

    // MARK: Proyectos

    func testProyectos() throws {
        let l: [ProyectoResumen] = try dec(#"""
        [{"nombre":"mi-app","area":"trabajo","modelo":"sonnet","minutos":30,"subagentes":true,
          "local":{"clonada":true,"rama_actual":"main","principal":"main","staging":true,"staging_por_delante":2,"staging_por_detras":0,
                   "ultimo_commit":{"hash":"a1b2c3d","author":"Ana","date":"2026-12-10T09:30:00+01:00","subject":"Arregla el login"}},
          "github":{"prs":[{"titulo":"Staging","url":"https://github.com/ejemplo/mi-app/pull/3","numero":3}],
                    "issues":[{"titulo":"Decidir el diseño","url":"https://github.com/ejemplo/mi-app/issues/4","numero":4,"etiquetas":["decision"]}],
                    "pr_staging":"https://github.com/ejemplo/mi-app/pull/3","error":null},
          "encargos":3,"encargos_pendientes":1},
         {"nombre":"otra","area":null,"modelo":null,"minutos":null,"subagentes":null,"local":{"clonada":false},
          "github":{"prs":[],"issues":[],"pr_staging":null,"error":"Falta la cuenta de GitHub"},"encargos":0,"encargos_pendientes":0}]
        """#)
        XCTAssertEqual(l.count, 2)
        XCTAssertEqual(l[0].local.stagingPorDelante, 2)
        XCTAssertEqual(l[0].github.issues[0].etiquetas, ["decision"])
        XCTAssertFalse(l[1].local.clonada)
        XCTAssertEqual(l[1].github.error, "Falta la cuenta de GitHub")
    }

    func testProyectoDetalle() throws {
        let d: ProyectoDetalle = try dec(#"""
        {"nombre":"mi-app","owner":"ejemplo","config":{"area":"trabajo","modelo":"sonnet","minutos":30,"subagentes":true},
         "local":{"clonada":true,"rama_actual":"main","principal":"main","staging":true,"staging_por_delante":2,"staging_por_detras":0,"ultimo_commit":null},
         "commits":{"main":[{"hash":"a1b2c3d","author":"Ana","date":"2026-12-10T09:30:00+01:00","subject":"Arregla el login"}],
                    "staging":[{"hash":"e4f5a6b","author":"Ana","date":"2026-12-11T08:00:00+01:00","subject":"Prueba"}]},
         "github":{"prs":[],"issues":[],"pr_staging":null,"error":null},
         "encargos":[{"id":"2026-12-10-login","estado":"en-curso","path":"Jarvis/Encargos/en-curso/2026-12-10-login.md",
                      "meta":{"tipo":"arreglo","repo":"mi-app"},"titulo":"Arreglar el login","resumen":"…","resultado":"","mtime":1765400000.0}]}
        """#)
        XCTAssertEqual(d.ramas, ["main", "staging"])
        XCTAssertEqual(d.area, "trabajo")
        XCTAssertEqual(d.minutos, "30")
        XCTAssertTrue(d.conSubagentes)
        XCTAssertEqual(d.encargos[0].tipo, "arreglo")
        XCTAssertEqual(d.encargos[0].etiquetaDeEstado, "en curso")
        XCTAssertNotNil(PODate.parse(d.commits["main"]?.first?.date))
    }
}
