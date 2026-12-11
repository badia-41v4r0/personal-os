import XCTest
@testable import PersonalOSKit

final class ModelsTests: XCTestCase {
    private func dec<T: Decodable>(_ json: String, _ t: T.Type = T.self) throws -> T {
        try JSONDecoder().decode(T.self, from: Data(json.utf8))
    }

    func testInfo() throws {
        let i: ServerInfo = try dec(#"{"producto":"Personal OS","version":"0.1.5","api":1}"#)
        XCTAssertEqual(i.producto, "Personal OS")
        XCTAssertEqual(i.api, 1)
    }

    func testPairing() throws {
        let p: PairingResult = try dec(#"""
        {"token":"abc","username":"ana","role":"admin","device_id":7,"expires_at":"2027-01-01T10:00:00.123456Z","must_change_password":false,"api":1}
        """#)
        XCTAssertEqual(p.deviceId, 7)
        XCTAssertEqual(p.token, "abc")
        XCTAssertFalse(p.mustChangePassword)
        XCTAssertNotNil(PODate.parse(p.expiresAt))
    }

    func testNotificacion() throws {
        let n: [Notificacion] = try dec(#"""
        [{"id":3,"ts":"2026-12-10T08:30:00.5Z","level":"action","title":"Entrega","body":"TFG","url":"/bandeja/","source":"sistema","read":false,"pushed":1}]
        """#)
        XCTAssertEqual(n.first?.id, 3)
        XCTAssertFalse(n[0].leida)
        let c: ContadorAvisos = try dec(#"{"unread":2,"por_decidir":3,"acciones":1,"solicitudes":2}"#)
        XCTAssertEqual(c.porDecidir, 3)
    }

    func testAccion() throws {
        let a: [Accion] = try dec(#"""
        [{"id":"a1","capability":"calendar.create","level":2,"status":"pending","actor":"agenda","actor_type":"agent",
          "reason":"Entrega","summary":"Crear evento","payload":{"titulo":"TFG","dia":"2026-12-12"},"hash":"\#(String(repeating: "a", count: 64))",
          "tainted":false,"result":null,"error":null,"created_at":"2026-12-10T08:00:00Z","expires_at":null,"decided_by":null,"reversible":true}]
        """#)
        XCTAssertTrue(a[0].pendiente)
        XCTAssertEqual(a[0].payload?["titulo"]?.stringValue, "TFG")
        XCTAssertEqual(a[0].hash?.count, 64)
    }

    func testConversacionDetalle() throws {
        let d: ConversacionDetalle = try dec(#"""
        {"conversacion":{"id":"c1","asistente":"jarvis","titulo":"Hola","estado":"active","creada":"2026-12-10T08:00:00Z","actividad":"2026-12-10T08:01:00Z","mensajes":null},
         "mensajes":[{"id":1,"rol":"user","texto":"Hola","run_id":"r1","ts":"2026-12-10T08:00:00Z","canal":"web"},
                     {"id":2,"rol":"tool","texto":"Read x","run_id":"r1","ts":"2026-12-10T08:00:01Z","canal":"web"},
                     {"id":3,"rol":"user","texto":"[Resultados]","run_id":null,"ts":"2026-12-10T08:00:02Z","canal":"encargo"}],
         "respuestas":[{"id":"r1","estado":"running","inicio":"2026-12-10T08:00:00Z","fin":null,"creada":"2026-12-10T08:00:00Z","error":""}]}
        """#)
        XCTAssertEqual(d.mensajes.count, 3)
        XCTAssertEqual(d.mensajes[2].canal, "encargo")
        XCTAssertTrue(d.ocupada)
    }

    func testEncargosYSubagentes() throws {
        let e: [Encargo] = try dec(#"""
        [{"id":"e1","asistente":"agenda","tarea":"Mira mi semana","estado":"terminado","resultado":"ok","run_id":"r","sesion_id":"s",
          "creada":"2026-12-10T08:00:00Z","terminada":"2026-12-10T08:01:00Z"}]
        """#)
        XCTAssertEqual(e[0].asistente, "agenda")
        let s: SubagentesResponse = try dec(#"{"chat_unico":true,"subagentes":[{"clave":"agenda","nombre":"Agenda","descripcion":"Calendario"}]}"#)
        XCTAssertEqual(s.subagentes.first?.clave, "agenda")
        XCTAssertEqual(s.chatUnico, true)
    }

    func testInstancia() throws {
        let i: Instancia = try dec(#"""
        {"nombre":"Ana","asistente":"Jarvis","idioma":"es","areas":{"personal":"🏠 Personal"},
         "modulos":[{"id":"educacion","nombre":"Educación","descripcion":"Uni","nucleo":false,"activo":true,"web":["/educacion/"],"integraciones":[],"config":[],"requiere":[]}],
         "onboarding":{"hecho":true,"apartados":{}},"chat_unico":true}
        """#)
        XCTAssertEqual(i.modulos.first?.rutaPrincipal, "/educacion/")
        XCTAssertEqual(i.chatUnico, true)
    }

    func testHomeLeniente() throws {
        let h: HomeResponse = try dec(#"""
        {"saludo":"Buenos días","nombre":"Ana","fecha":"2026-12-10","foco":["Entrega"],
         "agenda":[{"hora":"08:30","fin":"10:30","titulo":"Econometría","tipo":"evento"},{"hora":null,"fin":null,"titulo":"Estudiar","tipo":"estudio"}],
         "agenda_error":null,"gym":{"sesiones":3,"planificadas":4,"volumen":1.5,"por_dia":[]},
         "estudios":{"entregas_semana":2,"proxima":{"texto":"Práctica","fecha":"2026-12-12"}},
         "carrera":{"pipeline":{},"candidaturas":5,"ofertas_nuevas":2},"tareas":{"pendientes":4,"atrasadas":1},
         "preocupa":{"alertas":0,"avisos":3},"objetivos":null,"finanzas":{"ahorro":212.5,"gastos":"900.10","ingresos":1500},
         "checkin":{},"estado_general":null,
         "insights":[{"tipo":"aviso","titulo":"Entrega cerca","texto":"Práctica 3","fuente":"Notas","url":"/educacion/"}]}
        """#)
        XCTAssertEqual(h.agenda?.count, 2)
        XCTAssertEqual(h.estudios?.proxima?["texto"]?.stringValue, "Práctica")
        XCTAssertEqual(h.finanzas?.gastos?.doubleValue, 900.10)
        XCTAssertEqual(h.carrera?.ofertasNuevas, 2)
        let vacio: HomeResponse = try dec("{}")
        XCTAssertNil(vacio.agenda)
    }

    func testResumen() throws {
        let r: ResumenResponse = try dec(#"""
        {"generado":"2026-12-10T09:00","saludo":"Buenos días","nombre":"A","fecha":"2026-12-10",
         "agenda":{"proximos":[{"hora":"10:00","fin":"11:00","titulo":"Cita","tipo":"evento"}],"quedan":1,"error":null},
         "tareas":{"pendientes":2,"atrasadas":0,"foco":["a"]},"avisos":{"sin_leer":3,"por_decidir":1}}
        """#)
        XCTAssertEqual(r.avisos?.sinLeer, 3)
        XCTAssertEqual(r.agenda?.proximos?.first?.titulo, "Cita")
    }

    func testAgendaYTareas() throws {
        let a: AgendaResponse = try dec(#"""
        {"hoy":"2026-12-10","calendario":{"eventos":[{"id":"x","calendario":"Personal","titulo":"Dentista","lugar":"","dia":"2026-12-11","hasta":"2026-12-11","inicio":"10:00","fin":"11:00","de_jarvis":false},
        {"id":"y","calendario":"Personal","titulo":"Festivo","lugar":"","dia":"2026-12-12","hasta":"2026-12-12","inicio":null,"fin":null,"de_jarvis":false}],"error":null},"correo":{}}
        """#)
        XCTAssertEqual(a.calendario?.eventos?.count, 2)
        XCTAssertTrue(a.calendario!.eventos![1].todoElDia)
        let t: TareasResponse = try dec(#"""
        {"pendientes":[{"id":1,"texto":"Comprar","fecha":"2026-12-09","area":"personal","hecho":false,"hecho_el":null,"atrasada":true}],
         "hechas":[],"areas":{"personal":"Personal"},"fuente":"Jarvis/Tareas.md"}
        """#)
        XCTAssertEqual(t.pendientes[0].atrasada, true)
    }

    func testEventosEnVivo() throws {
        func ev(_ s: String) -> RealtimeEvent { RealtimeEvent.decode(Data(s.utf8))! }
        XCTAssertEqual(ev(#"{"id":0,"type":"session.delta","source":"stream","payload":{"session_id":"s","run_id":"r","text":"Ho"}}"#).live,
                       .texto(sessionId: "s", runId: "r", texto: "Ho"))
        XCTAssertEqual(ev(#"{"id":0,"type":"session.tool","payload":{"session_id":"s","run_id":"r","tool":"Read","input":"a.md"}}"#).live,
                       .herramienta(sessionId: "s", runId: "r", herramienta: "Read", entrada: "a.md"))
        XCTAssertEqual(ev(#"{"id":5,"ts":"2026-12-10T08:00:00Z","type":"run.finished","source":"backend","payload":{"run_id":"r","session_id":"s","status":"finished"}}"#).live,
                       .turno(.terminado, runId: "r", sessionId: "s"))
        XCTAssertEqual(ev(#"{"id":6,"type":"delegacion.changed","payload":{"id":"d","session_id":"s","estado":"terminado","asistente":"agenda"}}"#).live,
                       .encargo(id: "d", sessionId: "s", estado: "terminado", asistente: "agenda"))
        XCTAssertEqual(ev(#"{"id":7,"type":"notification.created","payload":{"id":9,"level":"info","title":"Hola","body":"B","url":"/bandeja/"}}"#).live,
                       .aviso(AvisoEnVivo(id: 9, level: "info", title: "Hola", body: "B", url: "/bandeja/")))
        XCTAssertEqual(ev(#"{"id":8,"type":"config.changed","payload":{}}"#).live, .configuracion)
        XCTAssertEqual(ev(#"{"type":"ping"}"#).type, "ping")
        XCTAssertNil(ev(#"{"type":"ping"}"#).id)
    }

    func testErrorFastAPI() {
        XCTAssertEqual(APIClient.mensajeDeError(Data(#"{"detail":"Código incorrecto o caducado"}"#.utf8), status: 401), "Código incorrecto o caducado")
        XCTAssertEqual(APIClient.mensajeDeError(Data(#"{"detail":[{"msg":"too short","loc":["body"]}]}"#.utf8), status: 422), "too short")
        XCTAssertEqual(APIClient.mensajeDeError(Data(), status: 404), "No se ha encontrado.")
    }
}
