using System.Text.Json;
using PersonalOS.Core;
using Xunit;

namespace PersonalOS.Core.Tests;

/// <summary>Ocio: los JSON son los de `/api/v1/me/ocio` (backend/app/modules/ocio.py), con datos de ejemplo.</summary>
public class OcioTests
{
    private const string Json = """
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
    """;

    private static readonly ApiClient Cliente = new(new Uri("https://panel.example.test"), "tok");

    private static JsonElement Cuerpo(HttpRequestMessage r) => JsonDocument.Parse(r.Content!.ReadAsStringAsync().Result).RootElement;

    [Fact]
    public void Lista_y_siguiente_capitulo()
    {
        var l = JsonSerializer.Deserialize<OcioLista>(Json, JsonOpts.Options)!;
        Assert.True(l.Tmdb);
        Assert.Equal(3, l.Items.Count);
        Assert.Equal("T1 · E8", l.Items[0].Progreso);
        // Se acaba la temporada 1: pasa a la 2.
        Assert.Equal((2, 1), l.Items[0].Siguiente);
        Assert.Null(l.Items[1].Progreso);
        Assert.Equal((1, 1), l.Items[2].Siguiente);
    }

    [Fact]
    public void Filtros()
    {
        var l = JsonSerializer.Deserialize<OcioLista>(Json, JsonOpts.Options)!;
        Assert.Equal(new[] { 1, 3, 2 }, OcioFiltros.Visibles(l.Items, null, null).Select(i => i.Id));
        Assert.Equal(new[] { 3, 2 }, OcioFiltros.Visibles(l.Items, null, "pelicula").Select(i => i.Id));
        Assert.Equal(new[] { 2 }, OcioFiltros.Visibles(l.Items, OcioEstado.Vista, null).Select(i => i.Id));
        Assert.Equal("Quiero verla", OcioEstado.Pendiente.Titulo());
        Assert.Equal(OcioEstado.Abandonada, OcioEstadoTexto.Leer("abandonada"));
        Assert.Null(OcioEstadoTexto.Leer("otra"));
    }

    [Fact]
    public void Busqueda_y_cambios()
    {
        var r = JsonSerializer.Deserialize<List<OcioResultado>>("""[{"tmdb_id":5,"tipo":"serie","titulo":"X","titulo_original":"X","anio":2021,"poster":"","sinopsis":"s"}]""", JsonOpts.Options)!;
        Assert.Equal("serie-5", r[0].Clave);
        var q = Cuerpo(Cliente.MakeRequest(HttpMethod.Patch, "/api/v1/me/ocio/1", body: new OcioCambios { Nota = "ok" }.ACuerpo()));
        Assert.Equal(JsonValueKind.Null, q.GetProperty("valoracion").ValueKind);
        Assert.Equal("ok", q.GetProperty("nota").GetString());
        var n = Cuerpo(Cliente.MakeRequest(HttpMethod.Patch, "/api/v1/me/ocio/1", body: new OcioCambios { Temporada = 2, Capitulo = 1 }.ACuerpo()));
        Assert.False(n.TryGetProperty("valoracion", out _));
        Assert.Equal(1, n.GetProperty("capitulo").GetInt32());
        var v = Cuerpo(Cliente.MakeRequest(HttpMethod.Patch, "/api/v1/me/ocio/1", body: new OcioCambios { Nota = "", Valoracion = 8 }.ACuerpo()));
        Assert.Equal(8, v.GetProperty("valoracion").GetInt32());
    }

    [Fact]
    public async Task Peticiones()
    {
        var h = new CapturaHttpFCO();
        var c = new ApiClient(new Uri("https://panel.example.test"), "tok", new HttpClient(h));
        await c.OcioBuscarAsync("la peli", "serie");
        Assert.Equal("https://panel.example.test/api/v1/me/ocio/buscar?q=la%20peli&tipo=serie", h.Url);
        await c.OcioImagenAsync("w342", "p1.jpg");
        Assert.Equal("https://panel.example.test/api/v1/me/ocio/imagen/w342/p1.jpg", h.Url);
    }
}
