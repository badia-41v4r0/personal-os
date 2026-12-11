import XCTest
@testable import PersonalOSKit

/// Educación: los JSON son los de `/api/v1/education/…` y `/api/v1/me/education` (backend/app/modules/education.py
/// y personal.py), con datos de ejemplo.
final class EducacionTests: XCTestCase {
    private func dec<T: Decodable>(_ json: String, _ t: T.Type = T.self) throws -> T {
        try JSONDecoder().decode(T.self, from: Data(json.utf8))
    }

    func testResumen() throws {
        let r: EduResumen = try dec(#"""
        {"hoy":"2026-12-11",
         "asignaturas":[{"codigo":"ABC","nombre":"Asignatura de ejemplo","creditos":6,"nota_actual":"7,5","estado":"Vas bien","formula":"PEC 40% + examen 60%","minimos":"—",
           "semaforo":"ambar","siguiente":{"texto":"Asignatura de ejemplo: PEC 2","fecha":"2026-12-13","hora":"23:59","dias":2},
           "pendientes":2,"atrasadas":0,"bloques_hechos":4,"bloques_pasados":5,"bloques_futuros":6,"tarjetas_hoy":3},
          {"codigo":"XYZ","nombre":"Otra","creditos":null,"nota_actual":"","estado":"","formula":"","minimos":"","semaforo":"verde","siguiente":null,
           "pendientes":0,"atrasadas":0,"bloques_hechos":0,"bloques_pasados":0,"bloques_futuros":0,"tarjetas_hoy":0}],
         "progreso":{"avisos":1,"ejemplos_avisos":["Tarea: sin hueco"],"planificados_hasta_hoy":10,"hechos":8,"restantes":12,"capacidad":20,"margen":8,"fin":"2027-01-20","estado":"ok"},
         "carga":[{"semana":"2026-12-07","planificadas_h":12,"capacidad_h":20,"reales_h":null,"actual":true}],
         "tiempo":{"sesiones":4,"horas":7.5,"media_min":112,"plan_min":120,"por_asignatura":[]},
         "canvas_nuevos":2}
        """#)
        XCTAssertEqual(r.asignaturas?.count, 2)
        XCTAssertEqual(r.asignaturas?[0].siguiente?.dias, 2)
        XCTAssertNil(r.asignaturas?[1].creditos)
        XCTAssertEqual(r.progreso?.margen, 8)
        XCTAssertEqual(r.carga?.first?.actual, true)
        XCTAssertEqual(r.canvasNuevos, 2)
    }

    func testHoyYPlan() throws {
        let h: EduHoy = try dec(#"""
        {"entregas":[{"fecha":"2026-12-13","hora":"23:59","texto":"ABC: PEC 2","hecho":false,"clave":"entrega|2026-12-13|ABC: PEC 2","atrasada":false}],
         "bloques_hoy":[{"texto":"ABC · Tema 3","clave":"estudio|2026-12-11|ABC · Tema 3","hecho":true}],
         "objetivos_semana":[{"texto":"Repasar el tema 2","clave":"objetivo|Repasar el tema 2"}],
         "tareas":[{"texto":"Imprimir apuntes","fecha":null,"atrasada":false,"hecho":false}],"notas":[]}
        """#)
        XCTAssertEqual(h.entregas?.first?.clave, "entrega|2026-12-13|ABC: PEC 2")
        XCTAssertEqual(h.bloquesHoy?.first?.hecho, true)
        XCTAssertNil(h.objetivosSemana?.first?.hecho)
        XCTAssertEqual(h.tareas?.count, 1)

        let p: EduPlan = try dec(#"""
        {"desde":"2026-12-11","dias":[{"dia":"2026-12-11",
          "bloques":[{"clave":"estudio|2026-12-11|ABC · Tema 3","slot":0,"hora":"10:30-12:30","texto":"ABC · Tema 3","asig":"ABC","hecho":false}],
          "entregas":[{"clave":"entrega|2026-12-13|ABC: PEC 2","texto":"ABC: PEC 2","hora":"23:59","asig":"ABC","hecha":false,"estado":"en_curso","dias":2}]}]}
        """#)
        XCTAssertEqual(p.dias.count, 1)
        XCTAssertEqual(p.dias[0].entregas?.first?.fecha, "2026-12-13")
        XCTAssertEqual(p.dias[0].entregas?.first?.estado, "en_curso")
    }

    func testCronometroCanvasYRepaso() throws {
        let t: EduTemporizador = try dec(#"{"activo":true,"id":5,"label":"ABC · Tema 3","asignatura":"ABC","desde":"2026-12-11T09:30:00.123456","segundos":90}"#)
        XCTAssertTrue(t.activo)
        XCTAssertNotNil(PODate.parse(t.desde))
        let t2: EduTemporizador = try dec(#"{"activo":false}"#)
        XCTAssertFalse(t2.activo)

        let c: [EduCambioCanvas] = try dec(#"[{"id":1,"cuando":"2026-12-10T08:00:00","tipo":"movido","titulo":"PEC 2","antes":"2026-12-12 23:59","ahora":"2026-12-13 23:59","visto":false}]"#)
        XCTAssertEqual(c[0].tipo, "movido")

        let s: EduRepasoStats = try dec(#"""
        {"total":40,"hoy":6,"nuevas":10,"racha_dias":3,"retencion":[{"asig":"ABC","acierto":80,"revisiones":25}],"por_asignatura":[{"asig":"ABC","tarjetas":40}]}
        """#)
        XCTAssertEqual(s.rachaDias, 3)
        XCTAssertEqual(s.retencion?.first?.acierto, 80)

        let tj: [EduTarjeta] = try dec(#"""
        [{"id":9,"asignatura":"ABC","tipo":"examen","frente":"¿Qué es X?","dorso":"Y","fuente":"manual","autor":"manual","vence":"2026-12-11","intervalo":1,"repeticiones":0,"fallos":0,"facilidad":2.5,"suspendida":false}]
        """#)
        XCTAssertEqual(tj[0].frente, "¿Qué es X?")
        let r: EduReprogramado = try dec(#"{"desde":"2026-12-11","avisos":[],"progreso":{}}"#)
        XCTAssertEqual(r.avisos?.count, 0)
    }
}
