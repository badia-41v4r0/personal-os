using System.Text.Json;
using PersonalOS.Core;
using Xunit;

namespace PersonalOS.Core.Tests;

public class ModelsTests
{
    private static T Dec<T>(string json) => JsonSerializer.Deserialize<T>(json, JsonOpts.Options)!;

    [Fact]
    public void Info()
    {
        var i = Dec<ServerInfo>("""{"producto":"Personal OS","version":"0.1.5","api":1}""");
        Assert.Equal("Personal OS", i.Producto);
        Assert.Equal(1, i.Api);
    }

    [Fact]
    public void Pairing()
    {
        var p = Dec<PairingResult>("""
            {"token":"abc","username":"ana","role":"admin","device_id":7,"expires_at":"2027-01-01T10:00:00.123456Z","must_change_password":false,"api":1}
            """);
        Assert.Equal(7, p.DeviceId);
        Assert.Equal("abc", p.Token);
        Assert.False(p.MustChangePassword);
        Assert.NotNull(PODate.Parse(p.ExpiresAt));
    }

    [Fact]
    public void Notificacion_y_contador()
    {
        var n = Dec<List<Notificacion>>("""
            [{"id":3,"ts":"2026-12-10T08:30:00.5Z","level":"action","title":"Entrega","body":"TFG","url":"/bandeja/","source":"sistema","read":false,"pushed":1}]
            """);
        Assert.Equal(3, n[0].Id);
        Assert.False(n[0].Leida);
        var c = Dec<ContadorAvisos>("""{"unread":2,"por_decidir":3,"acciones":1,"solicitudes":2}""");
        Assert.Equal(3, c.PorDecidir);
    }

    [Fact]
    public void Accion()
    {
        var hash = new string('a', 64);
        var a = Dec<List<Accion>>($$"""
            [{"id":"a1","capability":"calendar.create","level":2,"status":"pending","actor":"agenda","actor_type":"agent",
              "reason":"Entrega","summary":"Crear evento","payload":{"titulo":"TFG","dia":"2026-12-12"},"hash":"{{hash}}",
              "tainted":false,"result":null,"error":null,"created_at":"2026-12-10T08:00:00Z","expires_at":null,"decided_by":null,"reversible":true}]
            """);
        Assert.True(a[0].Pendiente);
        Assert.Equal("TFG", a[0].Payload?["titulo"]?.StringValue);
        Assert.Equal(64, a[0].Hash?.Length);
        Assert.Equal("dia: 2026-12-12 · titulo: TFG", a[0].Payload?.Resumen);
    }

    [Fact]
    public void ConversacionDetalle()
    {
        var d = Dec<ConversacionDetalle>("""
            {"conversacion":{"id":"c1","asistente":"jarvis","titulo":"Hola","estado":"active","creada":"2026-12-10T08:00:00Z","actividad":"2026-12-10T08:01:00Z","mensajes":null},
             "mensajes":[{"id":1,"rol":"user","texto":"Hola","run_id":"r1","ts":"2026-12-10T08:00:00Z","canal":"web"},
                         {"id":2,"rol":"tool","texto":"Read x","run_id":"r1","ts":"2026-12-10T08:00:01Z","canal":"web"},
                         {"id":3,"rol":"user","texto":"[Resultados]","run_id":null,"ts":"2026-12-10T08:00:02Z","canal":"encargo"}],
             "respuestas":[{"id":"r1","estado":"running","inicio":"2026-12-10T08:00:00Z","fin":null,"creada":"2026-12-10T08:00:00Z","error":""}]}
            """);
        Assert.Equal(3, d.Mensajes.Count);
        Assert.Equal("encargo", d.Mensajes[2].Canal);
        Assert.True(d.Ocupada);
        var filas = ChatLogic.Construir(d.Mensajes);
        Assert.Equal(new[] { ChatItemTipo.Usuario, ChatItemTipo.Herramientas, ChatItemTipo.ResultadosEncargo }, filas.Select(f => f.Tipo));
        Assert.Equal("pasos-2", filas[1].Id);
    }

    [Fact]
    public void Encargos_y_subagentes()
    {
        var e = Dec<List<Encargo>>("""
            [{"id":"e1","asistente":"agenda","tarea":"Mira mi semana","estado":"trabajando","resultado":null,"run_id":"r","sesion_id":"s",
              "creada":"2026-12-10T08:00:00Z","terminada":null}]
            """);
        Assert.Equal("agenda", e[0].Asistente);
        Assert.True(e[0].EnCurso);
        var s = Dec<SubagentesResponse>("""{"chat_unico":true,"subagentes":[{"clave":"agenda","nombre":"Agenda","descripcion":"Calendario"}]}""");
        Assert.Equal("agenda", s.Subagentes[0].Clave);
        Assert.True(s.ChatUnico);
    }

    [Fact]
    public void Instancia()
    {
        var i = Dec<Instancia>("""
            {"nombre":"Ana","asistente":"Jarvis","idioma":"es","areas":{"personal":"Personal"},
             "modulos":[{"id":"educacion","nombre":"Educación","descripcion":"Uni","nucleo":false,"activo":true,"web":["/educacion/"],"integraciones":[],"config":[],"requiere":[]}],
             "onboarding":{"hecho":true,"apartados":{}},"chat_unico":true}
            """);
        Assert.Equal("/educacion/", i.Modulos[0].RutaPrincipal);
        Assert.True(i.ChatUnico);
    }

    [Fact]
    public void Home_leniente()
    {
        var h = Dec<HomeResponse>("""
            {"saludo":"Buenos días","nombre":"Ana","fecha":"2026-12-10","foco":["Entrega"],
             "agenda":[{"hora":"08:30","fin":"10:30","titulo":"Econometría","tipo":"evento"},{"hora":null,"fin":null,"titulo":"Estudiar","tipo":"estudio"}],
             "agenda_error":null,"gym":{"sesiones":3,"planificadas":4,"volumen":1.5,"por_dia":[]},
             "estudios":{"entregas_semana":2,"proxima":{"texto":"Práctica","fecha":"2026-12-12"}},
             "carrera":{"pipeline":{},"candidaturas":5,"ofertas_nuevas":2},"tareas":{"pendientes":4,"atrasadas":1},
             "preocupa":{"alertas":0,"avisos":3},"objetivos":null,"finanzas":{"ahorro":212.5,"gastos":"900.10","ingresos":1500},
             "checkin":{},"estado_general":null,
             "insights":[{"tipo":"aviso","titulo":"Entrega cerca","texto":"Práctica 3","fuente":"Notas","url":"/educacion/"}]}
            """);
        Assert.Equal(2, h.Agenda!.Count);
        Assert.Equal("Práctica", h.Estudios?.Proxima?["texto"]?.StringValue);
        Assert.Equal(900.10, h.Finanzas?.Gastos?.DoubleValue);
        Assert.Equal(212.5, h.Finanzas?.Ahorro?.DoubleValue);
        Assert.Equal(2, h.Carrera?.OfertasNuevas);
        Assert.Null(Dec<HomeResponse>("{}").Agenda);
    }

    [Fact]
    public void Resumen()
    {
        var r = Dec<ResumenResponse>("""
            {"generado":"2026-12-10T09:00","saludo":"Buenos días","nombre":"A","fecha":"2026-12-10",
             "agenda":{"proximos":[{"hora":"10:00","fin":"11:00","titulo":"Cita","tipo":"evento"}],"quedan":1,"error":null},
             "tareas":{"pendientes":2,"atrasadas":0,"foco":["a"]},"avisos":{"sin_leer":3,"por_decidir":1}}
            """);
        Assert.Equal(3, r.Avisos?.SinLeer);
        Assert.Equal("Cita", r.Agenda?.Proximos?[0].Titulo);
    }

    [Fact]
    public void Agenda_y_tareas()
    {
        var a = Dec<AgendaResponse>("""
            {"hoy":"2026-12-10","calendario":{"eventos":[{"id":"x","calendario":"Personal","titulo":"Dentista","lugar":"","dia":"2026-12-11","hasta":"2026-12-11","inicio":"10:00","fin":"11:00","de_jarvis":false},
            {"id":"y","calendario":"Personal","titulo":"Festivo","lugar":"","dia":"2026-12-12","hasta":"2026-12-12","inicio":null,"fin":null,"de_jarvis":false}],"error":null},"correo":{}}
            """);
        Assert.Equal(2, a.Calendario?.Eventos?.Count);
        Assert.True(a.Calendario!.Eventos![1].TodoElDia);
        var t = Dec<TareasResponse>("""
            {"pendientes":[{"id":1,"texto":"Comprar","fecha":"2026-12-09","area":"personal","hecho":false,"hecho_el":null,"atrasada":true}],
             "hechas":[],"areas":{"personal":"Personal"},"fuente":"Jarvis/Tareas.md"}
            """);
        Assert.True(t.Pendientes[0].Atrasada);
    }

    [Fact]
    public void Eventos_en_vivo()
    {
        static RealtimeEvent Ev(string s) => RealtimeEvent.Decode(s)!;
        Assert.Equal(new LiveEvent.Texto("s", "r", "Ho"),
            Ev("""{"id":0,"type":"session.delta","source":"stream","payload":{"session_id":"s","run_id":"r","text":"Ho"}}""").Live());
        Assert.Equal(new LiveEvent.Herramienta("s", "r", "Read", "a.md"),
            Ev("""{"id":0,"type":"session.tool","payload":{"session_id":"s","run_id":"r","tool":"Read","input":"a.md"}}""").Live());
        Assert.Equal(new LiveEvent.Turno(EstadoTurno.Terminado, "r", "s"),
            Ev("""{"id":5,"ts":"2026-12-10T08:00:00Z","type":"run.finished","source":"backend","payload":{"run_id":"r","session_id":"s","status":"finished"}}""").Live());
        Assert.Equal(new LiveEvent.Encargo("d", "s", "hecha", "agenda"),
            Ev("""{"id":6,"type":"delegacion.changed","payload":{"id":"d","session_id":"s","estado":"hecha","asistente":"agenda"}}""").Live());
        Assert.Equal(new LiveEvent.Aviso(new AvisoEnVivo(9, "info", "Hola", "B", "/bandeja/")),
            Ev("""{"id":7,"type":"notification.created","payload":{"id":9,"level":"info","title":"Hola","body":"B","url":"/bandeja/"}}""").Live());
        Assert.IsType<LiveEvent.Configuracion>(Ev("""{"id":8,"type":"config.changed","payload":{}}""").Live());
        var ping = Ev("""{"type":"ping"}""");
        Assert.Equal("ping", ping.Type);
        Assert.Null(ping.Id);
        Assert.Null(RealtimeEvent.Decode("no es json"));
    }

    [Fact]
    public void Error_fastapi()
    {
        static byte[] B(string s) => System.Text.Encoding.UTF8.GetBytes(s);
        Assert.Equal("Código incorrecto o caducado", ApiClient.MensajeDeError(B("""{"detail":"Código incorrecto o caducado"}"""), 401));
        Assert.Equal("too short", ApiClient.MensajeDeError(B("""{"detail":[{"msg":"too short","loc":["body"]}]}"""), 422));
        Assert.Equal("No se ha encontrado.", ApiClient.MensajeDeError(Array.Empty<byte>(), 404));
    }

    [Fact]
    public void JsonAny_valores()
    {
        var v = Dec<JsonAny>("""{"a":1,"b":"x","c":[true,null],"d":{"e":2.5}}""");
        Assert.Equal(1, v["a"]?.IntValue);
        Assert.True(v["c"]?.ArrayValue?[0].BoolValue);
        Assert.Equal(2.5, v["d"]?["e"]?.DoubleValue);
        Assert.Equal("x", v["b"]?.Resumen);
    }
}
