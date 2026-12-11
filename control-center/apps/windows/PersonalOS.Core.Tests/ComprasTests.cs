using System.Text.Json;
using PersonalOS.Core;
using Xunit;

namespace PersonalOS.Core.Tests;

/// <summary>Compras: los JSON son los de `/api/v1/me/compras` (backend/app/modules/compras.py), con datos de ejemplo.</summary>
public class ComprasTests
{
    private const string Json = """
    {"carpetas":[
      {"id":1,"padre_id":null,"nombre":"Ropa","icono":"👕","color":"azul","posicion":0,"nivel":0,"ruta":["Ropa"],"subcarpetas":1,"cosas":1,"pendientes":2,"sin_precio":1,"comprados":0,"total_pendiente":{"EUR":59.9}},
      {"id":2,"padre_id":1,"nombre":"Gym","icono":"","color":"","posicion":0,"nivel":1,"ruta":["Ropa","Gym"],"subcarpetas":0,"cosas":1,"pendientes":1,"sin_precio":1,"comprados":0,"total_pendiente":{}},
      {"id":3,"padre_id":null,"nombre":"Casa","icono":"","color":"","posicion":1,"nivel":0,"ruta":["Casa"],"subcarpetas":0,"cosas":0,"pendientes":0,"sin_precio":0,"comprados":0,"total_pendiente":{"EUR":10}}],
     "cosas":[
      {"id":10,"carpeta_id":1,"nombre":"Camiseta","enlace":"https://tienda.example.test/a","tienda":"tienda.example.test","precio":29.95,"moneda":"EUR","cantidad":2,"total":59.9,"variante":"M","imagen":"","prioridad":"normal","estado":"pendiente","comprado_el":null,"pagado":null,"nota":"","posicion":1,"creado":"2026-12-01T10:00:00","actualizado":null},
      {"id":11,"carpeta_id":2,"nombre":"Mallas","enlace":"","tienda":"","precio":null,"moneda":"EUR","cantidad":1,"total":null,"variante":"","imagen":"ab12.jpg","prioridad":"alta","estado":"pendiente","comprado_el":null,"pagado":null,"nota":"","posicion":0,"creado":null,"actualizado":null},
      {"id":12,"carpeta_id":1,"nombre":"Gorra","enlace":"","tienda":"","precio":15,"moneda":"EUR","cantidad":1,"total":15,"variante":"","imagen":"","prioridad":"baja","estado":"comprado","comprado_el":"2026-12-05","pagado":14.5,"nota":"","posicion":2,"creado":null,"actualizado":null}]}
    """;

    private static readonly ApiClient Cliente = new(new Uri("https://panel.example.test"), "tok");

    private static JsonElement Cuerpo(HttpRequestMessage r) => JsonDocument.Parse(r.Content!.ReadAsStringAsync().Result).RootElement;

    [Fact]
    public void Decodifica_y_ordena()
    {
        var d = JsonSerializer.Deserialize<ComprasDatos>(Json, JsonOpts.Options)!;
        Assert.Equal(3, d.Carpetas.Count);
        Assert.Equal(1, d.Carpetas[1].PadreId);
        Assert.Equal(59.9, d.Cosas[0].Total!.Value, 3);
        Assert.Equal(new[] { 11, 10 }, ComprasLista.Ordenar(d.Cosas, "pendiente", ComprasOrden.Prioridad).Select(c => c.Id));
        Assert.Equal(new[] { 10, 11 }, ComprasLista.Ordenar(d.Cosas, "pendiente", ComprasOrden.Baratas).Select(c => c.Id));
        Assert.Equal(new[] { 10, 11 }, ComprasLista.Ordenar(d.Cosas, "pendiente", ComprasOrden.Caras).Select(c => c.Id));
        Assert.Equal(new[] { 12 }, ComprasLista.Ordenar(d.Cosas, "comprado", ComprasOrden.Recientes).Select(c => c.Id));
        Assert.Equal(new[] { 11, 10 }, ComprasLista.Ordenar(d.Cosas, "pendiente", ComprasOrden.Recientes).Select(c => c.Id));
    }

    [Fact]
    public void Arbol()
    {
        var d = JsonSerializer.Deserialize<ComprasDatos>(Json, JsonOpts.Options)!;
        Assert.Equal(new HashSet<int> { 1, 2 }, ComprasLista.IdsDentro(d.Carpetas, 1));
        Assert.Equal(new[] { 3 }, ComprasLista.Destinos(d.Carpetas, 1).Select(c => c.Id));
        Assert.Equal(3, ComprasLista.Destinos(d.Carpetas).Count);
        Assert.Equal(69.9, ComprasLista.TotalGlobal(d.Carpetas)["EUR"], 3);
    }

    [Fact]
    public void Dinero()
    {
        Assert.Equal("29,95 €", ComprasFormato.Dinero(29.95));
        Assert.Equal("1.200 €", ComprasFormato.Dinero(1200));
        Assert.Equal("50 USD", ComprasFormato.Dinero(50, "usd"));
        Assert.Equal("120 € + 40 USD", ComprasFormato.Totales(new Dictionary<string, double> { ["USD"] = 40, ["EUR"] = 120 }));
        Assert.Equal("", ComprasFormato.Totales(new Dictionary<string, double>()));
    }

    [Fact]
    public void Cuerpo_de_la_cosa()
    {
        var f = new ComprasCosaForm { CarpetaId = 1, Nombre = "Camiseta" };
        var r = Cliente.MakeRequest(HttpMethod.Patch, "/api/v1/me/compras/cosas/10", body: f.ACuerpo());
        var c = Cuerpo(r);
        Assert.Equal(1, c.GetProperty("carpeta_id").GetInt32());
        Assert.Equal(JsonValueKind.Null, c.GetProperty("precio").ValueKind);
        Assert.False(c.TryGetProperty("estado", out _));
        Assert.False(c.TryGetProperty("pagado", out _));

        f = f with { Estado = "comprado", Pagado = 12.5, CompradoEl = "2026-12-10" };
        c = Cuerpo(Cliente.MakeRequest(HttpMethod.Patch, "/api/v1/me/compras/cosas/10", body: f.ACuerpo()));
        Assert.Equal("comprado", c.GetProperty("estado").GetString());
        Assert.Equal(12.5, c.GetProperty("pagado").GetDouble());
        Assert.Equal("2026-12-10", c.GetProperty("comprado_el").GetString());

        // Con otro estado, lo pagado y la fecha no se mandan.
        f = f with { Estado = "pendiente" };
        c = Cuerpo(Cliente.MakeRequest(HttpMethod.Patch, "/api/v1/me/compras/cosas/10", body: f.ACuerpo()));
        Assert.False(c.TryGetProperty("pagado", out _));
    }

    [Fact]
    public async Task Borrar_carpeta_y_imagen()
    {
        var h = new CapturaHttpFCO();
        var c = new ApiClient(new Uri("https://panel.example.test"), "tok", new HttpClient(h));
        await c.ComprasBorrarCarpetaAsync(4, moverA: 2);
        Assert.Equal("https://panel.example.test/api/v1/me/compras/carpetas/4?mover_a=2", h.Url);
        await c.ComprasBorrarCarpetaAsync(4, borrarTodo: true);
        Assert.Equal("https://panel.example.test/api/v1/me/compras/carpetas/4?borrar_todo=true", h.Url);
        var bytes = await c.ComprasImagenAsync("ab12.jpg");
        Assert.Equal("https://panel.example.test/api/v1/me/compras/imagen/ab12.jpg", h.Url);
        Assert.Equal("Bearer tok", h.Autorizacion);
        Assert.Equal(new byte[] { 1, 2, 3 }, bytes);
    }
}

/// <summary>Un HttpClient de mentira que apunta lo que se le pide y devuelve tres bytes.</summary>
internal sealed class CapturaHttpFCO : HttpMessageHandler
{
    public string? Url { get; private set; }
    public string? Autorizacion { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Url = request.RequestUri!.AbsoluteUri;
        Autorizacion = request.Headers.Authorization?.ToString() ?? request.Headers.GetValues("Authorization").FirstOrDefault();
        return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new ByteArrayContent(Url.Contains("/buscar") ? "[]"u8.ToArray() : new byte[] { 1, 2, 3 }) });
    }
}
