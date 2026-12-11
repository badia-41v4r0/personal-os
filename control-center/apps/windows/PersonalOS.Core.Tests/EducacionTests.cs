using System.Text.Json;
using PersonalOS.Core;
using Xunit;

namespace PersonalOS.Core.Tests;

public class EducacionTests
{
    private static T Dec<T>(string json) => JsonSerializer.Deserialize<T>(json, JsonOpts.Options)!;

    [Fact]
    public void Resumen()
    {
        var r = Dec<EduResumen>("""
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
            """);
        Assert.Equal(2, r.Asignaturas!.Count);
        Assert.Equal(2, r.Asignaturas[0].Siguiente!.Dias);
        Assert.Null(r.Asignaturas[1].Creditos);
        Assert.Equal(8, r.Progreso!.Margen);
        Assert.True(r.Carga![0].Actual);
        Assert.Equal(2, r.CanvasNuevos);
    }

    [Fact]
    public void HoyYPlan()
    {
        var h = Dec<EduHoy>("""
            {"entregas":[{"fecha":"2026-12-13","hora":"23:59","texto":"ABC: PEC 2","hecho":false,"clave":"entrega|2026-12-13|ABC: PEC 2","atrasada":false}],
             "bloques_hoy":[{"texto":"ABC · Tema 3","clave":"estudio|2026-12-11|ABC · Tema 3","hecho":true}],
             "objetivos_semana":[{"texto":"Repasar el tema 2","clave":"objetivo|Repasar el tema 2"}],
             "tareas":[{"texto":"Imprimir apuntes","fecha":null,"atrasada":false,"hecho":false}],"notas":[]}
            """);
        Assert.Equal("entrega|2026-12-13|ABC: PEC 2", h.Entregas![0].Clave);
        Assert.True(h.BloquesHoy![0].Hecho);
        Assert.Null(h.ObjetivosSemana![0].Hecho);
        Assert.Single(h.Tareas!);

        var p = Dec<EduPlan>("""
            {"desde":"2026-12-11","dias":[{"dia":"2026-12-11",
              "bloques":[{"clave":"estudio|2026-12-11|ABC · Tema 3","slot":0,"hora":"10:30-12:30","texto":"ABC · Tema 3","asig":"ABC","hecho":false}],
              "entregas":[{"clave":"entrega|2026-12-13|ABC: PEC 2","texto":"ABC: PEC 2","hora":"23:59","asig":"ABC","hecha":false,"estado":"en_curso","dias":2}]}]}
            """);
        Assert.Single(p.Dias);
        Assert.Equal("2026-12-13", p.Dias[0].Entregas![0].Fecha);
        Assert.Equal("en_curso", p.Dias[0].Entregas![0].Estado);
    }

    [Fact]
    public void CronometroCanvasYRepaso()
    {
        var t = Dec<EduTemporizador>("""{"activo":true,"id":5,"label":"ABC · Tema 3","asignatura":"ABC","desde":"2026-12-11T09:30:00.123456","segundos":90}""");
        Assert.True(t.Activo);
        Assert.NotNull(PODate.Parse(t.Desde));
        Assert.False(Dec<EduTemporizador>("""{"activo":false}""").Activo);

        var c = Dec<List<EduCambioCanvas>>("""[{"id":1,"cuando":"2026-12-10T08:00:00","tipo":"movido","titulo":"PEC 2","antes":"2026-12-12 23:59","ahora":"2026-12-13 23:59","visto":false}]""");
        Assert.Equal("movido", c[0].Tipo);

        var s = Dec<EduRepasoStats>("""
            {"total":40,"hoy":6,"nuevas":10,"racha_dias":3,"retencion":[{"asig":"ABC","acierto":80,"revisiones":25}],"por_asignatura":[{"asig":"ABC","tarjetas":40}]}
            """);
        Assert.Equal(3, s.RachaDias);
        Assert.Equal(80, s.Retencion![0].Acierto);

        var tj = Dec<List<EduTarjeta>>("""
            [{"id":9,"asignatura":"ABC","tipo":"examen","frente":"¿Qué es X?","dorso":"Y","fuente":"manual","autor":"manual","vence":"2026-12-11","intervalo":1,"repeticiones":0,"fallos":0,"facilidad":2.5,"suspendida":false}]
            """);
        Assert.Equal("¿Qué es X?", tj[0].Frente);
        Assert.Empty(Dec<EduReprogramado>("""{"desde":"2026-12-11","avisos":[],"progreso":{}}""").Avisos!);
    }

    [Fact]
    public void Textos()
    {
        Assert.Equal("11 dic", EduFechas.Corta("2026-12-11"));
        Assert.Equal("vie 11 dic", EduFechas.ConDia("2026-12-11"));
        Assert.Equal("", EduFechas.Corta(null));
        Assert.Equal("raro", EduFechas.Corta("raro"));
        var ahora = new DateTime(2026, 12, 11, 15, 0, 0);
        Assert.Equal("Hoy", EduFechas.DiaRelativo("2026-12-11", ahora));
        Assert.Equal("Mañana", EduFechas.DiaRelativo("2026-12-12", ahora));
        Assert.Equal("Ayer", EduFechas.DiaRelativo("2026-12-10", ahora));
        Assert.Equal("Domingo 20 de diciembre", EduFechas.DiaRelativo("2026-12-20", ahora));
        Assert.Equal("2026-12-07", EduFechas.Clave(EduFechas.Lunes(new DateTime(2026, 12, 13))));
        Assert.Equal("2026-12-07", EduFechas.Clave(EduFechas.Lunes(new DateTime(2026, 12, 7))));
        Assert.Equal("2026-12-14", EduFechas.Clave(EduFechas.Lunes(new DateTime(2026, 12, 14))));
        Assert.Equal("hace 2 d", EduFechas.CuentaAtras(-2));
        Assert.Equal("hoy", EduFechas.CuentaAtras(0));
        Assert.Equal("mañana", EduFechas.CuentaAtras(1));
        Assert.Equal("en 5 d", EduFechas.CuentaAtras(5));
        Assert.Equal("", EduFechas.CuentaAtras(null));
        Assert.Equal("PEC 1", EduFechas.SinAsignatura("ABC: PEC 1"));
        Assert.Equal("ABC:", EduFechas.SinAsignatura("ABC:"));
        Assert.Equal("1:02:03", EduFechas.Reloj(3723));
        Assert.Equal("0:00:00", EduFechas.Reloj(-4));
        Assert.Equal("Revisando", EduEstados.Titulo("revisando"));
        Assert.Equal("Sin empezar", EduEstados.Titulo(null));
    }

    [Fact]
    public async Task Peticiones()
    {
        var c = new ApiClient(new Uri("http://localhost:8770"), "t");
        using var req = c.MakeRequest(HttpMethod.Post, "/api/v1/me/education/check",
            body: new Dictionary<string, object?> { ["clave"] = "a|b", ["hecho"] = true });
        Assert.Equal("""{"clave":"a|b","hecho":true}""", await req.Content!.ReadAsStringAsync());
        var u = ApiClient.BuildUrl(c.BaseUrl, "/api/v1/education/plan", new[] { new KeyValuePair<string, string>("dias", "7") });
        Assert.EndsWith("/api/v1/education/plan?dias=7", u!.AbsoluteUri);
    }
}
