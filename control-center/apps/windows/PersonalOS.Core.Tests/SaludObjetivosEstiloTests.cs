using System.Text.Json;
using PersonalOS.Core;
using Xunit;

namespace PersonalOS.Core.Tests;

public class SaludObjetivosEstiloTests
{
    private static T Dec<T>(string json) => JsonSerializer.Deserialize<T>(json, JsonOpts.Options)!;

    [Fact]
    public void Salud()
    {
        var r = Dec<SaludResumen>("""
            {"series":{"peso":[{"dia":"2026-12-01","valor":80.5},{"dia":"2026-12-08","valor":79.9}],"sueño":[{"dia":"2026-12-09","valor":7}]},
             "ultimas":[{"id":3,"dia":"2026-12-09","metrica":"sueño","valor":7,"nota":""},{"id":2,"dia":"2026-12-08","metrica":"peso","valor":79.9,"nota":"en ayunas"}]}
            """);
        var l = r.ListaSeries;
        Assert.Equal(new[] { "sueño", "peso" }, l.Select(s => s.Metrica));
        Assert.Null(l[0].Variacion);
        Assert.Equal(-0.6, l[1].Variacion!.Value, 4);
        Assert.Equal("en ayunas", r.Ultimas[1].Nota);
    }

    [Fact]
    public void Metricas()
    {
        Assert.Equal("peso", SaludMetricas.Normalizar("  Peso "));
        Assert.Equal("frecuencia cardíaca", SaludMetricas.Normalizar("Frecuencia cardíaca"));
        Assert.Null(SaludMetricas.Normalizar("peso2"));
        Assert.Null(SaludMetricas.Normalizar("   "));
        Assert.Null(SaludMetricas.Normalizar(new string('a', 33)));
    }

    [Fact]
    public void Objetivos()
    {
        var g = Dec<List<ObjetivosMeta>>("""
            [{"id":1,"titulo":"Correr 10 km","area":"fitness","horizonte":"medio","estado":"active","fecha":"2027-03-01","porque":"",
              "progreso":50,"hitos":[{"id":1,"titulo":"5 km","hecho":true},{"id":2,"titulo":"8 km","hecho":false}]},
             {"id":2,"titulo":"Leer más","area":"personal","horizonte":"corto","estado":"done","fecha":null,"porque":"","progreso":null,"hitos":[]}]
            """);
        Assert.Equal(50, g[0].Progreso);
        Assert.True(g[0].Activo);
        Assert.Null(g[1].Progreso);
        Assert.Equal("Conseguido", ObjetivosTexto.Estado(g[1].Estado));
        Assert.Equal("corto plazo", ObjetivosTexto.Horizonte("corto"));
        var h = Dec<List<ObjetivosHabito>>("""[{"id":1,"nombre":"Meditar","hoy":true,"racha":3,"semana":[false,false,false,false,true,true,true]}]""");
        Assert.Equal(3, h[0].Racha);
        Assert.Equal(7, h[0].Semana.Count);
    }

    [Fact]
    public void Estilo()
    {
        var l = Dec<List<EstiloElemento>>("""
            [{"id":1,"tipo":"viaje","titulo":"Lisboa","dia":"2027-02-10","nota":""},
             {"id":2,"tipo":"suscripcion","titulo":"Música","dia":null,"nota":""},
             {"id":3,"tipo":"viaje","titulo":"Roma","dia":null,"nota":""},
             {"id":4,"tipo":"raro","titulo":"Otra cosa","dia":null,"nota":""}]
            """);
        var g = EstiloTipos.Agrupar(l);
        Assert.Equal(new[] { "viaje", "suscripcion", "otros" }, g.Select(x => x.Tipo));
        Assert.Equal(2, g[0].Elementos.Count);
    }
}
