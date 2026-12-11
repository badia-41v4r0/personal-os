import XCTest
@testable import PersonalOSKit

/// Tareas y Entrenamiento: los JSON son los que devuelven `/api/v1/tasks` y `/api/v1/gym/…` (backend/app/agenda.py,
/// gym.py, gym_plan.py y collectors/gym_coach.py), con datos de ejemplo.
final class AreasTests: XCTestCase {
    private func dec<T: Decodable>(_ json: String, _ t: T.Type = T.self) throws -> T {
        try JSONDecoder().decode(T.self, from: Data(json.utf8))
    }

    // MARK: Tareas

    private let tareasJSON = #"""
    {"pendientes":[
      {"id":4,"texto":"Pagar el seguro","fecha":"2026-12-08","area":"personal","hecho":false,"hecho_el":null,"atrasada":true},
      {"id":7,"texto":"Revisar la memoria","fecha":"2026-12-11","area":"estudios","hecho":false,"hecho_el":null,"atrasada":false},
      {"id":2,"texto":"Comprar pan","fecha":"2026-12-11","area":"personal","hecho":false,"hecho_el":null,"atrasada":false},
      {"id":9,"texto":"Preparar el viaje","fecha":"2026-12-20","area":"personal","hecho":false,"hecho_el":null,"atrasada":false},
      {"id":11,"texto":"Ordenar el cajón","fecha":null,"area":"personal","hecho":false,"hecho_el":null,"atrasada":false}],
     "hechas":[{"id":3,"texto":"Llamar al banco","fecha":null,"area":"personal","hecho":true,"hecho_el":"2026-12-10"}],
     "areas":{"personal":"🏠 Personal","estudios":"🎓 Estudios"},"fuente":"Jarvis/Tareas.md"}
    """#

    func testTareasConId() throws {
        let t: TareasResponse = try dec(tareasJSON)
        XCTAssertEqual(t.pendientes.count, 5)
        XCTAssertEqual(t.pendientes[0].serverId, 4)
        XCTAssertEqual(t.pendientes[0].id, "t4")
        XCTAssertEqual(t.hechas?.first?.hecho, true)
        XCTAssertEqual(t.areas?["estudios"], "🎓 Estudios")
        // Un servidor antiguo sin `id`: la tarea sigue decodificando.
        let v: [Tarea] = try dec(#"[{"texto":"A","fecha":null,"area":"personal","hecho":false}]"#)
        XCTAssertNil(v[0].serverId)
        XCTAssertEqual(v[0].id, "A||personal")
    }

    func testAgruparTareas() throws {
        let t: TareasResponse = try dec(tareasJSON)
        let g = AgrupadorTareas.agrupar(t.pendientes, hoy: "2026-12-11")
        XCTAssertEqual(g.map(\.clave), [.atrasadas, .hoy, .proximas, .sinFecha])
        XCTAssertEqual(g[1].tareas.map(\.texto), ["Comprar pan", "Revisar la memoria"])
        XCTAssertEqual(g[0].titulo, "Atrasadas")
        let estudios = AgrupadorTareas.agrupar(t.pendientes, hoy: "2026-12-11", area: "estudios")
        XCTAssertEqual(estudios.count, 1)
        XCTAssertEqual(estudios[0].clave, .hoy)
        XCTAssertTrue(AgrupadorTareas.agrupar([], hoy: "2026-12-11").isEmpty)
    }

    func testEditarYBorrarTarea() throws {
        let c = APIClient(baseURL: URL(string: "https://panel.example.test")!, token: "tok")
        let r = try c.makeRequest(.patch, "/api/v1/tasks/4", query: [], body: TareaEditarParaTest(texto: "Pagar", area: "personal", fecha: nil))
        XCTAssertEqual(r.httpMethod, "PATCH")
        XCTAssertEqual(r.url?.path, "/api/v1/tasks/4")
        let cuerpo = try JSONSerialization.jsonObject(with: r.httpBody ?? Data()) as? [String: Any]
        XCTAssertEqual(cuerpo?["texto"] as? String, "Pagar")
        XCTAssertNil(cuerpo?["fecha"])
    }

    private struct TareaEditarParaTest: Encodable {
        let texto: String
        let area: String
        let fecha: String?
    }

    // MARK: Entrenamiento

    private let resumenJSON = #"""
    {"hoy":"2026-10-20",
     "ultima":{"id":"2026-10-16-upper","fecha":"2026-10-16","nombre":"Upper","series":4,"volumen":1280.0,"duracion_min":null},
     "semana":{"sesiones":1,"previstas":5,"series":6,"volumen":1500.0,"desde":"2026-10-19"},
     "mes":{"sesiones":8,"series":40,"volumen":18000.5,"desde":"2026-10-01"},
     "mes_anterior":{"sesiones":0,"series":0,"volumen":0,"desde":"2026-09-01"},
     "ultimos_7":{"sesiones":3,"series":12,"volumen":4000},
     "records_recientes":[],"progresan":[],"estancados":[],
     "consistencia":{"semanas":[{"semana":"2026-10-12","hechas":5,"previstas":5}],"porcentaje":90,"media_semanal":4.5,"criterio":"Semanas con todas las sesiones previstas"},
     "siguiente":{"fecha":"2026-10-20","dia":"Martes","nombre":"Push","origen":"rutina","estado":"recomendacion","nivel":"recomendacion",
       "ejercicios":[
         {"id":"press-de-banca-barra","nombre":"Press de Banca (Barra)","principales":["pecho"],"secundarios":["triceps"],"categoria":"compuesto","series":3,"rango":[6,10],"descanso_s":150,"metodo":"top_backoff",
          "objetivo":{"accion":"subir_peso","motivo":"Llegaste al tope del rango con 60 kg","evidencia":["60×10"],"precaucion":null,
                      "top":{"peso":62.5,"reps":6,"rir":0},
                      "backoffs":[{"peso":57.5,"reps":"6–10","rir":"1–2"},{"peso":57.5,"reps":"6–10","rir":"1–2"}],
                      "series_objetivo":[{"peso":62.5,"reps":6,"rir":0},{"peso":57.5,"reps":"6–10","rir":"1–2"},{"peso":57.5,"reps":"6–10","rir":"1–2"}]},
          "ultimo":{"fecha":"2026-10-13","top":{"peso":60,"reps":9,"calentamiento":false},"series":["60×9","55×9"]},"mejor":null,"opcional":false},
         {"id":"fondos","nombre":"Fondos","principales":["triceps"],"secundarios":[],"series":2,"rango":[8,12],"descanso_s":90,
          "objetivo":{"accion":"mantener","motivo":"Sin datos","top":null,"backoffs":[]},"ultimo":null,"opcional":true}],
       "duracion_estimada_min":55,"duracion_criterio":"series × (30 s + descanso)","objetivo":"Progresar en el top set","justificacion":"Toca Push.","molestias":[],"huella":"abc123"},
     "planificada":null,"decisiones_pendientes":1,
     "semanas":[{"semana":"2026-10-05","sesiones":5,"series":22,"volumen":8200.5},{"semana":"2026-10-12","sesiones":5,"series":24,"volumen":9000}],
     "musculos_7d":{"pecho":6.0},"rutina":{"id":"r-1","nombre":"Torso y pierna","version":2}}
    """#

    func testResumenGym() throws {
        let r: GymResumen = try dec(resumenJSON)
        XCTAssertEqual(r.semana?.sesiones, 1)
        XCTAssertEqual(r.semana?.previstas, 5)
        XCTAssertEqual(r.semanas?.count, 2)
        XCTAssertEqual(r.rutina?.nombre, "Torso y pierna")
        XCTAssertEqual(r.consistencia?.porcentaje, 90)
        XCTAssertNil(r.planificada)
        let s = try XCTUnwrap(r.sesionDeHoy)
        XCTAssertEqual(s.nombre, "Push")
        XCTAssertEqual(s.lista.count, 2)
        XCTAssertEqual(s.duracionEstimadaMin, 55)
        let banca = s.lista[0]
        XCTAssertEqual(banca.numSeries, 3)
        XCTAssertEqual(banca.descansoSegundos, 150)
        XCTAssertEqual(banca.seriesTexto, "3 × 6–10")
        XCTAssertEqual(banca.seriesObjetivo.count, 3)
        XCTAssertEqual(banca.seriesObjetivo[0].peso, 62.5)
        XCTAssertEqual(banca.seriesObjetivo[0].repsNumero, 6)
        XCTAssertEqual(banca.seriesObjetivo[1].repsTexto, "6–10")
        XCTAssertNil(banca.seriesObjetivo[1].repsNumero)
        XCTAssertEqual(banca.ultimo?.series?.first, "60×9")
        XCTAssertEqual(s.lista[1].opcional, true)
        // Sin series_objetivo: el top set y los back-offs.
        XCTAssertTrue(s.lista[1].seriesObjetivo.isEmpty)
    }

    func testPlanAceptado() throws {
        let p: GymSesionPlan = try dec(#"""
        {"id":"7d1c0f0e-0000-4000-8000-000000000001","fecha":"2026-10-20","nombre":"Push","estado":"aceptada","version":1,"workout_id":null,
         "link_mode":"none","origen_fecha":null,"rutina_id":null,"rutina_version":null,"creada_por":"ana",
         "creada":"2026-10-19T08:00:00Z","actualizada":"2026-10-19T08:00:00Z",
         "ejercicios":[{"id":"fondos","nombre":"Fondos","series":3,"rango":[8,12],"descanso_s":90,
                        "objetivo":{"top":{"peso":null,"reps":8,"rir":0},"backoffs":[{"peso":null,"reps":"8–12","rir":"1–2"}]}}],
         "justificacion":"","motivo_version":"Recomendación aceptada"}
        """#)
        XCTAssertFalse(p.hecha)
        XCTAssertEqual(p.lista[0].seriesObjetivo.count, 2)
        XCTAssertNil(p.lista[0].seriesObjetivo[0].peso)
        let hecha: GymSesionPlan = try dec(#"{"id":"x","fecha":"2026-10-20","nombre":"Push","estado":"hecha","workout_id":"2026-10-20-push","ejercicios":[]}"#)
        XCTAssertTrue(hecha.hecha)
    }

    func testHistorialYDetalle() throws {
        let l: [GymEntrenoResumen] = try dec(#"""
        [{"id":"2026-10-16-upper","fecha":"2026-10-16","nombre":"Upper","hevy":"","series":4,"volumen":1280.0,"ejercicios":2,
          "musculos":{"hombros":4.0},"fuente":"Gym.md:30","duracion_min":null,"planificada":null},
         {"id":"2026-10-13-push","fecha":"2026-10-13","nombre":"Push","hevy":"","series":6,"volumen":1830.0,"ejercicios":2,
          "musculos":{"pecho":3.0,"triceps":1.5},"fuente":"Gym.md:20","duracion_min":62.0,"planificada":"7d1c0f0e"}]
        """#)
        XCTAssertEqual(l.map(\.id), ["2026-10-16-upper", "2026-10-13-push"])
        XCTAssertEqual(l[1].duracionMin, 62)
        XCTAssertEqual(l[0].ejercicios, 2)
        let d: GymEntrenoDetalle = try dec(#"""
        {"id":"2026-10-13-push","fecha":"2026-10-13","nombre":"Push","hevy":"","series":6,"volumen":1830.0,"musculos":{"pecho":3.0},
         "fuente":"Gym.md:20","duracion_min":null,"planificada":null,
         "ejercicios":[
           {"id":"press-de-banca-barra","nombre":"Press de Banca (Barra)","volumen":1020.0,"efectivas":2,"notas":"","tipo":"compuesto","principales":["pecho"],"secundarios":["triceps"],"raw":"60×9, 55×9",
            "series":[{"peso":60.0,"reps":9,"calentamiento":false,"fallo":false,"drop":false,"rpe":null,"e1rm":78.0,"rol":"top"},
                      {"peso":55.0,"reps":9,"calentamiento":false,"fallo":false,"drop":false,"rpe":8.5,"e1rm":71.5,"rol":"backoff"}]},
           {"id":"fondos","nombre":"Fondos","volumen":0.0,"efectivas":1,"notas":null,"tipo":"peso_corporal","principales":["triceps"],"secundarios":[],"raw":"PC×10",
            "series":[{"peso":null,"reps":10,"calentamiento":false,"fallo":true,"drop":false,"rpe":null,"e1rm":null,"rol":"top"}]}],
         "hevy_traza":null,"plan":null,"comparacion":{"estado":"asociada","cumplimiento":83.5,"ejercicios":[],"anadidos":[]},
         "anterior":{"id":"2026-10-06-push","fecha":"2026-10-06","nombre":"Push","ejercicios":2},
         "records":[{"fecha":"2026-10-13","sesion_id":"2026-10-13-push","ejercicio_id":"press-de-banca-barra","nombre":"Press de Banca (Barra)","tipo":"peso_max","valor":60,"detalle":"60 kg","nivel":"registrado"}]}
        """#)
        XCTAssertEqual(d.ejercicios?.count, 2)
        XCTAssertEqual(d.ejercicios?[0].series?[1].rpe, 8.5)
        XCTAssertNil(d.ejercicios?[1].series?[0].peso)
        XCTAssertEqual(d.ejercicios?[1].series?[0].fallo, true)
        XCTAssertEqual(d.comparacion?.cumplimiento, 83.5)
        XCTAssertEqual(d.records?.first?.detalle, "60 kg")
        // Sin plan: `comparacion` es null.
        let sin: GymEntrenoDetalle = try dec(#"{"id":"a","fecha":"2026-10-13","nombre":"Pull","comparacion":null,"plan":null,"ejercicios":[]}"#)
        XCTAssertNil(sin.comparacion)
    }

    func testRegistroPreviaYResultado() throws {
        let p: GymRegistroPrevia = try dec(#"{"sesion":"Push","ejercicios":[{"nombre":"Fondos","series":["PC×10","PC×8"]}],"avisos":["«Cardio» no tiene series: no se apunta"]}"#)
        XCTAssertEqual(p.ejercicios[0].series, ["PC×10", "PC×8"])
        XCTAssertEqual(p.avisos.count, 1)
        let r: GymRegistroResultado = try dec(#"{"ok":true,"sesion":"Push","ejercicios":2}"#)
        XCTAssertEqual(r.ejercicios, 2)
    }

    func testTextoDeRegistro() {
        let t = GymTextoRegistro.componer([
            .init(nombre: "Press de Banca (Barra)", series: [(60, 9), (55.5, 9)]),
            .init(nombre: "Fondos: lastre", series: [(nil, 10), (0, 8), (nil, 0)]),
            .init(nombre: "Sin hacer", series: []),
            .init(nombre: "  ", series: [(10, 10)]),
        ])
        XCTAssertEqual(t, """
        Press de Banca (Barra)
        Set 1: 60 kg x 9
        Set 2: 55.5 kg x 9

        Fondos lastre
        Set 1: 10
        Set 2: 8
        """)
        XCTAssertEqual(GymTextoRegistro.componer([]), "")
        XCTAssertEqual(GymTextoRegistro.limpiarNombre("Remo # 1:\n  barra"), "Remo 1 barra")
    }
}
