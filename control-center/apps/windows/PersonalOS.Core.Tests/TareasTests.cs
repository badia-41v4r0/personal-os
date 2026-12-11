using System.Net;
using System.Text.Json;
using PersonalOS.Core;
using Xunit;

namespace PersonalOS.Core.Tests;

public class TareasTests
{
    private static T Dec<T>(string json) => JsonSerializer.Deserialize<T>(json, JsonOpts.Options)!;

    private const string TareasJson = """
        {"pendientes":[
          {"id":4,"texto":"Pagar el seguro","fecha":"2026-12-08","area":"personal","hecho":false,"hecho_el":null,"atrasada":true},
          {"id":7,"texto":"Revisar la memoria","fecha":"2026-12-11","area":"estudios","hecho":false,"hecho_el":null,"atrasada":false},
          {"id":2,"texto":"Comprar pan","fecha":"2026-12-11","area":"personal","hecho":false,"hecho_el":null,"atrasada":false},
          {"id":9,"texto":"Preparar el viaje","fecha":"2026-12-20","area":"personal","hecho":false,"hecho_el":null,"atrasada":false},
          {"id":11,"texto":"Ordenar el cajón","fecha":null,"area":"personal","hecho":false,"hecho_el":null,"atrasada":false}],
         "hechas":[{"id":3,"texto":"Llamar al banco","fecha":null,"area":"personal","hecho":true,"hecho_el":"2026-12-10"}],
         "areas":{"personal":"🏠 Personal","estudios":"🎓 Estudios"},"fuente":"Jarvis/Tareas.md"}
        """;

    [Fact]
    public void Tareas_con_id()
    {
        var t = Dec<TareasListado>(TareasJson);
        Assert.Equal(5, t.Pendientes.Count);
        Assert.Equal(4, t.Pendientes[0].ServerId);
        Assert.Equal("t4", t.Pendientes[0].Clave);
        Assert.True(t.Hechas![0].Hecho);
        Assert.Equal("🎓 Estudios", t.Areas!["estudios"]);
        // Un servidor antiguo sin «id»: la tarea sigue decodificando.
        var v = Dec<List<TareaConId>>("""[{"texto":"A","fecha":null,"area":"personal","hecho":false}]""");
        Assert.Null(v[0].ServerId);
        Assert.Equal("A||personal", v[0].Clave);
    }

    [Fact]
    public void Agrupar_tareas()
    {
        var t = Dec<TareasListado>(TareasJson);
        var g = AgrupadorTareas.Agrupar(t.Pendientes, "2026-12-11");
        Assert.Equal(new[] { ClaveGrupoTareas.Atrasadas, ClaveGrupoTareas.Hoy, ClaveGrupoTareas.Proximas, ClaveGrupoTareas.SinFecha }, g.Select(x => x.Clave));
        Assert.Equal(new[] { "Comprar pan", "Revisar la memoria" }, g[1].Tareas.Select(x => x.Texto));
        Assert.Equal("Atrasadas", g[0].Titulo);
        var estudios = AgrupadorTareas.Agrupar(t.Pendientes, "2026-12-11", "estudios");
        Assert.Single(estudios);
        Assert.Equal(ClaveGrupoTareas.Hoy, estudios[0].Clave);
        Assert.Empty(AgrupadorTareas.Agrupar(new List<TareaConId>(), "2026-12-11"));
    }

    private sealed class Captura : HttpMessageHandler
    {
        public HttpRequestMessage? Peticion;
        public string? Cuerpo;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Peticion = request;
            Cuerpo = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") };
        }
    }

    [Fact]
    public async Task Editar_y_borrar_tarea()
    {
        var h = new Captura();
        var c = new ApiClient(new Uri("https://panel.example.test"), "tok", new HttpClient(h));
        await c.EditarTareaAsync(4, "Pagar", null, "personal");
        Assert.Equal("PATCH", h.Peticion!.Method.Method);
        Assert.Equal("/api/v1/tasks/4", h.Peticion.RequestUri!.AbsolutePath);
        var cuerpo = JsonDocument.Parse(h.Cuerpo!).RootElement;
        Assert.Equal("Pagar", cuerpo.GetProperty("texto").GetString());
        Assert.False(cuerpo.TryGetProperty("fecha", out _));
        await c.BorrarTareaAsync(4);
        Assert.Equal("DELETE", h.Peticion.Method.Method);
        Assert.Equal("/api/v1/tasks/4", h.Peticion.RequestUri!.AbsolutePath);
    }

    [Fact]
    public void Formato_fechas_y_cifras()
    {
        Assert.Equal("11 dic", FormatoBasico.FechaCorta("2026-12-11"));
        Assert.Equal("vie 11 dic", FormatoBasico.FechaConDia("2026-12-11"));
        var ahora = new DateTimeOffset(2026, 12, 11, 9, 0, 0, TimeZoneInfo.Local.GetUtcOffset(new DateTime(2026, 12, 11)));
        Assert.Equal("Hoy", FormatoBasico.DiaRelativo("2026-12-11", ahora));
        Assert.Equal("Mañana", FormatoBasico.DiaRelativo("2026-12-12", ahora));
        Assert.Equal("Ayer", FormatoBasico.DiaRelativo("2026-12-10", ahora));
        Assert.Equal("Sábado 19 de diciembre", FormatoBasico.DiaRelativo("2026-12-19", ahora));
        Assert.Equal("82,5", FormatoBasico.Numero(82.5));
        Assert.Equal("80", FormatoBasico.Numero(80.0));
        Assert.Equal("1830", FormatoBasico.Numero(1830));
        Assert.Equal("18.000,5", FormatoBasico.Numero(18000.5));
        Assert.Equal("1:30", FormatoBasico.Reloj(90));
        Assert.Equal("0:05", FormatoBasico.Reloj(5));
        Assert.Equal("1 h 5 min", FormatoBasico.Duracion(65));
        Assert.Null(FormatoBasico.Duracion(null));
        Assert.Equal("60 kg × 9", FormatoBasico.Serie(60, 9));
        Assert.Equal("PC × 10", FormatoBasico.Serie(null, 10));
        Assert.Equal(82.5, FormatoBasico.LeerNumero(" 82,5 "));
        Assert.Null(FormatoBasico.LeerNumero("abc"));
    }
}
