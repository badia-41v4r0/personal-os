using System.Net;
using System.Text;
using PersonalOS.Core;
using Xunit;

namespace PersonalOS.Core.Tests;

public class HelpersTests
{
    // ---- Dirección del servidor ----

    [Fact]
    public void Normaliza_direccion()
    {
        Assert.Equal("https://jarvis.tailnet.ts.net", ServerAddress.Texto(ServerAddress.Normalize("https://jarvis.tailnet.ts.net/")));
        Assert.Equal("https://jarvis.local:8770", ServerAddress.Texto(ServerAddress.Normalize("  jarvis.local:8770 ")));
        Assert.Equal("http://192.168.1.20:8770", ServerAddress.Texto(ServerAddress.Normalize("http://192.168.1.20:8770/panel?x=1")));
        Assert.Equal("https://maquina.tail1234.ts.net:8444", ServerAddress.Texto(ServerAddress.Normalize("https://maquina.tail1234.ts.net:8444")));
        Assert.Throws<ServerAddressException>(() => ServerAddress.Normalize("   "));
        Assert.Throws<ServerAddressException>(() => ServerAddress.Normalize("ftp://x.com"));
    }

    [Fact]
    public void WebSocket_url()
    {
        var https = ServerAddress.Normalize("https://a.b");
        Assert.Equal("wss://a.b/api/v1/ws?after=42", ServerAddress.WebSocketUrl(https, 42).AbsoluteUri);
        var http = ServerAddress.Normalize("http://10.0.0.2:8770");
        Assert.Equal("ws://10.0.0.2:8770/api/v1/ws?after=0", ServerAddress.WebSocketUrl(http, -3).AbsoluteUri);
    }

    [Fact]
    public void Resolver_puente()
    {
        var b = ServerAddress.Normalize("https://a.b");
        Assert.Equal("https://a.b/api/v1/auth/puente/XYZ?ruta=%2Fbandeja%2F",
            ServerAddress.Resolve(b, "/api/v1/auth/puente/XYZ?ruta=%2Fbandeja%2F")?.AbsoluteUri);
    }

    // ---- URLs de la API ----

    [Fact]
    public void Build_url()
    {
        var b = new Uri("https://a.b");
        Assert.Equal("https://a.b/api/v1/notifications?limit=5",
            ApiClient.BuildUrl(b, "/api/v1/notifications", new[] { new KeyValuePair<string, string>("limit", "5") })?.AbsoluteUri);
        Assert.Equal("https://a.b/api/v1/info", ApiClient.BuildUrl(new Uri("https://a.b/"), "/api/v1/info")?.AbsoluteUri);
    }

    [Fact]
    public async Task Peticion_lleva_bearer()
    {
        var c = new ApiClient(new Uri("https://a.b"), "tok");
        using var r = c.MakeRequest(HttpMethod.Post, "/api/v1/tasks", body: new Dictionary<string, object?> { ["texto"] = "ñ" });
        Assert.Equal("Bearer tok", r.Headers.GetValues("Authorization").Single());
        Assert.Equal(HttpMethod.Post, r.Method);
        Assert.Equal("application/json", r.Content!.Headers.ContentType!.MediaType);
        Assert.Equal("""{"texto":"ñ"}""", await r.Content.ReadAsStringAsync());
        using var sin = new ApiClient(new Uri("https://a.b")).MakeRequest(HttpMethod.Get, "/api/v1/info");
        Assert.False(sin.Headers.Contains("Authorization"));
    }

    private sealed class FalsoHandler : HttpMessageHandler
    {
        public HttpRequestMessage? Ultima;
        public string? Cuerpo;
        public Func<HttpResponseMessage> Responde = () => new HttpResponseMessage(HttpStatusCode.OK);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Ultima = request;
            Cuerpo = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
            return Responde();
        }
    }

    private static HttpResponseMessage Json(HttpStatusCode s, string json) =>
        new(s) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task Login_envia_plataforma_windows_y_decodifica()
    {
        var h = new FalsoHandler { Responde = () => Json(HttpStatusCode.OK,
            """{"token":"t","username":"ana","role":"admin","device_id":3,"expires_at":null,"must_change_password":false,"api":1}""") };
        var c = new ApiClient(new Uri("https://a.b"), http: new HttpClient(h));
        var r = await c.LoginAsync("ana", "secreto", "PC-DE-ANA");
        Assert.Equal(3, r.DeviceId);
        Assert.Equal("/api/v1/auth/app/login", h.Ultima!.RequestUri!.AbsolutePath);
        Assert.Contains("\"platform\":\"windows\"", h.Cuerpo);
        Assert.Contains("\"device_name\":\"PC-DE-ANA\"", h.Cuerpo);
    }

    [Fact]
    public async Task Errores_http()
    {
        var h = new FalsoHandler { Responde = () => Json(HttpStatusCode.Unauthorized, """{"detail":"Código incorrecto o caducado"}""") };
        var c = new ApiClient(new Uri("https://a.b"), http: new HttpClient(h));
        var e = await Assert.ThrowsAsync<ApiException>(() => c.CanjearAsync(" ABCD-2345 ", "PC"));
        Assert.True(e.EsNoAutorizado);
        Assert.Equal("Código incorrecto o caducado", e.Message);
        Assert.Contains("\"codigo\":\"ABCD-2345\"", h.Cuerpo);

        h.Responde = () => Json(HttpStatusCode.OK, """{"producto":"Otra cosa","version":"1","api":1}""");
        await Assert.ThrowsAsync<ApiException>(() => c.InfoAsync());
        h.Responde = () => Json(HttpStatusCode.OK, "<html>");
        var inv = await Assert.ThrowsAsync<ApiException>(() => c.HomeAsync());
        Assert.Equal(ApiErrorKind.RespuestaInvalida, inv.Kind);
    }

    [Fact]
    public async Task Decidir_manda_hash_y_aprobar()
    {
        var h = new FalsoHandler { Responde = () => Json(HttpStatusCode.OK, "{}") };
        var c = new ApiClient(new Uri("https://a.b"), "t", new HttpClient(h));
        await c.DecidirAsync(new Accion { Id = "a1", Hash = "abc" }, true);
        Assert.Equal("/api/v1/actions/a1/decide", h.Ultima!.RequestUri!.AbsolutePath);
        Assert.Equal("""{"aprobar":true,"hash":"abc"}""", h.Cuerpo);
    }

    // ---- Enlaces ----

    [Fact]
    public void Deep_link()
    {
        Assert.Equal(new DeepLinkTarget.Bandeja(123), DeepLink.Parse("personalos://abrir?ruta=/bandeja/&aviso=123"));
        Assert.Equal(new DeepLinkTarget.Inicio(), DeepLink.Parse("personalos://abrir?ruta=/"));
        Assert.Equal(new DeepLinkTarget.Inicio(), DeepLink.Parse("personalos://abrir"));
        Assert.Equal(new DeepLinkTarget.Agenda(), DeepLink.Parse("personalos://abrir?ruta=/agenda/"));
        Assert.Equal(new DeepLinkTarget.Agenda(), DeepLink.Parse("personalos://abrir?ruta=/tareas/"));
        Assert.Equal(new DeepLinkTarget.Jarvis("abc"), DeepLink.Parse("personalos://abrir?ruta=/conversaciones/abc"));
        Assert.Equal(new DeepLinkTarget.Jarvis(null), DeepLink.Parse("personalos://abrir?ruta=/conversaciones/"));
        Assert.Equal(new DeepLinkTarget.Area("/finanzas/"), DeepLink.Parse("personalos://abrir?ruta=/finanzas/"));
        Assert.Equal(new DeepLinkTarget.Inicio(), DeepLink.Parse("personalos://abrir?ruta=//evil.com"));
        Assert.Null(DeepLink.Parse("https://example.com"));
    }

    [Fact]
    public void Target_ignora_consulta()
    {
        Assert.Equal(new DeepLinkTarget.Bandeja(4), DeepLink.Target("/bandeja/?x=1", 4));
        Assert.Equal(new DeepLinkTarget.Inicio(), DeepLink.Target("https://evil.com/x"));
    }

    [Fact]
    public void Url_de_enlace()
    {
        Assert.Equal(new DeepLinkTarget.Bandeja(9), DeepLink.Parse(DeepLink.Url("/bandeja/", 9)));
        Assert.Equal(new DeepLinkTarget.Area("/educacion/notas"), DeepLink.Parse(DeepLink.Url("/educacion/notas")));
    }

    // ---- Fechas ----

    [Fact]
    public void Fechas()
    {
        Assert.NotNull(PODate.Parse("2026-12-10T08:30:00Z"));
        Assert.NotNull(PODate.Parse("2026-12-10T08:30:00.123456Z"));
        Assert.NotNull(PODate.Parse("2026-12-10T08:30:00"));
        Assert.NotNull(PODate.Parse("2026-12-10"));
        Assert.Null(PODate.Parse(null));
        Assert.Null(PODate.Parse("basura"));
        Assert.Equal(PODate.Parse("2026-12-10T08:30:00Z"), PODate.Parse("2026-12-10T08:30:00.000Z"));
        Assert.Equal(PODate.Parse("2026-12-10T08:30:00Z"), PODate.Parse("2026-12-10T08:30:00"));
        var d = PODate.Parse("2026-12-10T08:30:00Z")!.Value;
        Assert.Equal("hace 2 h", PODate.Hace(d, d.AddHours(2)));
        Assert.Equal("ahora", PODate.Hace(d, d.AddSeconds(5)));
        Assert.Equal("2026-12-10", PODate.ClaveDia(PODate.Dia("2026-12-10")!.Value));
    }

    // ---- Menciones ----

    [Fact]
    public void Menciones()
    {
        Assert.Equal("ag", ChatLogic.MencionEnCurso("hola @Ag"));
        Assert.Null(ChatLogic.MencionEnCurso("hola @ag "));
        Assert.Null(ChatLogic.MencionEnCurso("hola"));
        Assert.Equal("hola @agenda ", ChatLogic.InsertarMencion("agenda", "hola @ag"));
        Assert.Equal("hola @agenda ", ChatLogic.InsertarMencion("agenda", "hola"));
        var subs = new[] { new Subagente { Clave = "agenda", Nombre = "Agenda" }, new Subagente { Clave = "gym", Nombre = "Entreno" } };
        Assert.Single(ChatLogic.Sugerencias(subs, "@ag"));
        Assert.Equal(2, ChatLogic.Sugerencias(subs, "@").Count);
        Assert.Empty(ChatLogic.Sugerencias(subs, "hola"));
    }
}
